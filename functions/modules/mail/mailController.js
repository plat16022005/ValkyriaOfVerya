const {HttpsError} = require("firebase-functions/v2/https");
const {onCallSecure} = require("../shared/secureCall");
const logger = require("firebase-functions/logger");
const admin = require("firebase-admin");
const {resolveShard} = require("../shared/serverGuard");
const E = require("../shared/equipmentConfig");
const {recordPlayerActivityInTx} = require("../shared/playerLogger");
const {trackGameplayEvent} = require("../analytics/analyticsTracker");

const MAIL_ID_RE = /^[A-Za-z0-9_-]{4,64}$/;
const ITEM_ID_RE = /^[A-Za-z0-9_-]{1,80}$/;
const VALID_CATEGORIES = [
  "NOTICE",
  "COMPENSATION",
  "REWARD",
  "SUPPORT",
  "EVENT",
];

/**
 * Bắt buộc người gọi phải đăng nhập Firebase Auth và trả về UID thật.
 * @param {object} request Yêu cầu Callable
 * @param {string} label Mô tả hành động
 * @return {string} UID người chơi
 */
function requireUid(request, label) {
  if (!request.auth || !request.auth.uid) {
    throw new HttpsError(
        "unauthenticated",
        `Yêu cầu đăng nhập trước khi ${label}.`,
    );
  }
  return request.auth.uid;
}

/**
 * Chuẩn hóa số nguyên trong khoảng [min, max].
 * @param {*} raw Giá trị thô
 * @param {number} min Cận dưới
 * @param {number} max Cận trên
 * @param {number} fallback Giá trị dự phòng
 * @return {number} Số nguyên đã kẹp
 */
function clampInt(raw, min, max, fallback) {
  const n = Number(raw);
  if (!Number.isFinite(n)) return fallback;
  return Math.max(min, Math.min(max, Math.trunc(n)));
}

/**
 * Kiểm tra xem thư đã hết hạn hay chưa.
 * @param {string} expiresAt Chuỗi ISO 8601
 * @param {number} nowMs Thời gian hiện tại (ms)
 * @return {boolean} true nếu đã hết hạn
 */
function isExpired(expiresAt, nowMs) {
  if (!expiresAt || typeof expiresAt !== "string" || !expiresAt.trim()) {
    return false;
  }
  const ts = Date.parse(expiresAt.trim());
  return !Number.isNaN(ts) && ts <= nowMs;
}

/**
 * Chuẩn hóa cấu trúc phần thưởng đính kèm của một bức thư.
 * @param {*} raw Dữ liệu Rewards thô
 * @return {{Gold: number, Gems: number, Energy: number, Items: Array}}
 */
function normalizeRewards(raw) {
  const obj = raw && typeof raw === "object" ? raw : {};
  const gold = clampInt(obj.Gold, 0, 1000000000, 0);
  const gems = clampInt(obj.Gems, 0, 10000000, 0);
  const energy = clampInt(obj.Energy, 0, 100000, 0);
  const rawItems = Array.isArray(obj.Items) ? obj.Items : [];

  const items = [];
  for (let i = 0; i < rawItems.length; i++) {
    const it = rawItems[i];
    if (!it || typeof it !== "object") continue;
    const itemId = typeof it.ItemId === "string" ? it.ItemId.trim() : "";
    if (!itemId || !ITEM_ID_RE.test(itemId)) continue;
    const quantity = clampInt(it.Quantity, 1, 999999, 1);
    const rarity = clampInt(it.Rarity, 0, 4, 0);
    const itemName =
      typeof it.ItemName === "string" && it.ItemName.trim() ?
        it.ItemName.trim().slice(0, 120) :
        itemId;
    items.push({
      ItemId: itemId,
      ItemName: itemName,
      Quantity: quantity,
      Rarity: rarity,
      ...(it.CustomEquipment && typeof it.CustomEquipment === "object" ?
        {CustomEquipment: it.CustomEquipment} :
        {}),
    });
  }

  return {
    Gold: gold,
    Gems: gems,
    Energy: energy,
    Items: items,
  };
}

/**
 * Kiểm tra xem bộ phần thưởng có chứa bất kỳ tiền tệ hoặc vật phẩm nào không.
 * @param {{Gold: number, Gems: number, Energy: number, Items: Array}} rewards
 * @return {boolean}
 */
function computeHasRewards(rewards) {
  if (!rewards) return false;
  return (
    rewards.Gold > 0 ||
    rewards.Gems > 0 ||
    rewards.Energy > 0 ||
    (Array.isArray(rewards.Items) && rewards.Items.length > 0)
  );
}

