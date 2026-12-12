const admin = require("firebase-admin");
const logger = require("firebase-functions/logger");
const crypto = require("crypto");
const {HttpsError} = require("firebase-functions/v2/https");

/**
 * Rate limiter hai tầng cho Cloud Functions:
 * - Tầng RAM (mỗi instance): chặn nhanh, không tốn Firestore, dùng cho mọi hàm.
 * - Tầng Firestore (`RateLimits/{hash}` trên Master DB): bộ đếm dùng chung giữa
 *   các instance, dùng cho các hàm nhạy cảm (giftcode, đăng nhập, tạo tài khoản...).
 * Mọi lỗi hạ tầng của tầng Firestore đều "fail-open" để không làm sập game.
 */

const RATE_LIMIT_MESSAGE_PREFIX = "Bạn thao tác quá nhanh";
const MEMORY_MAX_ENTRIES = 20000;
const memoryBuckets = new Map();

const DEFAULT_RULE = {limit: 60, windowSec: 60};
const IP_MULTIPLIER_FOR_AUTHED = 5;

/**
 * Bảng giới hạn tần suất theo tên function.
 * - limit/windowSec: số lần tối đa mỗi UID trong cửa sổ thời gian.
 * - windows: nhiều cửa sổ cùng lúc (VD 5 lần/phút và 30 lần/giờ).
 * - persistent: dùng bộ đếm Firestore dùng chung giữa các instance.
 * - ipLimit: ghi đè giới hạn theo IP (mặc định = limit x 5 nếu đã đăng nhập).
 */
const RULES = {
  // ── Tài khoản / hồ sơ ──
  saveUserProfile: {limit: 10, windowSec: 60},
  incrementAccountCount: {limit: 5, windowSec: 60},
  allocateGuestUsername: {
    windows: [{limit: 5, windowSec: 60}, {limit: 30, windowSec: 3600}],
    persistent: true,
  },
  updateLastLogin: {limit: 10, windowSec: 60},
  getUserProfile: {limit: 30, windowSec: 60},
  getInitialUserData: {limit: 20, windowSec: 60},
  getPlayerFullProfile: {limit: 30, windowSec: 60},
  setPlayerInGameName: {
    windows: [{limit: 3, windowSec: 300}, {limit: 10, windowSec: 86400}],
    persistent: true,
  },
  saveUserFormation: {limit: 30, windowSec: 60},
  recordPlaytimeHeartbeat: {limit: 12, windowSec: 60},

  // ── Xác thực (chống dò mật khẩu) ──
  checkLoginAllowed: {limit: 30, windowSec: 60, persistent: true},
  reportLoginFailure: {limit: 30, windowSec: 60, persistent: true},
  reportLoginSuccess: {limit: 20, windowSec: 60},

  // ── Gameplay nhạy cảm ──
  rollHeroGacha: {limit: 20, windowSec: 60},
  getGachaHistory: {limit: 20, windowSec: 60},
  getGachaState: {limit: 30, windowSec: 60},
  startCampaignStage: {limit: 30, windowSec: 60},
  claimBattleReward: {limit: 30, windowSec: 60},
  claimCampaignChest: {limit: 20, windowSec: 60},
  startArenaChallenge: {limit: 20, windowSec: 60},
  completeArenaChallenge: {limit: 20, windowSec: 60},
  saveArenaFormation: {limit: 20, windowSec: 60},
  enterArenaAndGetRankings: {limit: 30, windowSec: 60},
  getArenaPlayerProfile: {limit: 30, windowSec: 60},
  purchaseShopItem: {limit: 30, windowSec: 60},
  claimMailReward: {limit: 30, windowSec: 60},
  claimAllMailRewards: {limit: 10, windowSec: 60},
  redeemGiftcode: {
    windows: [{limit: 5, windowSec: 60}, {limit: 30, windowSec: 3600}],
    persistent: true,
  },
  completeTutorial: {limit: 20, windowSec: 60},
  claimTutorialHeroReward: {limit: 10, windowSec: 60},
  claimTutorialItemReward: {limit: 10, windowSec: 60},
  getLeaderboard: {limit: 20, windowSec: 60},

  // ── Công cụ quản trị (đã có kiểm tra role, thêm chặn tần suất) ──
  setUserRole: {limit: 10, windowSec: 60, persistent: true},
  createNewServer: {limit: 5, windowSec: 300, persistent: true},
  applyRulesToServer: {limit: 5, windowSec: 300, persistent: true},
  seedEquipmentConfigs: {limit: 5, windowSec: 300},
  grantEquipments: {limit: 20, windowSec: 60},
  addInventoryItems: {limit: 20, windowSec: 60},
  rebuildGameAnalytics: {limit: 3, windowSec: 300},
  rebuildLeaderboardSummary: {limit: 3, windowSec: 300},
  getAnalyticsDashboard: {limit: 20, windowSec: 60},
  getUserAnalyticsDetail: {limit: 30, windowSec: 60},
  getPlayerActivityLogs: {limit: 30, windowSec: 60},
};

