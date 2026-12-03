const crypto = require("crypto");

const VALID_LOG_CATEGORIES = [
  "AUTH",
  "BATTLE",
  "GACHA",
  "HERO",
  "EQUIPMENT",
  "ITEM",
  "MAIL",
  "GIFTCODE",
  "ADMIN",
  "SYSTEM",
];

/**
 * Chuẩn hóa số nguyên an toàn cho số dư ví hoặc số lượng vật phẩm.
 * @param {*} raw Giá trị thô
 * @param {number} fallback Giá trị mặc định
 * @return {number} Số nguyên đã chuẩn hóa
 */
function toSafeInt(raw, fallback = 0) {
  const n = Number(raw);
  if (!Number.isFinite(n)) return fallback;
  return Math.trunc(n);
}

/**
 * Dựng cấu trúc WalletDelta đối chiếu số dư trước và sau giao dịch.
 * @param {object|null} before Trạng thái ví trước thao tác
 * @param {object|null} after Trạng thái ví sau thao tác
 * @return {object|null} Đối tượng WalletDelta hoặc null
 */
function buildWalletDelta(before, after) {
  if (!before && !after) return null;
  const b = before && typeof before === "object" ? before : {};
  const a = after && typeof after === "object" ? after : b;

  const goldBefore = toSafeInt(b.Gold, 0);
  const goldAfter = toSafeInt(
      a.Gold !== undefined ? a.Gold : goldBefore,
      goldBefore,
  );

  const gemsBefore = toSafeInt(b.Gems, 0);
  const gemsAfter = toSafeInt(
      a.Gems !== undefined ? a.Gems : gemsBefore,
      gemsBefore,
  );

  const energyBefore = toSafeInt(b.Energy, 0);
  const energyAfter = toSafeInt(
      a.Energy !== undefined ? a.Energy : energyBefore,
      energyBefore,
  );

  return {
    GoldBefore: goldBefore,
    GoldAfter: goldAfter,
    GoldChange: goldAfter - goldBefore,
    GemsBefore: gemsBefore,
    GemsAfter: gemsAfter,
    GemsChange: gemsAfter - gemsBefore,
    EnergyBefore: energyBefore,
    EnergyAfter: energyAfter,
    EnergyChange: energyAfter - energyBefore,
  };
}

/**
 * Chuẩn hóa danh sách vật phẩm biến động (Consumed / Rewarded).
 * Hỗ trợ cả mảng [{ ItemId, ItemName, Quantity }] hoặc object { item_01: 5 }.
 * @param {Array|object|null} raw Danh sách vật phẩm thô
 * @return {Array<{ItemId: string, ItemName: string, Quantity: number}>}
 */
function normalizeItemEntries(raw) {
  if (!raw) return [];
  const list = [];

  if (Array.isArray(raw)) {
    for (let i = 0; i < raw.length; i++) {
      const it = raw[i];
      if (!it || typeof it !== "object") continue;
      const itemId = String(it.ItemId || it.itemId || "").trim();
      const qty = toSafeInt(
          it.Quantity !== undefined ? it.Quantity : it.quantity,
          0,
      );
      if (!itemId || qty <= 0) continue;
      const itemName = String(
          it.ItemName || it.itemName || itemId,
      ).trim().slice(0, 120);
      list.push({
        ItemId: itemId,
        ItemName: itemName || itemId,
        Quantity: qty,
      });
    }
    return list;
  }

  if (typeof raw === "object") {
    for (const [k, v] of Object.entries(raw)) {
      const itemId = String(k || "").trim();
      const qty = toSafeInt(v, 0);
      if (!itemId || qty <= 0) continue;
      list.push({
        ItemId: itemId,
        ItemName: itemId,
        Quantity: qty,
      });
    }
  }

  return list;
}

/**
 * Chuẩn hóa cấu trúc ItemsDelta gồm Consumed và Rewarded.
 * @param {object|null} raw Đối tượng itemsDelta thô
 * @return {{Consumed: Array, Rewarded: Array}}
 */
function buildItemsDelta(raw) {
  const obj = raw && typeof raw === "object" ? raw : {};
  return {
    Consumed: normalizeItemEntries(obj.Consumed || obj.consumed),
    Rewarded: normalizeItemEntries(obj.Rewarded || obj.rewarded),
  };
}

/**
 * Khởi tạo Document ActivityLog chuẩn hóa cho người chơi trên Shard DB.
 * @param {string} uid UID của người chơi
 * @param {object} payload Dữ liệu hành động cần ghi log
 * @return {object} Document ActivityLog hoàn chỉnh
 */