/**
 * Chuẩn hóa một document thư (Global hoặc Personal) kèm trạng thái đọc/nhận của người chơi.
 * @param {string} docId ID của document
 * @param {object} raw Dữ liệu thô từ Firestore
 * @param {string} serverId Mã shard server
 * @param {string} forcedType 'global' hoặc 'personal'
 * @param {object} mailStateMap Bản đồ trạng thái thư global từ UserData/MailState
 * @return {object|null} Document thư đã chuẩn hóa hoặc null nếu bị thu hồi/xóa/hết hạn
 */
function normalizePlayerMail(
    docId,
    raw,
    serverId,
    forcedType,
    mailStateMap,
) {
  if (!raw || typeof raw !== "object") return null;

  const status = typeof raw.Status === "string" ?
    raw.Status.trim().toUpperCase() : "SENT";
  if (status !== "SENT") return null;

  const expiresAt = typeof raw.ExpiresAt === "string" ?
    raw.ExpiresAt.trim() : "";
  if (isExpired(expiresAt, Date.now())) return null;

  const mailId = (typeof raw.MailId === "string" && raw.MailId.trim()) ?
    raw.MailId.trim() : docId;
  const type = forcedType || (raw.Type === "personal" ? "personal" : "global");

  const stateEntry =
    (mailStateMap && typeof mailStateMap[mailId] === "object" &&
      mailStateMap[mailId]) || {};
  if (stateEntry.IsDeleted === true) return null;

  const rawCat = typeof raw.Category === "string" ?
    raw.Category.trim().toUpperCase() : "NOTICE";
  const category = VALID_CATEGORIES.includes(rawCat) ? rawCat : "NOTICE";

  const rewards = normalizeRewards(raw.Rewards);
  const hasRewards = computeHasRewards(rewards);

  let isRead = false;
  let isClaimed = false;
  let claimedAt = "";

  if (type === "personal") {
    isRead = raw.IsRead === true || stateEntry.IsRead === true;
    isClaimed = raw.IsClaimed === true || stateEntry.IsClaimed === true;
    claimedAt = (typeof raw.ClaimedAt === "string" && raw.ClaimedAt.trim()) ?
      raw.ClaimedAt.trim() :
      (typeof stateEntry.ClaimedAt === "string" ? stateEntry.ClaimedAt : "");
  } else {
    isRead = stateEntry.IsRead === true;
    isClaimed = stateEntry.IsClaimed === true;
    claimedAt = typeof stateEntry.ClaimedAt === "string" ?
      stateEntry.ClaimedAt.trim() : "";
  }

  const createdAt = (typeof raw.CreatedAt === "string" && raw.CreatedAt.trim()) ?
    raw.CreatedAt.trim() : new Date().toISOString();

  return {
    MailId: mailId,
    ServerId: (typeof raw.ServerId === "string" && raw.ServerId.trim()) ?
      raw.ServerId.trim() : serverId,
    Type: type,
    Category: category,
    Title: (typeof raw.Title === "string" && raw.Title.trim()) ?
      raw.Title.trim() : mailId,
    Content: typeof raw.Content === "string" ? raw.Content : "",
    SenderName: (typeof raw.SenderName === "string" && raw.SenderName.trim()) ?
      raw.SenderName.trim() : "Hội Đồng Veyra",
    ReceiverId: typeof raw.ReceiverId === "string" ? raw.ReceiverId.trim() : "",
    ReceiverName: typeof raw.ReceiverName === "string" ?
      raw.ReceiverName.trim() : "",
    HasRewards: hasRewards,
    Rewards: rewards,
    ReferenceTicketId: typeof raw.ReferenceTicketId === "string" ?
      raw.ReferenceTicketId.trim() : "",
    Status: "SENT",
    IsRead: isRead,
    IsClaimed: isClaimed,
    ClaimedAt: claimedAt,
    ExpiresAt: expiresAt,
    CreatedAt: createdAt,
    UpdatedAt: (typeof raw.UpdatedAt === "string" && raw.UpdatedAt.trim()) ?
      raw.UpdatedAt.trim() : createdAt,
  };
}

/**
 * Tra cứu bảng ItemConfigs trên (default) DB cho danh sách mã vật phẩm để phân biệt
 * Trang bị động (Type === 2) và Vật phẩm xếp chồng trong Inventory.
 * @param {string[]} itemIds Danh sách ItemId
 * @return {Promise<Map<string, object>>}
 */
async function loadItemConfigsMap(itemIds) {
  const unique = [...new Set(itemIds.filter((id) => id && ITEM_ID_RE.test(id)))];
  const map = new Map();
  if (unique.length === 0) return map;

  const col = admin.firestore().collection("ItemConfigs");
  const snaps = await Promise.all(
      unique.map((id) => col.doc(id).get().catch(() => null)),
  );
  for (let i = 0; i < snaps.length; i++) {
    const snap = snaps[i];
    if (snap && snap.exists) {
      map.set(unique[i], snap.data() || {});
    }
  }
  return map;
}

