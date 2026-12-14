const {HttpsError} = require("firebase-functions/v2/https");
const {onCallSecure} = require("../shared/secureCall");
const logger = require("firebase-functions/logger");
const {resolveShard} = require("../shared/serverGuard");
const {recordPlayerActivityInTx} = require("../shared/playerLogger");
const {trackGameplayEvent} = require("../analytics/analyticsTracker");
const {
  syncPlayerLeaderboardSummary,
} = require("../leaderboard/leaderboardSync");

const STAGE_ID_RE = /^[A-Za-z0-9_-]{1,32}$/;
const CHEST_ID_RE = /^[A-Za-z0-9_-]{1,64}$/;
const ITEM_ID_RE = /^[A-Za-z0-9_-]{1,80}$/;
const DEFAULT_ENERGY_COST = 5;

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
 * Chuẩn hóa mã ải về dạng "1-1", "1-2"...
 * @param {*} raw Mã ải thô
 * @return {string} Mã ải đã chuẩn hóa
 */
function normalizeStageId(raw) {
  if (typeof raw !== "string") return "";
  let s = raw.trim().toLowerCase();
  if (s.startsWith("stage_")) {
    s = s.slice(6);
  }
  s = s.replace(/_/g, "-");
  return STAGE_ID_RE.test(s) ? s : "";
}

/**
 * So sánh thứ tự 2 mã ải dạng "chapter-stage" (VD: "1-2" vs "1-1").
 * @param {string} stageA Mã ải A
 * @param {string} stageB Mã ải B
 * @return {number} >0 nếu A > B, <0 nếu A < B, 0 nếu bằng nhau
 */
function compareStageOrder(stageA, stageB) {
  const parse = (s) => {
    const parts = String(s || "").split("-");
    const ch = parseInt(parts[0], 10) || 1;
    const st = parseInt(parts[1], 10) || 1;
    return ch * 1000 + st;
  };
  return parse(stageA) - parse(stageB);
}

/**
 * Tính mã ải kế tiếp mặc định (5 ải mỗi chương).
 * @param {string} stageId Mã ải hiện tại
 * @param {string} customNextStageId Mã ải tiếp theo truyền từ SO (nếu có)
 * @return {string} Mã ải kế tiếp
 */
function resolveNextStageId(stageId, customNextStageId) {
  const custom = normalizeStageId(customNextStageId);
  if (custom) return custom;

  const parts = String(stageId || "1-1").split("-");
  const ch = parseInt(parts[0], 10) || 1;
  const st = parseInt(parts[1], 10) || 1;
  if (st < 5) {
    return `${ch}-${st + 1}`;
  }
  return `${ch + 1}-1`;
}

/**
 * Chuẩn hóa danh sách phần thưởng truyền từ ScriptableObject hoặc cấu hình mặc định.
 * @param {Array} rawRewards Danh sách phần thưởng thô
 * @param {boolean} isFirstClear Có phải lần đầu vượt ải hay không
 * @param {number} fallbackGold Vàng mặc định nếu danh sách rỗng
 * @return {{Gold: number, Gems: number, Energy: number, Items: Array}}
 */
function normalizeRewardEntries(rawRewards, isFirstClear, fallbackGold) {
  let addGold = 0;
  let addGems = 0;
  let addEnergy = 0;
  const itemMap = new Map();

  if (Array.isArray(rawRewards) && rawRewards.length > 0) {
    for (let i = 0; i < rawRewards.length; i++) {
      const entry = rawRewards[i];
      if (!entry || typeof entry !== "object") continue;

      const firstClearOnly = entry.firstClearOnly === true || entry.FirstClearOnly === true;
      if (firstClearOnly && !isFirstClear) {
        continue;
      }

      const kindRaw = String(entry.rewardKind !== undefined ? entry.rewardKind : (entry.kind || "Gold"))
          .trim()
          .toUpperCase();
      const qty = clampInt(entry.quantity !== undefined ? entry.quantity : entry.Quantity, 1, 10000000, 1);

      if (kindRaw === "0" || kindRaw === "GOLD") {
        addGold += clampInt(qty, 1, 10000000, 100);
      } else if (kindRaw === "1" || kindRaw === "GEMS") {
        addGems += clampInt(qty, 1, 100000, 10);
      } else if (kindRaw === "2" || kindRaw === "ENERGY") {
        addEnergy += clampInt(qty, 1, 1000, 5);
      } else if (kindRaw === "3" || kindRaw === "ITEM") {
        const itemId = String(entry.itemId || entry.ItemId || "").trim();
        if (!itemId || !ITEM_ID_RE.test(itemId)) continue;
        const itemName = String(entry.itemName || entry.ItemName || itemId).trim();
        const prev = itemMap.get(itemId);
        if (prev) {
          prev.Quantity += qty;
        } else {
          itemMap.set(itemId, {
            ItemId: itemId,
            ItemName: itemName,
            Quantity: qty,
            Rarity: clampInt(entry.rarity || entry.Rarity, 0, 4, 0),
          });
        }
      }
    }
  } else if (fallbackGold > 0) {
    addGold = fallbackGold;
  }

  return {
    Gold: addGold,
    Gems: addGems,
    Energy: addEnergy,
    Items: Array.from(itemMap.values()),
  };
}