/**
 * Băm khóa để làm document id (không lưu email/IP thô trong Firestore).
 * @param {string} raw Chuỗi gốc
 * @return {string} Chuỗi hex 40 ký tự
 */
function hashKey(raw) {
  return crypto.createHash("sha256").update(String(raw)).digest("hex").slice(0, 40);
}

/**
 * Lấy địa chỉ IP của client từ request Callable hoặc HTTP.
 * @param {object} request Request Callable (có rawRequest) hoặc request HTTP
 * @return {string} IP hoặc "unknown"
 */
function getClientIp(request) {
  const raw = (request && request.rawRequest) ? request.rawRequest : request;
  if (!raw) return "unknown";
  const forwarded = raw.headers && raw.headers["x-forwarded-for"];
  if (typeof forwarded === "string" && forwarded.trim()) {
    return forwarded.split(",")[0].trim().slice(0, 64);
  }
  return String(raw.ip || "unknown").slice(0, 64);
}

/**
 * Dọn bớt bucket RAM đã hết hạn để tránh phình bộ nhớ.
 * @param {number} nowMs Thời điểm hiện tại
 */
function pruneMemoryBuckets(nowMs) {
  if (memoryBuckets.size < MEMORY_MAX_ENTRIES) return;
  for (const [key, bucket] of memoryBuckets) {
    if (bucket.resetAt <= nowMs) memoryBuckets.delete(key);
  }
  if (memoryBuckets.size >= MEMORY_MAX_ENTRIES) {
    memoryBuckets.clear();
  }
}

/**
 * Tiêu thụ 1 lượt trong bộ đếm RAM (cửa sổ cố định).
 * @param {string} key Khóa bộ đếm
 * @param {number} limit Số lượt tối đa
 * @param {number} windowSec Độ dài cửa sổ (giây)
 * @return {{allowed: boolean, retryAfterSec: number}} Kết quả
 */
function consumeMemory(key, limit, windowSec) {
  const nowMs = Date.now();
  pruneMemoryBuckets(nowMs);

  let bucket = memoryBuckets.get(key);
  if (!bucket || bucket.resetAt <= nowMs) {
    bucket = {count: 0, resetAt: nowMs + windowSec * 1000};
    memoryBuckets.set(key, bucket);
  }
  bucket.count += 1;
  if (bucket.count > limit) {
    return {
      allowed: false,
      retryAfterSec: Math.max(1, Math.ceil((bucket.resetAt - nowMs) / 1000)),
    };
  }
  return {allowed: true, retryAfterSec: 0};
}

/**
 * Tiêu thụ 1 lượt trong bộ đếm Firestore dùng chung giữa các instance.
 * Fail-open nếu Firestore lỗi.
 * @param {string} key Khóa bộ đếm
 * @param {number} limit Số lượt tối đa
 * @param {number} windowSec Độ dài cửa sổ (giây)
 * @return {Promise<{allowed: boolean, retryAfterSec: number}>} Kết quả
 */
async function consumePersistent(key, limit, windowSec) {
  try {
    const db = admin.firestore();
    const ref = db.collection("RateLimits").doc(hashKey(key));
    const nowMs = Date.now();

    return await db.runTransaction(async (tx) => {
      const snap = await tx.get(ref);
      let count = 0;
      let windowStartMs = nowMs;
      if (snap.exists) {
        const d = snap.data() || {};
        const startMs = Number(d.WindowStartMs) || 0;
        if (startMs > 0 && nowMs - startMs < windowSec * 1000) {
          count = Number(d.Count) || 0;
          windowStartMs = startMs;
        }
      }
      count += 1;
      const resetAtMs = windowStartMs + windowSec * 1000;
      tx.set(ref, {
        Count: count,
        WindowStartMs: windowStartMs,
        ExpiresAt: new Date(resetAtMs + 3600 * 1000),
      });
      if (count > limit) {
        return {
          allowed: false,
          retryAfterSec: Math.max(1, Math.ceil((resetAtMs - nowMs) / 1000)),
        };
      }
      return {allowed: true, retryAfterSec: 0};
    });
  } catch (err) {
    logger.warn(`[rateLimiter] Persistent counter lỗi (fail-open): ${err.message}`);
    return {allowed: true, retryAfterSec: 0};
  }
}