/**
 * Cộng dồn phần thưởng từ một hoặc nhiều thư vào Wallet, Inventory và Equipments.
 * @param {Array<object>} mailsToClaim Danh sách thư cần nhận thưởng
 * @param {object} wallet Dữ liệu Wallet hiện tại
 * @param {object} inventory Dữ liệu Inventory hiện tại
 * @param {object} equipments Dữ liệu Equipments hiện tại
 * @param {Map<string, object>} itemConfigsMap Bảng cấu hình vật phẩm từ (default)/ItemConfigs
 * @return {{
 *   newWallet: object,
 *   walletPatch: object,
 *   newInventory: object,
 *   invPatch: object,
 *   createdEquipments: object,
 *   totalRewards: {Gold: number, Gems: number, Energy: number, Items: Array}
 * }}
 */
function applyMailRewardsToPlayerState(
    mailsToClaim,
    wallet,
    inventory,
    equipments,
    itemConfigsMap,
) {
  let addGold = 0;
  let addGems = 0;
  let addEnergy = 0;
  const itemSummaryMap = new Map();

  const newInventory = {...(inventory || {})};
  const invPatch = {};
  const createdEquipments = {};
  let currentEquipCount = Object.keys(equipments || {}).length;

  for (let i = 0; i < mailsToClaim.length; i++) {
    const mail = mailsToClaim[i];
    const r = normalizeRewards(mail.Rewards);
    addGold += r.Gold;
    addGems += r.Gems;
    addEnergy += r.Energy;

    for (let j = 0; j < r.Items.length; j++) {
      const it = r.Items[j];
      const itemId = it.ItemId;
      const qty = it.Quantity;
      const rarity = clampInt(it.Rarity, 0, 4, 0);
      const cfg = itemConfigsMap ? itemConfigsMap.get(itemId) : null;

      const customSpec =
        it.CustomEquipment && typeof it.CustomEquipment === "object" ?
          it.CustomEquipment :
          null;
      const customSlot = customSpec ? Number(customSpec.Slot) : 0;

      // Nếu là mẫu Trang bị (Type === 2) và có ô Slot hợp lệ (1..6) => sinh thực thể trang bị vào UserData/Equipments
      const isDynamicEquip =
        (customSpec &&
          Number.isInteger(customSlot) &&
          customSlot >= 1 &&
          customSlot <= E.EQUIP_SLOT_COUNT) ||
        (cfg &&
          Number(cfg.Type) === E.ITEM_TYPE_EQUIPMENT &&
          Number.isInteger(Number(cfg.Slot)) &&
          Number(cfg.Slot) >= 1 &&
          Number(cfg.Slot) <= E.EQUIP_SLOT_COUNT);

      if (isDynamicEquip) {
        const slot =
          customSlot >= 1 && customSlot <= E.EQUIP_SLOT_COUNT ?
            customSlot :
            Number(cfg.Slot);
        const canCreate = Math.max(
            0,
            Math.min(qty, E.MAX_EQUIPMENTS - currentEquipCount),
        );
        for (let k = 0; k < canCreate; k++) {
          const equipUid = E.newEquipUid();
          if (
            customSpec &&
            customSpec.MainStat &&
            typeof customSpec.MainStat === "object"
          ) {
            const specRarity = E.clampRarity(
                customSpec.Rarity !== undefined ? customSpec.Rarity : rarity,
            );
            const specLv = E.clampEnhanceLevel(
                customSpec.EnhanceLevel || 0,
                specRarity,
            );
            const mainType = Number(customSpec.MainStat.StatType) || 1;
            const mainBase = E.formatRollValue(
                mainType,
                Number(customSpec.MainStat.BaseValue) || 0,
            );
            const mainVal = E.computeMainStatValue(
                mainType,
                mainBase,
                specRarity,
                specLv,
            );
            const rawSubs = Array.isArray(customSpec.SubStats) ?
              customSpec.SubStats :
              [];
            const parsedSubs = [];
            for (let sIdx = 0; sIdx < rawSubs.length; sIdx++) {
              const s = rawSubs[sIdx];
              if (!s || typeof s !== "object") continue;
              const st = Number(s.StatType) || 0;
              if (!E.STAT_META[st]) continue;
              const sb = E.formatRollValue(st, Number(s.BaseValue) || 0);
              const sv = E.formatRollValue(
                  st,
                  s.Value !== undefined ? Number(s.Value) : sb,
              );
              parsedSubs.push({
                StatType: st,
                BaseValue: sb,
                Value: sv,
                UpgradeCount: Math.max(0, Math.trunc(Number(s.UpgradeCount) || 0)),
              });
            }
            createdEquipments[equipUid] = {
              EquipUid: equipUid,
              TemplateId: itemId,
              Slot: slot,
              Rarity: specRarity,
              EnhanceLevel: specLv,
              EquippedHeroId: "",
              IsLocked: customSpec.IsLocked === true,
              SetId: String(customSpec.SetId || (cfg && cfg.SetId) || ""),
              CreatedAt: Date.now(),
              MainStat: {
                StatType: mainType,
                BaseValue: mainBase,
                Value: mainVal,
                UpgradeCount: 0,
              },
              SubStats: parsedSubs,
            };
          } else {
            createdEquipments[equipUid] = E.rollDynamicEquipment(
                equipUid,
                itemId,
                slot,
                cfg && cfg.SetId,
                rarity,
                rarity,
            );
          }
          currentEquipCount++;
        }
        // Nếu kho trang bị đã chạm trần, phần dư vẫn cộng vào Inventory để không bao giờ mất quà của người chơi
        const leftover = qty - canCreate;
        if (leftover > 0) {
          const nextQty = (Number(newInventory[itemId]) || 0) + leftover;
          newInventory[itemId] = nextQty;
          invPatch[itemId] = nextQty;
        }
      } else {
        const nextQty = (Number(newInventory[itemId]) || 0) + qty;
        newInventory[itemId] = nextQty;
        invPatch[itemId] = nextQty;
      }

      const prev = itemSummaryMap.get(itemId);
      if (prev) {
        prev.Quantity += qty;
      } else {
        itemSummaryMap.set(itemId, {
          ItemId: itemId,
          ItemName: it.ItemName || (cfg && cfg.ItemName) || itemId,
          Quantity: qty,
          Rarity: cfg && cfg.Rarity !== undefined ?
            clampInt(cfg.Rarity, 0, 4, rarity) : rarity,
        });
      }
    }
  }

  const curGold = Number(wallet && wallet.Gold) || 0;
  const curGems = Number(wallet && wallet.Gems) || 0;
  const curEnergy = Number(wallet && wallet.Energy) || 0;
  const maxEnergy = Number(wallet && wallet.MaxEnergy) || 120;

  const walletPatch = {};
  if (addGold > 0) walletPatch.Gold = curGold + addGold;
  if (addGems > 0) walletPatch.Gems = curGems + addGems;
  if (addEnergy > 0) walletPatch.Energy = curEnergy + addEnergy;

  const newWallet = {
    ...(wallet || {}),
    Gold: curGold + addGold,
    Gems: curGems + addGems,
    Energy: curEnergy + addEnergy,
    MaxEnergy: maxEnergy,
  };

  return {
    newWallet,
    walletPatch,
    newInventory,
    invPatch,
    createdEquipments,
    totalRewards: {
      Gold: addGold,
      Gems: addGems,
      Energy: addEnergy,
      Items: Array.from(itemSummaryMap.values()),
    },
  };
}