/**
 * 1. Bắt đầu vào ải Chiến dịch: Kiểm tra điều kiện mở khóa ải và trừ 5 Năng lượng (hoặc theo cấu hình SO).
 * Payload: { serverId: "server-1", stageId: "1-1", energyCost: 5 }
 */
exports.startCampaignStage = onCallSecure("startCampaignStage", async (request) => {
  const callerUid = requireUid(request, "vào ải Chiến dịch");
  const data = request.data || {};
  const stageId = normalizeStageId(data.stageId || "1-1");
  if (!stageId) {
    throw new HttpsError("invalid-argument", "Mã ải Chiến dịch không hợp lệ.");
  }

  const energyCost = clampInt(data.energyCost, 0, 100, DEFAULT_ENERGY_COST);
  const {serverId, shardDb} = await resolveShard(data.serverId);

  const userDataCol = shardDb.collection("Users").doc(callerUid).collection("UserData");
  const walletRef = userDataCol.doc("Wallet");
  const progressRef = userDataCol.doc("Progress");
  const nowIso = new Date().toISOString();

  try {
    const txResult = await shardDb.runTransaction(async (tx) => {
      const [walletSnap, progressSnap] = await Promise.all([
        tx.get(walletRef),
        tx.get(progressRef),
      ]);

      const walletData = (walletSnap.exists && walletSnap.data()) || {};
      const progressData = (progressSnap.exists && progressSnap.data()) || {};

      const maxStage = normalizeStageId(progressData.MaxStage || "1-1") || "1-1";
      const starsWonMap = (progressData.StarsWon && typeof progressData.StarsWon === "object") ?
        {...progressData.StarsWon} : {};

      const isUnlocked =
        stageId === "1-1" ||
        Number(starsWonMap[stageId] || 0) > 0 ||
        compareStageOrder(stageId, maxStage) <= 0;

      if (!isUnlocked) {
        throw new HttpsError(
            "failed-precondition",
            `Ải ${stageId} chưa được mở khóa. Hãy vượt ải trước đó trước.`,
        );
      }

      const curEnergy = clampInt(walletData.Energy, 0, 999999, 120);
      const maxEnergy = clampInt(walletData.MaxEnergy, 1, 999999, 120);

      if (curEnergy < energyCost) {
        throw new HttpsError(
            "failed-precondition",
            `Không đủ Năng lượng để vào ải (Hiện có: ${curEnergy}, cần: ${energyCost}).`,
        );
      }

      const nextEnergy = curEnergy - energyCost;
      const newWallet = {
        ...walletData,
        Gold: Number(walletData.Gold) || 0,
        Gems: Number(walletData.Gems) || 0,
        Energy: nextEnergy,
        MaxEnergy: maxEnergy,
      };

      if (energyCost > 0) {
        tx.set(walletRef, {Energy: nextEnergy}, {merge: true});
      }

      tx.set(
          progressRef,
          {
            MaxStage: maxStage,
            LastActiveStage: {
              StageId: stageId,
              EnergyPaid: energyCost,
              StartedAt: nowIso,
            },
          },
          {merge: true},
      );

      recordPlayerActivityInTx(tx, shardDb, callerUid, {
        serverId,
        category: "BATTLE",
        action: "START_STAGE",
        summary:
          `Bắt đầu ải Chiến dịch ${stageId} ` +
          `(Tiêu hao: ${energyCost} Năng lượng)`,
        walletBefore: {
          Gold: newWallet.Gold,
          Gems: newWallet.Gems,
          Energy: curEnergy,
        },
        walletAfter: newWallet,
        metadata: {
          stageId,
          energyCost,
          maxStage,
        },
        createdAt: nowIso,
      });

      return {
        stageId,
        serverId,
        energyDeducted: energyCost,
        wallet: newWallet,
      };
    });

    await trackGameplayEvent({
      uid: callerUid,
      serverId,
      category: "BATTLE",
      action: "START_STAGE",
      metadata: {
        stageId,
        energyDeducted: energyCost,
      },
    });

    logger.info(
        `[startCampaignStage] UID ${callerUid} (${serverId}) vào ải ${stageId} (-${energyCost} Energy)`,
    );

    return {
      success: true,
      message: `Đã vào ải ${stageId} (Tiêu hao ${energyCost} Năng lượng).`,
      data: txResult,
    };
  } catch (err) {
    logger.error(`[startCampaignStage] Lỗi (${stageId}): ${err.message}`);
    if (err instanceof HttpsError) throw err;
    throw new HttpsError("internal", err.message || "Không thể bắt đầu ải Chiến dịch.");
  }
});

