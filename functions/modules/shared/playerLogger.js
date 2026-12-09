const crypto = require("crypto");
const {FieldValue} = require("firebase-admin/firestore");

const VALID_LOG_CATEGORIES = [
  "AUTH",
  "BATTLE",
  "GACHA",
  "HERO",
  "EQUIPMENT",
  "ITEM",
  "SHOP",
  "TUTORIAL",
  "MAIL",
  "GIFTCODE",
  "ADMIN",
  "SYSTEM",
];

const VN_OFFSET_MS = 7 * 60 * 60 * 1000;

/**
 * Chuyển timestamp (ms hoặc ISO string) sang khóa ngày theo múi giờ Việt Nam (UTC+7).
 * @param {number|string|Date} [input] Thời điểm cần chuyển
 * @return {string} Chuỗi YYYY-MM-DD
 */
function getVietnamDateKey(input) {
  let ms = Date.now();
  if (typeof input === "number" && Number.isFinite(input)) {
    ms = input;
  } else if (input instanceof Date && !Number.isNaN(input.getTime())) {
    ms = input.getTime();
  } else if (typeof input === "string" && input.trim()) {
    const parsed = Date.parse(input.trim());
    if (!Number.isNaN(parsed)) ms = parsed;
  }
  const vnDate = new Date(ms + VN_OFFSET_MS);
  const y = vnDate.getUTCFullYear();
  const m = String(vnDate.getUTCMonth() + 1).padStart(2, "0");
  const d = String(vnDate.getUTCDate()).padStart(2, "0");
  return `${y}-${m}-${d}`;
}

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
 * Tạo payload cập nhật nguyên tử cho Users/{uid}/UserData/Stats từ ActivityLog doc.
 * Không cần đọc trước Stats doc (0 extra reads).
 * @param {object} doc Document ActivityLog vừa dựng
 * @return {object} Object dùng cho set(..., {merge: true})
 */
function buildPlayerStatsIncrement(doc) {
  const inc = (n) => FieldValue.increment(n);
  const action = String((doc && doc.Action) || "").toUpperCase();
  const meta = (doc && doc.Metadata && typeof doc.Metadata === "object") ?
    doc.Metadata :
    {};
  const walletDelta = (doc && doc.WalletDelta &&
    typeof doc.WalletDelta === "object") ?
    doc.WalletDelta :
    null;

  const patch = {
    TotalActions: inc(1),
    LastActiveAt: doc.CreatedAt,
    LastActiveDate: getVietnamDateKey(doc.TimestampMs),
    LastAction: action,
    UpdatedAt: doc.CreatedAt,
  };

  if (walletDelta) {
    if (walletDelta.GoldChange > 0) {
      patch.TotalGoldEarned = inc(walletDelta.GoldChange);
    } else if (walletDelta.GoldChange < 0) {
      patch.TotalGoldSpent = inc(Math.abs(walletDelta.GoldChange));
    }

    if (walletDelta.GemsChange > 0) {
      patch.TotalGemsEarned = inc(walletDelta.GemsChange);
    } else if (walletDelta.GemsChange < 0) {
      patch.TotalGemsSpent = inc(Math.abs(walletDelta.GemsChange));
    }

    if (walletDelta.EnergyChange < 0) {
      patch.TotalEnergySpent = inc(Math.abs(walletDelta.EnergyChange));
    }
  }

  switch (action) {
    case "START_STAGE":
      patch.BattleStarts = inc(1);
      if (toSafeInt(meta.energyDeducted, 0) > 0 && !walletDelta) {
        patch.TotalEnergySpent = inc(toSafeInt(meta.energyDeducted, 0));
      }
      break;
    case "CLAIM_STAGE_REWARD":
      patch.BattleWins = inc(1);
      break;
    case "CLAIM_CHAPTER_CHEST":
      patch.ChapterChestClaims = inc(1);
      break;
    case "ARENA_JOIN":
      patch.ArenaJoins = inc(1);
      break;
    case "ARENA_BATTLE_RESULT":
      patch.ArenaMatches = inc(1);
      if (meta.isVictory) {
        patch.ArenaWins = inc(1);
      } else {
        patch.ArenaLosses = inc(1);
      }
      if (toSafeInt(meta.goldReward, 0) > 0 && !walletDelta) {
        patch.TotalGoldEarned = inc(toSafeInt(meta.goldReward, 0));
      }
      break;
    case "ROLL_HERO_GACHA": {
      const rolls = Math.max(1, toSafeInt(meta.rollCount, 1));
      patch.GachaSessions = inc(1);
      patch.TotalGachaRolls = inc(rolls);
      if (rolls >= 10) {
        patch.GachaTenPulls = inc(1);
      }
      if (meta.costType === "ticket") {
        patch.GachaTicketsSpent = inc(Math.max(0, toSafeInt(meta.costAmount, 0)));
      } else if (meta.costType === "gems" && !walletDelta) {
        const gemsAmt = Math.max(0, toSafeInt(meta.costAmount, 0));
        if (gemsAmt > 0) {
          patch.GachaGemsSpent = inc(gemsAmt);
          patch.TotalGemsSpent = inc(gemsAmt);
        }
      } else if (meta.costType === "gems" && walletDelta &&
          walletDelta.GemsChange < 0) {
        patch.GachaGemsSpent = inc(Math.abs(walletDelta.GemsChange));
      }
      if (Array.isArray(meta.newHeroIds) && meta.newHeroIds.length > 0) {
        patch.GachaNewHeroesCount = inc(meta.newHeroIds.length);
      }
      break;
    }
    case "LEVEL_UP_HERO_BATCH":
      patch.HeroLevelUps = inc(1);
      break;
    case "PROMOTE_HERO_QUALITY":
      patch.HeroQualityPromotes = inc(1);
      break;
    case "PROMOTE_HERO_STAR":
      patch.HeroStarPromotes = inc(1);
      break;
    case "SUMMON_HERO_FROM_SHARD":
      patch.HeroSummonsFromShard = inc(1);
      break;
    case "EQUIP_HERO_EQUIPMENT":
      patch.EquipChanges = inc(1);
      break;
    case "ENHANCE_EQUIPMENT":
      patch.EquipEnhances = inc(1);
      break;
    case "SALVAGE_EQUIPMENTS":
      patch.EquipSalvages = inc(1);
      break;
    case "SHOP_PURCHASE": {
      patch.ShopPurchases = inc(1);
      const cost = Math.max(0, toSafeInt(meta.totalCost, 0));
      if (cost > 0) {
        if (meta.currencyType === "gold") {
          patch.ShopGoldSpent = inc(cost);
          if (!walletDelta) patch.TotalGoldSpent = inc(cost);
        } else {
          patch.ShopGemsSpent = inc(cost);
          if (!walletDelta) patch.TotalGemsSpent = inc(cost);
        }
      }
      break;
    }
    case "REDEEM_GIFTCODE":
      patch.GiftcodesRedeemed = inc(1);
      break;
    case "CLAIM_MAIL_REWARD":
    case "CLAIM_ALL_MAIL_REWARDS":
      patch.MailClaims = inc(1);
      break;
    case "USE_CONSUMABLE_ITEM":
      patch.ItemsUsed = inc(1);
      break;
    default:
      break;
  }

  return patch;
}