/**
 * 1. Tải toàn bộ danh sách thư hợp lệ (Global + Personal) của người chơi tại Server Shard.
 * Payload: { serverId: "server-1" }
 */
exports.getPlayerMailbox = onCallSecure("getPlayerMailbox", async (request) => {
  const callerUid = requireUid(request, "tải hòm thư");
  const data = request.data || {};
  const {serverId, shardDb} = await resolveShard(data.serverId);

  try {
    const userRef = shardDb.collection("Users").doc(callerUid);
    const [globalSnap, personalSnap, mailStateSnap] = await Promise.all([
      shardDb.collection("Mailbox").get(),
      userRef.collection("Mailbox").get(),
      userRef.collection("UserData").doc("MailState").get(),
    ]);

    const mailStateMap =
      (mailStateSnap.exists && mailStateSnap.data()) || {};
    const byId = new Map();

    globalSnap.forEach((doc) => {
      const raw = doc.data() || {};
      // Hỗ trợ cả thư global chuẩn và thư legacy nếu có ReceiverId trùng callerUid
      const isGlobal = !raw.Type || raw.Type === "global";
      const isLegacyPersonal =
        raw.Type === "personal" &&
        (raw.ReceiverId === callerUid || raw.UserId === callerUid);
      if (!isGlobal && !isLegacyPersonal) return;

      const parsed = normalizePlayerMail(
          doc.id,
          raw,
          serverId,
          isLegacyPersonal ? "personal" : "global",
          mailStateMap,
      );
      if (parsed) {
        byId.set(parsed.MailId, parsed);
      }
    });

    personalSnap.forEach((doc) => {
      const parsed = normalizePlayerMail(
          doc.id,
          doc.data() || {},
          serverId,
          "personal",
          mailStateMap,
      );
      if (parsed) {
        byId.set(parsed.MailId, parsed);
      }
    });

    const mails = Array.from(byId.values()).sort((a, b) => {
      const tA = Date.parse(a.CreatedAt) || 0;
      const tB = Date.parse(b.CreatedAt) || 0;
      return tB - tA;
    });

    logger.info(
        `[getPlayerMailbox] UID ${callerUid} (${serverId}): ${mails.length} thư`,
    );

    return {
      success: true,
      serverId,
      mails,
      mailState: mailStateMap,
    };
  } catch (err) {
    logger.error(`[getPlayerMailbox] Lỗi: ${err.message}`);
    if (err instanceof HttpsError) throw err;
    throw new HttpsError("internal", err.message || "Lỗi tải hòm thư.");
  }
});