/**
 * Tạo lỗi resource-exhausted chuẩn cho client.
 * @param {number} retryAfterSec Số giây cần chờ
 * @return {HttpsError} Lỗi HttpsError
 */
function buildRateLimitError(retryAfterSec) {
  return new HttpsError(
      "resource-exhausted",
      `${RATE_LIMIT_MESSAGE_PREFIX}. Vui lòng thử lại sau ${retryAfterSec} giây.`,
      {retryAfterSeconds: retryAfterSec},
  );
}

/**
 * Kiểm tra giới hạn tần suất của 1 lời gọi Callable theo UID + IP.
 * @param {object} request Request Callable
 * @param {string} ruleName Tên rule trong bảng RULES (thường là tên function)
 * @return {Promise<void>} Ném HttpsError("resource-exhausted") khi vượt giới hạn
 */
async function enforceRateLimit(request, ruleName) {
  const rule = RULES[ruleName] || DEFAULT_RULE;
  const windows = Array.isArray(rule.windows) ?
    rule.windows :
    [{limit: rule.limit || DEFAULT_RULE.limit, windowSec: rule.windowSec || DEFAULT_RULE.windowSec}];

  const uid = request && request.auth && request.auth.uid ? request.auth.uid : "";
  const ip = getClientIp(request);

  const checks = [];
  for (let i = 0; i < windows.length; i++) {
    const w = windows[i];
    if (uid) {
      checks.push({key: `${ruleName}|u|${uid}|${w.windowSec}`, limit: w.limit, windowSec: w.windowSec});
    }
    if (ip && ip !== "unknown") {
      const ipLimit = rule.ipLimit ||
        (uid ? w.limit * IP_MULTIPLIER_FOR_AUTHED : w.limit);
      checks.push({key: `${ruleName}|i|${ip}|${w.windowSec}`, limit: ipLimit, windowSec: w.windowSec});
    }
  }

  // Tầng 1: RAM (rẻ, chặn flood trước khi đụng Firestore)
  let worstRetry = 0;
  for (let i = 0; i < checks.length; i++) {
    const c = checks[i];
    const res = consumeMemory(c.key, c.limit, c.windowSec);
    if (!res.allowed) worstRetry = Math.max(worstRetry, res.retryAfterSec);
  }
  if (worstRetry > 0) {
    throw buildRateLimitError(worstRetry);
  }

  // Tầng 2: Firestore dùng chung giữa instance (chỉ rule nhạy cảm)
  if (rule.persistent) {
    const results = await Promise.all(
        checks.map((c) => consumePersistent(c.key, c.limit, c.windowSec)),
    );
    for (let i = 0; i < results.length; i++) {
      if (!results[i].allowed) {
        worstRetry = Math.max(worstRetry, results[i].retryAfterSec);
      }
    }
    if (worstRetry > 0) {
      throw buildRateLimitError(worstRetry);
    }
  }
}

/**
 * Giới hạn tần suất cho endpoint HTTP (onRequest) theo IP, chỉ dùng RAM.
 * @param {object} req Request HTTP
 * @param {string} name Tên endpoint
 * @param {number} limit Số lượt tối đa mỗi cửa sổ
 * @param {number} windowSec Độ dài cửa sổ (giây)
 * @return {{allowed: boolean, retryAfterSec: number}} Kết quả
 */
function checkHttpRateLimit(req, name, limit, windowSec) {
  const ip = getClientIp(req);
  return consumeMemory(`${name}|http|${ip}|${windowSec}`, limit, windowSec);
}

/**
 * Xóa các bộ đếm đã hết hạn trong một collection (RateLimits / LoginThrottle).
 * @param {string} collectionName Tên collection trên Master DB
 * @param {number} maxBatches Số batch tối đa mỗi lần chạy
 * @return {Promise<number>} Số document đã xóa
 */
async function purgeExpiredDocs(collectionName, maxBatches) {
  const db = admin.firestore();
  let deleted = 0;
  for (let i = 0; i < maxBatches; i++) {
    const snap = await db.collection(collectionName)
        .where("ExpiresAt", "<", new Date())
        .limit(400)
        .get();
    if (snap.empty) break;
    const batch = db.batch();
    snap.forEach((d) => batch.delete(d.ref));
    await batch.commit();
    deleted += snap.size;
    if (snap.size < 400) break;
  }
  return deleted;
}

module.exports = {
  RATE_LIMIT_MESSAGE_PREFIX,
  RULES,
  hashKey,
  getClientIp,
  consumeMemory,
  consumePersistent,
  buildRateLimitError,
  enforceRateLimit,
  checkHttpRateLimit,
  purgeExpiredDocs,
};
