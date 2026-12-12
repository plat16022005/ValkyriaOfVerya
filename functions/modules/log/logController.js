const {HttpsError} = require("firebase-functions/v2/https");
const {onCallSecure} = require("../shared/secureCall");
const logger = require("firebase-functions/logger");
const admin = require("firebase-admin");
const {resolveShard} = require("../shared/serverGuard");
const {VALID_LOG_CATEGORIES} = require("../shared/playerLogger");

const MANAGER_ROLES = ["admin", "manager", "developer"];

/**
 * Kiểm tra quyền của người gọi và xác định UID người chơi cần tra cứu Log.
 * - Người chơi thường: chỉ được xem log của chính mình.
 * - Manager / Admin / Developer: được phép truyền targetUid (hoặc userId)
 *   để tra cứu nhật ký hoạt động của bất kỳ người chơi nào khi xử lý Ticket.
 * @param {object} request Yêu cầu Callable
 * @return {Promise<{callerUid: string, targetUid: string, isStaff: boolean}>}
 */
async function resolveLogQueryTarget(request) {
  if (!request.auth || !request.auth.uid) {
    throw new HttpsError(
        "unauthenticated",
        "Yêu cầu đăng nhập trước khi tra cứu nhật ký hoạt động.",
    );
  }

  const callerUid = request.auth.uid;
  const data = request.data || {};
  const requestedUid = String(data.targetUid || data.userId || "").trim();

  let role = String(
      (request.auth.token && request.auth.token.role) || "",
  ).toLowerCase();

  if (!MANAGER_ROLES.includes(role)) {
    try {
      const userSnap = await admin
          .firestore()
          .collection("Users")
          .doc(callerUid)
          .get();
      if (userSnap.exists && userSnap.data().Role) {
        role = String(userSnap.data().Role).toLowerCase();
      }
    } catch (err) {
      // Giữ role từ token nếu không đọc được document Users
    }
  }

  const isStaff = MANAGER_ROLES.includes(role);
  if (!requestedUid || requestedUid === callerUid) {
    return {callerUid, targetUid: callerUid, isStaff};
  }

  if (!isStaff) {
    throw new HttpsError(
        "permission-denied",
        "Chỉ Manager hoặc Admin mới được phép tra cứu nhật ký của người chơi khác.",
    );
  }

  return {callerUid, targetUid: requestedUid, isStaff};
}

/**
 * Tra cứu danh sách nhật ký hoạt động (ActivityLogs) của người chơi tại Server Shard.
 * Hỗ trợ Manager lọc theo Category, Action, từ khóa Summary và phân trang theo CreatedAt.
 * Không yêu cầu tạo Composite Index thủ công trên từng Shard DB mới.
 *
 * Payload: {
 *   serverId: "server-1",
 *   targetUid?: "uid_nguoi_choi",
 *   category?: "GACHA" | "BATTLE" | "HERO" | "EQUIPMENT" | "ITEM" | "MAIL" | "GIFTCODE",
 *   action?: "ROLL_HERO_GACHA",
 *   search?: "Hitomi",
 *   limit?: 50,
 *   startAfterCreatedAt?: "2026-11-28T06:00:00.000Z"
 * }
 */
exports.getPlayerActivityLogs = onCallSecure("getPlayerActivityLogs", async (request) => {
  const {callerUid, targetUid, isStaff} = await resolveLogQueryTarget(request);
  const data = request.data || {};
  const {serverId, shardDb} = await resolveShard(data.serverId);

  const rawCategory = String(data.category || "").trim().toUpperCase();
  const categoryFilter =
    rawCategory &&
    rawCategory !== "ALL" &&
    VALID_LOG_CATEGORIES.includes(rawCategory) ?
      rawCategory :
      "";

  const actionFilter = String(data.action || "").trim().toUpperCase();
  const searchKeyword = String(data.search || "").trim().toLowerCase();
  const cursorIso = String(data.startAfterCreatedAt || "").trim();

  const limitCount = Math.min(
      200,
      Math.max(1, Math.trunc(Number(data.limit) || 50)),
  );

  // Khi có bộ lọc Category/Action/Search, đọc dư để lọc trên RAM nhằm tránh lỗi
  // thiếu Composite Index trên các Shard DB vừa khởi tạo tự động.
  const hasInMemoryFilter = Boolean(
      categoryFilter || actionFilter || searchKeyword,
  );
  const scanLimit = hasInMemoryFilter ?
    Math.min(500, limitCount * 5) :
    limitCount;

  try {
    let query = shardDb
        .collection("Users")
        .doc(targetUid)
        .collection("ActivityLogs")
        .orderBy("CreatedAt", "desc");

    if (cursorIso) {
      query = query.startAfter(cursorIso);
    }

    const snap = await query.limit(scanLimit).get();
    const logs = [];
    const categoryCounts = {};

    snap.forEach((doc) => {
      const entry = doc.data() || {};
      const cat = String(entry.Category || "SYSTEM").toUpperCase();
      categoryCounts[cat] = (categoryCounts[cat] || 0) + 1;

      if (categoryFilter && cat !== categoryFilter) return;
      if (
        actionFilter &&
        String(entry.Action || "").toUpperCase() !== actionFilter
      ) {
        return;
      }
      if (searchKeyword) {
        const haystack = [
          entry.LogId,
          entry.Summary,
          entry.Action,
          entry.Category,
        ]
            .filter(Boolean)
            .join(" ")
            .toLowerCase();
        if (!haystack.includes(searchKeyword)) return;
      }

      if (logs.length < limitCount) {
        logs.push({
          LogId: entry.LogId || doc.id,
          UserId: entry.UserId || targetUid,
          ServerId: entry.ServerId || serverId,
          Category: cat,
          Action: entry.Action || "",
          Status: entry.Status || "SUCCESS",
          Summary: entry.Summary || "",
          WalletDelta: entry.WalletDelta || null,
          ItemsDelta: entry.ItemsDelta || {Consumed: [], Rewarded: []},
          Metadata: entry.Metadata || {},
          TimestampMs: Number(entry.TimestampMs) || 0,
          CreatedAt: entry.CreatedAt || "",
        });
      }
    });

    const nextCursor = logs.length > 0 ?
      logs[logs.length - 1].CreatedAt :
      "";

    logger.info(
        `[getPlayerActivityLogs] Caller=${callerUid} (staff=${isStaff}) ` +
        `tra cứu UID=${targetUid} (${serverId}): ${logs.length} bản ghi`,
    );

    return {
      success: true,
      serverId,
      targetUid,
      count: logs.length,
      nextCursor,
      categoryCounts,
      logs,
    };
  } catch (err) {
    logger.error(
        `[getPlayerActivityLogs] Lỗi UID=${targetUid} (${serverId}): ` +
        `${err.message}`,
    );
    if (err instanceof HttpsError) throw err;
    throw new HttpsError(
        "internal",
        err.message || "Lỗi truy vấn nhật ký hoạt động người chơi.",
    );
  }
});