/**
 * 2. Đánh dấu một thư là Đã đọc (IsRead = true).
 * Payload: { serverId: "server-1", mailId: "mail_..." }
 */
exports.markMailRead = onCallSecure("markMailRead", async (request) => {
  const callerUid = requireUid(request, "đọc thư");
  const data = request.data || {};
  const mailId = String(data.mailId || "").trim();
  if (!MAIL_ID_RE.test(mailId)) {
    throw new HttpsError("invalid-argument", "Mã thư (mailId) không hợp lệ.");
  }

  const {serverId, shardDb} = await resolveShard(data.serverId);
  const userRef = shardDb.collection("Users").doc(callerUid);
  const personalRef = userRef.collection("Mailbox").doc(mailId);
  const globalRef = shardDb.collection("Mailbox").doc(mailId);
  const mailStateRef = userRef.collection("UserData").doc("MailState");
  const nowIso = new Date().toISOString();

  try {
    const [personalSnap, globalSnap] = await Promise.all([
      personalRef.get(),
      globalRef.get(),
    ]);

    if (personalSnap.exists) {
      const pData = personalSnap.data() || {};
      if (pData.Status === "REVOKED") {
        throw new HttpsError("not-found", "Thư này đã bị thu hồi.");
      }
      if (pData.IsRead !== true) {
        await personalRef.update({IsRead: true});
      }
    } else if (globalSnap.exists) {
      const gData = globalSnap.data() || {};
      if (gData.Status === "REVOKED") {
        throw new HttpsError("not-found", "Thư này đã bị thu hồi.");
      }
    } else {
      throw new HttpsError("not-found", `Không tìm thấy thư '${mailId}'.`);
    }

    // Luôn đồng bộ vào UserData/MailState để client có thể lắng nghe tập trung
    await mailStateRef.set(
        {
          [mailId]: {
            IsRead: true,
            ReadAt: nowIso,
          },
        },
        {merge: true},
    );

    return {
      success: true,
      serverId,
      mailId,
      isRead: true,
    };
  } catch (err) {
    logger.error(`[markMailRead] Lỗi: ${err.message}`);
    if (err instanceof HttpsError) throw err;
    throw new HttpsError("internal", err.message || "Lỗi đánh dấu đã đọc thư.");
  }
});

/**
 * 3. Nhận quà đính kèm của một bức thư (Atomic Transaction).
 * Payload: { serverId: "server-1", mailId: "mail_..." }
 */