function buildActivityLogDoc(uid, payload = {}) {
  const nowMs = Date.now();
  const nowIso = (typeof payload.createdAt === "string" &&
    payload.createdAt.trim()) ?
    payload.createdAt.trim() :
    new Date(nowMs).toISOString();

  const randHex = crypto.randomBytes(3).toString("hex");
  const logId = (typeof payload.logId === "string" && payload.logId.trim()) ?
    payload.logId.trim() :
    `LOG_${nowMs}_${randHex}`;

  const rawCat = String(payload.category || "SYSTEM").trim().toUpperCase();
  const category = VALID_LOG_CATEGORIES.includes(rawCat) ? rawCat : "SYSTEM";
  const action = String(payload.action || "UNKNOWN_ACTION")
      .trim()
      .toUpperCase();
  const status = String(payload.status || "SUCCESS").trim().toUpperCase();
  const serverId = String(payload.serverId || "server-1").trim() || "server-1";
  const summary = String(payload.summary || "").trim().slice(0, 1000);

  let walletDelta = null;
  if (payload.walletDelta && typeof payload.walletDelta === "object") {
    if (
      payload.walletDelta.GoldBefore !== undefined ||
      payload.walletDelta.GemsBefore !== undefined ||
      payload.walletDelta.EnergyBefore !== undefined
    ) {
      walletDelta = buildWalletDelta(
          {
            Gold: payload.walletDelta.GoldBefore,
            Gems: payload.walletDelta.GemsBefore,
            Energy: payload.walletDelta.EnergyBefore,
          },
          {
            Gold: payload.walletDelta.GoldAfter,
            Gems: payload.walletDelta.GemsAfter,
            Energy: payload.walletDelta.EnergyAfter,
          },
      );
    } else {
      walletDelta = buildWalletDelta(
          payload.walletDelta.before,
          payload.walletDelta.after,
      );
    }
  } else if (payload.walletBefore || payload.walletAfter) {
    walletDelta = buildWalletDelta(payload.walletBefore, payload.walletAfter);
  }

  const itemsDelta = buildItemsDelta(payload.itemsDelta);
  const metadata =
    payload.metadata && typeof payload.metadata === "object" ?
      payload.metadata :
      {};

  return {
    LogId: logId,
    UserId: String(uid || "").trim(),
    ServerId: serverId,
    Category: category,
    Action: action,
    Status: status,
    Summary: summary,
    WalletDelta: walletDelta,
    ItemsDelta: itemsDelta,
    Metadata: metadata,
    TimestampMs: nowMs,
    CreatedAt: nowIso,
  };
}

/**
 * Ghi nhận nhật ký hoạt động của người chơi ngay bên trong Firestore Transaction.
 * Không phát sinh thêm network round-trip.
 * @param {object} tx Đối tượng Transaction của Firestore
 * @param {object} shardDb Instance Firestore của Server Shard
 * @param {string} uid UID người chơi
 * @param {object} payload Thông tin chi tiết hành động
 * @return {object} Document log vừa được đưa vào Transaction
 */
function recordPlayerActivityInTx(tx, shardDb, uid, payload) {
  const doc = buildActivityLogDoc(uid, payload);
  const logRef = shardDb
      .collection("Users")
      .doc(doc.UserId)
      .collection("ActivityLogs")
      .doc(doc.LogId);
  tx.set(logRef, doc);
  return doc;
}

/**
 * Ghi nhận nhật ký hoạt động của người chơi ngay bên trong Firestore WriteBatch.
 * Không phát sinh thêm network round-trip.
 * @param {object} batch Đối tượng WriteBatch của Firestore
 * @param {object} shardDb Instance Firestore của Server Shard
 * @param {string} uid UID người chơi
 * @param {object} payload Thông tin chi tiết hành động
 * @return {object} Document log vừa được đưa vào Batch
 */
function recordPlayerActivityInBatch(batch, shardDb, uid, payload) {
  const doc = buildActivityLogDoc(uid, payload);
  const logRef = shardDb
      .collection("Users")
      .doc(doc.UserId)
      .collection("ActivityLogs")
      .doc(doc.LogId);
  batch.set(logRef, doc);
  return doc;
}

module.exports = {
  VALID_LOG_CATEGORIES,
  buildWalletDelta,
  buildItemsDelta,
  buildActivityLogDoc,
  recordPlayerActivityInTx,
  recordPlayerActivityInBatch,
};