/**
 * Ghi nhận nhật ký hoạt động của người chơi ngay bên trong Firestore Transaction.
 * Đồng thời cộng dồn Users/{uid}/UserData/Stats với 0 lượt đọc thêm.
 * @param {object} tx Đối tượng Transaction của Firestore
 * @param {object} shardDb Instance Firestore của Server Shard
 * @param {string} uid UID người chơi
 * @param {object} payload Thông tin chi tiết hành động
 * @return {object} Document log vừa được đưa vào Transaction
 */
function recordPlayerActivityInTx(tx, shardDb, uid, payload) {
  const doc = buildActivityLogDoc(uid, payload);
  const userRef = shardDb.collection("Users").doc(doc.UserId);
  const logRef = userRef.collection("ActivityLogs").doc(doc.LogId);
  const statsRef = userRef.collection("UserData").doc("Stats");
  tx.set(logRef, doc);
  tx.set(statsRef, buildPlayerStatsIncrement(doc), {merge: true});
  return doc;
}

/**
 * Ghi nhận nhật ký hoạt động của người chơi ngay bên trong Firestore WriteBatch.
 * Đồng thời cộng dồn Users/{uid}/UserData/Stats với 0 lượt đọc thêm.
 * @param {object} batch Đối tượng WriteBatch của Firestore
 * @param {object} shardDb Instance Firestore của Server Shard
 * @param {string} uid UID người chơi
 * @param {object} payload Thông tin chi tiết hành động
 * @return {object} Document log vừa được đưa vào Batch
 */
function recordPlayerActivityInBatch(batch, shardDb, uid, payload) {
  const doc = buildActivityLogDoc(uid, payload);
  const userRef = shardDb.collection("Users").doc(doc.UserId);
  const logRef = userRef.collection("ActivityLogs").doc(doc.LogId);
  const statsRef = userRef.collection("UserData").doc("Stats");
  batch.set(logRef, doc);
  batch.set(statsRef, buildPlayerStatsIncrement(doc), {merge: true});
  return doc;
}

module.exports = {
  VALID_LOG_CATEGORIES,
  getVietnamDateKey,
  buildWalletDelta,
  buildItemsDelta,
  buildActivityLogDoc,
  buildPlayerStatsIncrement,
  recordPlayerActivityInTx,
  recordPlayerActivityInBatch,
};