exports.claimMailReward = onCallSecure("claimMailReward", async (request) => {
  const callerUid = requireUid(request, "nhận quà thư");
  const data = request.data || {};
  const mailId = String(data.mailId || "").trim();
  if (!MAIL_ID_RE.test(mailId)) {
    throw new HttpsError("invalid-argument", "Mã thư (mailId) không hợp lệ.");
  }

  const {serverId, shardDb} = await resolveShard(data.serverId);
  const userRef = shardDb.collection("Users").doc(callerUid);
  const personalRef = userRef.collection("Mailbox").doc(mailId);
  const globalRef = shardDb.collection("Mailbox").doc(mailId);
  const userDataCol = userRef.collection("UserData");
  const mailStateRef = userDataCol.doc("MailState");
  const walletRef = userDataCol.doc("Wallet");
  const invRef = userDataCol.doc("Inventory");
  const equipRef = userDataCol.doc("Equipments");

  // Đọc trước thư bên ngoài transaction để tra cứu ItemConfigs trên (default) DB nếu có vật phẩm
  const [prePersonalSnap, preGlobalSnap] = await Promise.all([
    personalRef.get(),
    globalRef.get(),
  ]);
  const preMailData = prePersonalSnap.exists ?
    prePersonalSnap.data() :
    (preGlobalSnap.exists ? preGlobalSnap.data() : null);
  if (!preMailData) {
    throw new HttpsError("not-found", "Không tìm thấy thư để nhận thưởng.");
  }

  const preRewards = normalizeRewards(preMailData.Rewards);
  const itemIds = preRewards.Items.map((it) => it.ItemId);
  const itemConfigsMap = await loadItemConfigsMap(itemIds);

  try {
    const nowIso = new Date().toISOString();
    const nowMs = Date.now();

    const txResult = await shardDb.runTransaction(async (tx) => {
      const [
        pSnap,
        gSnap,
        stateSnap,
        walletSnap,
        invSnap,
        equipSnap,
      ] = await Promise.all([
        tx.get(personalRef),
        tx.get(globalRef),
        tx.get(mailStateRef),
        tx.get(walletRef),
        tx.get(invRef),
        tx.get(equipRef),
      ]);

      const stateMap = (stateSnap.exists && stateSnap.data()) || {};
      let mailRaw = null;
      let isPersonal = false;

      if (pSnap.exists) {
        mailRaw = pSnap.data() || {};
        isPersonal = true;
      } else if (gSnap.exists) {
        mailRaw = gSnap.data() || {};
        isPersonal = false;
      } else {
        throw new HttpsError("not-found", "Thư không tồn tại hoặc đã bị xóa.");
      }

      if (String(mailRaw.Status || "SENT").toUpperCase() !== "SENT") {
        throw new HttpsError("failed-precondition", "Thư này đã bị thu hồi.");
      }
      if (isExpired(mailRaw.ExpiresAt, nowMs)) {
        throw new HttpsError("failed-precondition", "Thư này đã hết hạn.");
      }

      const prevState = stateMap[mailId] || {};
      const alreadyClaimed = isPersonal ?
        (mailRaw.IsClaimed === true || prevState.IsClaimed === true) :
        (prevState.IsClaimed === true);

      if (alreadyClaimed) {
        throw new HttpsError(
            "already-exists",
            "Bạn đã nhận phần thưởng của thư này trước đó.",
        );
      }

      const rewards = normalizeRewards(mailRaw.Rewards);
      const hasRewards = computeHasRewards(rewards);

      const walletData = (walletSnap.exists && walletSnap.data()) || {};
      const invData = (invSnap.exists && invSnap.data()) || {};
      const equipData = (equipSnap.exists && equipSnap.data()) || {};

      const applied = hasRewards ?
        applyMailRewardsToPlayerState(
            [{Rewards: rewards}],
            walletData,
            invData,
            equipData,
            itemConfigsMap,
        ) :
        {
          newWallet: walletData,
          walletPatch: {},
          newInventory: invData,
          invPatch: {},
          createdEquipments: {},
          totalRewards: {Gold: 0, Gems: 0, Energy: 0, Items: []},
        };

      if (Object.keys(applied.walletPatch).length > 0) {
        tx.set(walletRef, applied.walletPatch, {merge: true});
      }
      if (Object.keys(applied.invPatch).length > 0) {
        tx.set(invRef, applied.invPatch, {merge: true});
      }
      if (Object.keys(applied.createdEquipments).length > 0) {
        tx.set(equipRef, applied.createdEquipments, {merge: true});
      }

      if (isPersonal) {
        // Chỉ cập nhật đúng 3 trường trạng thái được phép để giữ nguyên 24 keys của schema
        tx.update(personalRef, {
          IsRead: true,
          IsClaimed: true,
          ClaimedAt: nowIso,
        });
      }

      tx.set(
          mailStateRef,
          {
            [mailId]: {
              IsRead: true,
              ReadAt: prevState.ReadAt || nowIso,
              IsClaimed: true,
              ClaimedAt: nowIso,
            },
          },
          {merge: true},
      );

      recordPlayerActivityInTx(tx, shardDb, callerUid, {
        serverId,
        category: "MAIL",
        action: "CLAIM_MAIL_REWARD",
        summary:
          `Nhận quà thư '${mailRaw.Title || mailId}' (${mailId}) -> ` +
          `+${applied.totalRewards.Gold} Vàng, ` +
          `+${applied.totalRewards.Gems} Ngọc, ` +
          `${applied.totalRewards.Items.length} loại vật phẩm`,
        walletBefore: walletData,
        walletAfter: applied.newWallet,
        itemsDelta: {
          Consumed: [],
          Rewarded: applied.totalRewards.Items,
        },
        metadata: {
          mailId,
          title: mailRaw.Title || mailId,
          mailType: isPersonal ? "personal" : "global",
          category: mailRaw.Category || "NOTICE",
          referenceTicketId: mailRaw.ReferenceTicketId || "",
          createdEquipmentIds: Object.keys(applied.createdEquipments),
        },
        createdAt: nowIso,
      });

      return {
        mailId,
        claimedAt: nowIso,
        rewards: applied.totalRewards,
        wallet: applied.newWallet,
        inventory: applied.newInventory,
        createdEquipments: applied.createdEquipments,
      };
    });

    const mailRewards = txResult.rewards || {};
    await trackGameplayEvent({
      uid: callerUid,
      serverId,
      category: "MAIL",
      action: "CLAIM_MAIL_REWARD",
      walletDelta: {
        GoldBefore: 0,
        GoldAfter: Number(mailRewards.Gold) || 0,
        GemsBefore: 0,
        GemsAfter: Number(mailRewards.Gems) || 0,
        EnergyBefore: 0,
        EnergyAfter: Number(mailRewards.Energy) || 0,
      },
      metadata: {
        mailId,
      },
    });

    logger.info(
        `[claimMailReward] UID ${callerUid} (${serverId}) nhận thư ${mailId}`,
        txResult.rewards,
    );

    return {
      success: true,
      message: "Nhận phần thưởng thư thành công!",
      data: txResult,
    };
  } catch (err) {
    logger.error(`[claimMailReward] Lỗi: ${err.message}`);
    if (err instanceof HttpsError) throw err;
    throw new HttpsError("internal", err.message || "Lỗi nhận thưởng thư.");
  }
});