/**
 * 2. Hoàn thành ải Chiến dịch và nhận thưởng + lưu số Sao đạt được (1..3 Sao) + mở khóa ải kế tiếp.
 * Payload: {
 *   serverId: "server-1",
 *   stageId: "1-1",
 *   starsWon: 3,
 *   nextStageId: "1-2",
 *   energyCost: 5,
 *   energyAlreadyDeducted: true,
 *   rewards: [...]
 * }
 */
exports.claimBattleReward = onCallSecure("claimBattleReward", async (request) => {
  const callerUid = requireUid(request, "lưu kết quả trận đấu");
  const data = request.data || {};
  const stageId = normalizeStageId(data.stageId || "1-1");
  const starsWon = clampInt(data.starsWon === undefined ? 3 : data.starsWon, 1, 3, 1);
  const energyCost = clampInt(data.energyCost, 0, 100, DEFAULT_ENERGY_COST);
  const clientPaidFlag = data.energyAlreadyDeducted === true;

  if (!stageId) {
    throw new HttpsError("invalid-argument", "Mã ải không hợp lệ.");
  }

  const {serverId, shardDb} = await resolveShard(data.serverId);
  const userDataCol = shardDb.collection("Users").doc(callerUid).collection("UserData");
  const walletRef = userDataCol.doc("Wallet");
  const invRef = userDataCol.doc("Inventory");
  const progressRef = userDataCol.doc("Progress");
  const nowIso = new Date().toISOString();

  try {
    const txResult = await shardDb.runTransaction(async (tx) => {
      const [walletSnap, invSnap, progressSnap] = await Promise.all([
        tx.get(walletRef),
        tx.get(invRef),
        tx.get(progressRef),
      ]);

      const walletData = (walletSnap.exists && walletSnap.data()) || {};
      const invData = (invSnap.exists && invSnap.data()) || {};
      const progressData = (progressSnap.exists && progressSnap.data()) || {};

      const starsWonMap = (progressData.StarsWon && typeof progressData.StarsWon === "object") ?
        {...progressData.StarsWon} : {};
      const claimedChests = Array.isArray(progressData.ClaimedChests) ?
        [...progressData.ClaimedChests] : [];

      const prevStars = clampInt(starsWonMap[stageId], 0, 3, 0);
      const isFirstClear = prevStars <= 0;
      const updatedStars = Math.max(prevStars, starsWon);
      starsWonMap[stageId] = updatedStars;

      const curMaxStage = normalizeStageId(progressData.MaxStage || "1-1") || "1-1";
      const candidateNextStage = resolveNextStageId(stageId, data.nextStageId);
      const newMaxStage = compareStageOrder(candidateNextStage, curMaxStage) > 0 ?
        candidateNextStage : curMaxStage;

      // Kiểm tra xem đã trừ 5 Năng lượng lúc bấm VÀO ẢI chưa
      const lastActive = progressData.LastActiveStage || {};
      const alreadyPaidOnServer =
        normalizeStageId(lastActive.StageId) === stageId &&
        Number(lastActive.EnergyPaid) > 0;

      let energyDeductedNow = 0;
      const energyBefore = clampInt(walletData.Energy, 0, 999999, 120);
      let curEnergy = energyBefore;
      if (!alreadyPaidOnServer && !clientPaidFlag && energyCost > 0) {
        curEnergy = Math.max(0, curEnergy - energyCost);
        energyDeductedNow = energyCost;
      }

      const normalizedRewards = normalizeRewardEntries(
          data.rewards,
          isFirstClear,
          starsWon * 200,
      );

      const curGold = Number(walletData.Gold) || 0;
      const curGems = Number(walletData.Gems) || 0;
      const maxEnergy = clampInt(walletData.MaxEnergy, 1, 999999, 120);

      const newWallet = {
        ...walletData,
        Gold: curGold + normalizedRewards.Gold,
        Gems: curGems + normalizedRewards.Gems,
        Energy: curEnergy + normalizedRewards.Energy,
        MaxEnergy: maxEnergy,
      };

      const newInventory = {...invData};
      const invPatch = {};
      for (let i = 0; i < normalizedRewards.Items.length; i++) {
        const it = normalizedRewards.Items[i];
        const nextQty = (Number(newInventory[it.ItemId]) || 0) + it.Quantity;
        newInventory[it.ItemId] = nextQty;
        invPatch[it.ItemId] = nextQty;
      }

      tx.set(
          walletRef,
          {
            Gold: newWallet.Gold,
            Gems: newWallet.Gems,
            Energy: newWallet.Energy,
          },
          {merge: true},
      );

      if (Object.keys(invPatch).length > 0) {
        tx.set(invRef, invPatch, {merge: true});
      }

      const newProgress = {
        MaxStage: newMaxStage,
        StarsWon: starsWonMap,
        ClaimedChests: claimedChests,
        LastClearedStage: stageId,
        UpdatedAt: nowIso,
      };

      tx.set(
          progressRef,
          {
            ...newProgress,
            LastActiveStage: null,
          },
          {merge: true},
      );

      recordPlayerActivityInTx(tx, shardDb, callerUid, {
        serverId,
        category: "BATTLE",
        action: "CLAIM_STAGE_REWARD",
        summary:
          `Vượt ải ${stageId} đạt ${starsWon} Sao ` +
          `(${isFirstClear ? "Lần đầu" : "Cày lại"}) -> ` +
          `+${normalizedRewards.Gold} Vàng, +${normalizedRewards.Gems} Ngọc`,
        walletBefore: {
          Gold: curGold,
          Gems: curGems,
          Energy: energyBefore,
        },
        walletAfter: newWallet,
        itemsDelta: {
          Consumed: [],
          Rewarded: normalizedRewards.Items,
        },
        metadata: {
          stageId,
          starsWon,
          bestStars: updatedStars,
          isFirstClear,
          nextStageId: newMaxStage,
          energyDeducted: energyDeductedNow,
        },
        createdAt: nowIso,
      });

      return {
        stageId,
        serverId,
        starsWon,
        bestStars: updatedStars,
        isFirstClear,
        nextStageId: newMaxStage,
        energyDeducted: energyDeductedNow,
        rewards: normalizedRewards,
        wallet: newWallet,
        inventory: newInventory,
        progress: newProgress,
      };
    });

    await syncPlayerLeaderboardSummary(
        shardDb,
        callerUid,
        {progress: txResult.progress},
        {force: Boolean(txResult.isFirstClear), serverId},
    );

    const stageRewards = txResult.rewards || {};
    await trackGameplayEvent({
      uid: callerUid,
      serverId,
      category: "BATTLE",
      action: "CLAIM_STAGE_REWARD",
      walletDelta: {
        GoldBefore: 0,
        GoldAfter: Number(stageRewards.Gold) || 0,
        GemsBefore: 0,
        GemsAfter: Number(stageRewards.Gems) || 0,
        EnergyBefore: txResult.energyDeducted || 0,
        EnergyAfter: 0,
      },
      metadata: {
        stageId,
        starsWon,
        isFirstClear: Boolean(txResult.isFirstClear),
      },
    });

    logger.info(
        `[claimBattleReward] UID ${callerUid} (${serverId}) vượt ải ${stageId} (${starsWon} sao, firstClear=${txResult.isFirstClear})`,
    );

    return {
      success: true,
      persisted: true,
      message: `Vượt ải ${stageId} thành công (${starsWon} Sao)!`,
      stageId,
      data: txResult,
    };
  } catch (err) {
    logger.error(`[claimBattleReward] Lỗi (${stageId}): ${err.message}`);
    if (err instanceof HttpsError) throw err;
    throw new HttpsError("internal", err.message || "Lỗi lưu kết quả vượt ải Chiến dịch.");
  }
});

/**
 * 3. Nhận thưởng Rương Mốc Sao Chương (RewardChest trên thanh Slider).
 * Hỗ trợ mốc sao tự do cấu hình từ ScriptableObject CampaignChapterSO.
 * Payload: {
 *   serverId: "server-1",
 *   chapterNumber: 1,
 *   chestId: "ch1_chest_1_3s",
 *   requiredStars: 3,
 *   chapterStageIds: ["1-1", "1-2", "1-3", "1-4", "1-5"],
 *   rewards: [...]
 * }
 */
exports.claimCampaignChest = onCallSecure("claimCampaignChest", async (request) => {
  const callerUid = requireUid(request, "nhận rương mốc sao Chiến dịch");
  const data = request.data || {};
  const rawChestId = typeof data.chestId === "string" ? data.chestId.trim() : "";
  if (!rawChestId || !CHEST_ID_RE.test(rawChestId)) {
    throw new HttpsError("invalid-argument", "Mã rương mốc sao không hợp lệ.");
  }

  const chapterNumber = clampInt(data.chapterNumber, 1, 99, 1);
  const requiredStars = clampInt(data.requiredStars, 1, 300, 3);
  const rawStageIds = Array.isArray(data.chapterStageIds) ? data.chapterStageIds : [];
  const stageIds = [];
  for (let i = 0; i < rawStageIds.length; i++) {
    const sid = normalizeStageId(rawStageIds[i]);
    if (sid) stageIds.push(sid);
  }
  if (stageIds.length === 0) {
    for (let s = 1; s <= 5; s++) {
      stageIds.push(`${chapterNumber}-${s}`);
    }
  }

  const {serverId, shardDb} = await resolveShard(data.serverId);
  const userDataCol = shardDb.collection("Users").doc(callerUid).collection("UserData");
  const walletRef = userDataCol.doc("Wallet");
  const invRef = userDataCol.doc("Inventory");
  const progressRef = userDataCol.doc("Progress");
  const nowIso = new Date().toISOString();

  try {
    const txResult = await shardDb.runTransaction(async (tx) => {
      const [walletSnap, invSnap, progressSnap] = await Promise.all([
        tx.get(walletRef),
        tx.get(invRef),
        tx.get(progressRef),
      ]);

      const walletData = (walletSnap.exists && walletSnap.data()) || {};
      const invData = (invSnap.exists && invSnap.data()) || {};
      const progressData = (progressSnap.exists && progressSnap.data()) || {};

      const starsWonMap = (progressData.StarsWon && typeof progressData.StarsWon === "object") ?
        {...progressData.StarsWon} : {};
      const claimedList = Array.isArray(progressData.ClaimedChests) ?
        [...progressData.ClaimedChests] : [];

      if (claimedList.includes(rawChestId)) {
        throw new HttpsError(
            "already-exists",
            "Bạn đã nhận phần thưởng rương mốc sao này rồi.",
        );
      }

      let chapterStars = 0;
      for (let i = 0; i < stageIds.length; i++) {
        chapterStars += clampInt(starsWonMap[stageIds[i]], 0, 3, 0);
      }

      if (chapterStars < requiredStars) {
        throw new HttpsError(
            "failed-precondition",
            `Chưa đủ số sao yêu cầu để mở rương (Hiện có: ${chapterStars}/${requiredStars} Sao).`,
        );
      }

      const normalizedRewards = normalizeRewardEntries(
          data.rewards,
          true,
          requiredStars * 300,
      );

      const curGold = Number(walletData.Gold) || 0;
      const curGems = Number(walletData.Gems) || 0;
      const curEnergy = clampInt(walletData.Energy, 0, 999999, 120);
      const maxEnergy = clampInt(walletData.MaxEnergy, 1, 999999, 120);

      const newWallet = {
        ...walletData,
        Gold: curGold + normalizedRewards.Gold,
        Gems: curGems + normalizedRewards.Gems,
        Energy: curEnergy + normalizedRewards.Energy,
        MaxEnergy: maxEnergy,
      };

      const newInventory = {...invData};
      const invPatch = {};
      for (let i = 0; i < normalizedRewards.Items.length; i++) {
        const it = normalizedRewards.Items[i];
        const nextQty = (Number(newInventory[it.ItemId]) || 0) + it.Quantity;
        newInventory[it.ItemId] = nextQty;
        invPatch[it.ItemId] = nextQty;
      }

      claimedList.push(rawChestId);

      tx.set(
          walletRef,
          {
            Gold: newWallet.Gold,
            Gems: newWallet.Gems,
            Energy: newWallet.Energy,
          },
          {merge: true},
      );

      if (Object.keys(invPatch).length > 0) {
        tx.set(invRef, invPatch, {merge: true});
      }

      const newProgress = {
        MaxStage: normalizeStageId(progressData.MaxStage || "1-1") || "1-1",
        StarsWon: starsWonMap,
        ClaimedChests: claimedList,
        UpdatedAt: nowIso,
      };

      tx.set(progressRef, newProgress, {merge: true});

      recordPlayerActivityInTx(tx, shardDb, callerUid, {
        serverId,
        category: "BATTLE",
        action: "CLAIM_CHAPTER_CHEST",
        summary:
          `Mở rương mốc ${requiredStars} Sao Chương ${chapterNumber} ` +
          `(${rawChestId}) -> +${normalizedRewards.Gold} Vàng, ` +
          `+${normalizedRewards.Gems} Ngọc`,
        walletBefore: {
          Gold: curGold,
          Gems: curGems,
          Energy: curEnergy,
        },
        walletAfter: newWallet,
        itemsDelta: {
          Consumed: [],
          Rewarded: normalizedRewards.Items,
        },
        metadata: {
          chestId: rawChestId,
          chapterNumber,
          requiredStars,
          chapterStars,
        },
        createdAt: nowIso,
      });

      return {
        chestId: rawChestId,
        chapterNumber,
        requiredStars,
        chapterStars,
        serverId,
        rewards: normalizedRewards,
        wallet: newWallet,
        inventory: newInventory,
        progress: newProgress,
      };
    });

    const chestRewards = txResult.rewards || {};
    await trackGameplayEvent({
      uid: callerUid,
      serverId,
      category: "BATTLE",
      action: "CLAIM_CHAPTER_CHEST",
      walletDelta: {
        GoldBefore: 0,
        GoldAfter: Number(chestRewards.Gold) || 0,
        GemsBefore: 0,
        GemsAfter: Number(chestRewards.Gems) || 0,
        EnergyBefore: 0,
        EnergyAfter: Number(chestRewards.Energy) || 0,
      },
      metadata: {
        chestId: rawChestId,
        chapterNumber,
        requiredStars,
      },
    });

    logger.info(
        `[claimCampaignChest] UID ${callerUid} (${serverId}) mở rương '${rawChestId}' (${requiredStars} sao)`,
    );

    return {
      success: true,
      message: `Nhận thưởng rương mốc ${requiredStars} Sao thành công!`,
      data: txResult,
    };
  } catch (err) {
    logger.error(`[claimCampaignChest] Lỗi (${rawChestId}): ${err.message}`);
    if (err instanceof HttpsError) throw err;
    throw new HttpsError("internal", err.message || "Lỗi nhận thưởng rương mốc sao.");
  }
});

exports._test = {
  DEFAULT_ENERGY_COST,
  clampInt,
  normalizeStageId,
  compareStageOrder,
  resolveNextStageId,
};