/**
 * 4. Nhận tất cả phần thưởng từ mọi thư chưa nhận của người chơi (Atomic Transaction).
 * Payload: { serverId: "server-1" }
 */
exports.claimAllMailRewards = onCallSecure("claimAllMailRewards", async (request) => {
  const callerUid = requireUid(request, "nhận tất cả quà thư");
  const data = request.data || {};
  const {serverId, shardDb} = await resolveShard(data.serverId);

  const userRef = shardDb.collection("Users").doc(callerUid);
  const userDataCol = userRef.collection("UserData");
  const mailStateRef = userDataCol.doc("MailState");
  const walletRef = userDataCol.doc("Wallet");
  const invRef = userDataCol.doc("Inventory");
  const equipRef = userDataCol.doc("Equipments");

  try {
    const [globalQuerySnap, personalQuerySnap] = await Promise.all([
      shardDb.collection("Mailbox").get(),
      userRef.collection("Mailbox").get(),
    ]);

    // Tập hợp toàn bộ ItemId có thể xuất hiện để tra ItemConfigs trước khi mở transaction
    const allItemIds = [];
    const collectItems = (snap) => {
      snap.forEach((doc) => {
        const r = normalizeRewards((doc.data() || {}).Rewards);
        for (const it of r.Items) allItemIds.push(it.ItemId);
      });
    };
    collectItems(globalQuerySnap);
    collectItems(personalQuerySnap);
    const itemConfigsMap = await loadItemConfigsMap(allItemIds);

    const globalDocRefs = globalQuerySnap.docs.map((d) => d.ref);
    const personalDocRefs = personalQuerySnap.docs.map((d) => d.ref);
    const nowIso = new Date().toISOString();
    const nowMs = Date.now();

    const txResult = await shardDb.runTransaction(async (tx) => {
      const [
        stateSnap,
        walletSnap,
        invSnap,
        equipSnap,
        globalSnaps,
        personalSnaps,
      ] = await Promise.all([
        tx.get(mailStateRef),
        tx.get(walletRef),
        tx.get(invRef),
        tx.get(equipRef),
        Promise.all(globalDocRefs.map((ref) => tx.get(ref))),
        Promise.all(personalDocRefs.map((ref) => tx.get(ref))),
      ]);

      const stateMap = (stateSnap.exists && stateSnap.data()) || {};
      const walletData = (walletSnap.exists && walletSnap.data()) || {};
      const invData = (invSnap.exists && invSnap.data()) || {};
      const equipData = (equipSnap.exists && equipSnap.data()) || {};

      const mailsToClaim = [];
      const personalRefsToUpdate = [];
      const mailStatePatch = {};

      for (const snap of globalSnaps) {
        if (!snap.exists) continue;
        const raw = snap.data() || {};
        const isGlobal = !raw.Type || raw.Type === "global";
        const isLegacyPersonal =
          raw.Type === "personal" &&
          (raw.ReceiverId === callerUid || raw.UserId === callerUid);
        if (!isGlobal && !isLegacyPersonal) continue;

        const parsed = normalizePlayerMail(
            snap.id,
            raw,
            serverId,
            isLegacyPersonal ? "personal" : "global",
            stateMap,
        );
        if (!parsed || isExpired(parsed.ExpiresAt, nowMs)) continue;
        if (!parsed.HasRewards || parsed.IsClaimed) continue;

        mailsToClaim.push(parsed);
        mailStatePatch[parsed.MailId] = {
          IsRead: true,
          ReadAt: (stateMap[parsed.MailId] && stateMap[parsed.MailId].ReadAt) ||
            nowIso,
          IsClaimed: true,
          ClaimedAt: nowIso,
        };
      }

      for (const snap of personalSnaps) {
        if (!snap.exists) continue;
        const parsed = normalizePlayerMail(
            snap.id,
            snap.data() || {},
            serverId,
            "personal",
            stateMap,
        );
        if (!parsed || isExpired(parsed.ExpiresAt, nowMs)) continue;
        if (!parsed.HasRewards || parsed.IsClaimed) continue;

        mailsToClaim.push(parsed);
        personalRefsToUpdate.push(snap.ref);
        mailStatePatch[parsed.MailId] = {
          IsRead: true,
          ReadAt: (stateMap[parsed.MailId] && stateMap[parsed.MailId].ReadAt) ||
            nowIso,
          IsClaimed: true,
          ClaimedAt: nowIso,
        };
      }

      if (mailsToClaim.length === 0) {
        return {
          claimedCount: 0,
          claimedMailIds: [],
          claimedAt: nowIso,
          rewards: {Gold: 0, Gems: 0, Energy: 0, Items: []},
          wallet: walletData,
          inventory: invData,
          createdEquipments: {},
        };
      }

      const applied = applyMailRewardsToPlayerState(
          mailsToClaim,
          walletData,
          invData,
          equipData,
          itemConfigsMap,
      );

      if (Object.keys(applied.walletPatch).length > 0) {
        tx.set(walletRef, applied.walletPatch, {merge: true});
      }
      if (Object.keys(applied.invPatch).length > 0) {
        tx.set(invRef, applied.invPatch, {merge: true});
      }
      if (Object.keys(applied.createdEquipments).length > 0) {
        tx.set(equipRef, applied.createdEquipments, {merge: true});
      }

      for (const pRef of personalRefsToUpdate) {
        tx.update(pRef, {
          IsRead: true,
          IsClaimed: true,
          ClaimedAt: nowIso,
        });
      }

      tx.set(mailStateRef, mailStatePatch, {merge: true});

      recordPlayerActivityInTx(tx, shardDb, callerUid, {
        serverId,
        category: "MAIL",
        action: "CLAIM_ALL_MAIL_REWARDS",
        summary:
          `Nhận nhanh tất cả quà từ ${mailsToClaim.length} thư -> ` +
          `+${applied.totalRewards.Gold} Vàng, ` +
          `+${applied.totalRewards.Gems} Ngọc, ` +
          `${applied.totalRewards.Items.length} loại vật phẩm`,
        walletBefore: walletData,
        walletAfter: applied.newWallet,
        itemsDelta: {
          Consumed: [],
          Rewarded: applied.totalRewards.Items,
        },
        metadata: {
          claimedCount: mailsToClaim.length,
          claimedMailIds: mailsToClaim.map((m) => m.MailId),
          createdEquipmentIds: Object.keys(applied.createdEquipments),
        },
        createdAt: nowIso,
      });

      return {
        claimedCount: mailsToClaim.length,
        claimedMailIds: mailsToClaim.map((m) => m.MailId),
        claimedAt: nowIso,
        rewards: applied.totalRewards,
        wallet: applied.newWallet,
        inventory: applied.newInventory,
        createdEquipments: applied.createdEquipments,
      };
    });

    if (txResult && txResult.claimedCount > 0) {
      const allRewards = txResult.rewards || {};
      await trackGameplayEvent({
        uid: callerUid,
        serverId,
        category: "MAIL",
        action: "CLAIM_ALL_MAIL_REWARDS",
        walletDelta: {
          GoldBefore: 0,
          GoldAfter: Number(allRewards.Gold) || 0,
          GemsBefore: 0,
          GemsAfter: Number(allRewards.Gems) || 0,
          EnergyBefore: 0,
          EnergyAfter: Number(allRewards.Energy) || 0,
        },
        metadata: {
          claimedCount: txResult.claimedCount,
        },
      });
    }

    logger.info(
        `[claimAllMailRewards] UID ${callerUid} (${serverId}) nhận ` +
        `${txResult.claimedCount} thư`,
    );

    return {
      success: true,
      message: txResult.claimedCount > 0 ?
        `Đã nhận thưởng từ ${txResult.claimedCount} thư!` :
        "Không có thư nào còn phần thưởng chưa nhận.",
      data: txResult,
    };
  } catch (err) {
    logger.error(`[claimAllMailRewards] Lỗi: ${err.message}`);
    if (err instanceof HttpsError) throw err;
    throw new HttpsError(
        "internal",
        err.message || "Lỗi nhận tất cả phần thưởng thư.",
    );
  }
});

exports._test = {
  clampInt,
  isExpired,
  normalizeRewards,
  computeHasRewards,
  normalizePlayerMail,
  applyMailRewardsToPlayerState,
};
