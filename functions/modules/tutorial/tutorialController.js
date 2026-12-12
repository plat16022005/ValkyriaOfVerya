const {HttpsError} = require("firebase-functions/v2/https");
const {onCallSecure} = require("../shared/secureCall");
const logger = require("firebase-functions/logger");
const admin = require("firebase-admin");
const {FieldValue} = require("firebase-admin/firestore");
const {resolveShard} = require("../shared/serverGuard");
const {computeTeamCombatPower} = require("../shared/combatPower");
const {recordPlayerActivityInBatch, recordPlayerActivityInTx} = require("../shared/playerLogger");
const E = require("../shared/equipmentConfig");
const {
  syncPlayerLeaderboardSummary,
} = require("../leaderboard/leaderboardSync");

const TUTORIAL_ID_RE = /^[A-Za-z0-9_-]{1,64}$/;
const MAX_TUTORIAL_BATCH = 20;
const MAX_TEAM_SIZE = 5;
const AUTO_DEPLOY_PRIORITY = [1, 0, 2, 3, 5, 4, 6, 7, 8];
const TUTORIAL_HERO_REWARDS = {
  hero_mika: {defaultSlotIndex: 1},
};
const TUTORIAL_ITEM_REWARDS = {
  tut_irina_shards: {
    grantItems: [{itemId: "shard_hero_irina", quantity: 30}],
    skipShardIfHeroOwned: "hero_irina",
    ensureMinItems: [{itemId: "item_02", minQuantity: 1}],
  },
  tut_gacha_ayu_ticket: {
    grantItems: [{itemId: "item_04", quantity: 1}],
    skipShardIfHeroOwned: "hero_ayu",
  },
  tut_ayu_common_equip: {
    grantEquipment: {slot: 1, minRarity: 0, maxRarity: 0},
    ensureMinItems: [{itemId: "item_07", minQuantity: 3}],
    ensureMinGold: 1000,
  },
};

/**
 * Chuẩn hóa danh sách mã Tutorial từ payload (tutorialId hoặc tutorialIds).
 * @param {object} data Payload request.data
 * @return {string[]} Danh sách mã tutorial hợp lệ (duy nhất)
 */
function parseTutorialIds(data) {
  const src = data || {};
  const collected = new Set();

  if (typeof src.tutorialId === "string" && src.tutorialId.trim()) {
    const id = src.tutorialId.trim();
    if (!TUTORIAL_ID_RE.test(id)) {
      throw new HttpsError("invalid-argument", "Mã tutorialId không hợp lệ.");
    }
    collected.add(id);
  }

  if (Array.isArray(src.tutorialIds)) {
    for (let i = 0; i < src.tutorialIds.length; i++) {
      if (collected.size >= MAX_TUTORIAL_BATCH) break;
      const raw = src.tutorialIds[i];
      if (typeof raw !== "string") continue;
      const id = raw.trim();
      if (!id) continue;
      if (!TUTORIAL_ID_RE.test(id)) {
        throw new HttpsError(
            "invalid-argument",
            `Mã tutorial '${id}' không hợp lệ.`,
        );
      }
      collected.add(id);
    }
  }

  if (collected.size === 0) {
    throw new HttpsError(
        "invalid-argument",
        "Thiếu mã tutorialId hoặc tutorialIds hợp lệ.",
    );
  }

  return Array.from(collected);
}

/**
 * Ghi nhận hoàn thành (hoặc bỏ qua) 1 hoặc nhiều chuỗi Tutorial vào UserData/Progress.
 * Chi phí: 0 read, 1 write (dùng FieldValue.arrayUnion).
 */
exports.completeTutorial = onCallSecure("completeTutorial", async (request) => {
  if (!request.auth || !request.auth.uid) {
    throw new HttpsError(
        "unauthenticated",
        "Yêu cầu đăng nhập trước khi lưu tiến độ hướng dẫn.",
    );
  }

  const callerUid = request.auth.uid;
  const data = request.data || {};
  const ids = parseTutorialIds(data);
  const {serverId, shardDb} = await resolveShard(data.serverId);

  const progressRef = shardDb
      .collection("Users")
      .doc(callerUid)
      .collection("UserData")
      .doc("Progress");
  const nowIso = new Date().toISOString();

  try {
    await progressRef.set(
        {
          CompletedTutorials: FieldValue.arrayUnion(...ids),
          TutorialUpdatedAt: nowIso,
        },
        {merge: true},
    );

    logger.info(
        `[completeTutorial] UID ${callerUid} (${serverId}) hoàn tất: ${ids.join(", ")}`,
    );

    return {
      success: true,
      serverId,
      completedIds: ids,
    };
  } catch (err) {
    logger.error(`[completeTutorial] Lỗi: ${err.message}`);
    if (err instanceof HttpsError) throw err;
    throw new HttpsError(
        "internal",
        err.message || "Không thể lưu tiến độ hướng dẫn.",
    );
  }
});

/**
 * Chuẩn hóa danh sách slot của một đội hình từ Firestore.
 * @param {unknown} rawList Danh sách slot thô
 * @return {Array<{HeroId: string, SlotIndex: number}>} Danh sách slot hợp lệ
 */
function normalizeTeamSlots(rawList) {
  if (!Array.isArray(rawList)) return [];
  const slots = [];
  const usedHeroes = new Set();
  const usedSlots = new Set();

  for (const entry of rawList) {
    if (!entry || typeof entry !== "object") continue;
    const heroId = typeof entry.HeroId === "string" ?
      entry.HeroId.trim() : "";
    const slotIndex = Number(entry.SlotIndex);
    if (!heroId || Number.isNaN(slotIndex) || slotIndex < 0 || slotIndex > 8) {
      continue;
    }
    const cleanSlot = Math.floor(slotIndex);
    const heroKey = heroId.toLowerCase();
    if (usedHeroes.has(heroKey) || usedSlots.has(cleanSlot)) continue;
    usedHeroes.add(heroKey);
    usedSlots.add(cleanSlot);
    slots.push({HeroId: heroId, SlotIndex: cleanSlot});
  }

  return slots.slice(0, MAX_TEAM_SIZE);
}

/**
 * Cấp tướng phần thưởng Tutorial theo whitelist (vd: hero_mika)
 * và tự động xếp vào đội hình đang kích hoạt nếu còn chỗ trống.
 */
exports.claimTutorialHeroReward = onCallSecure("claimTutorialHeroReward", async (request) => {
  if (!request.auth || !request.auth.uid) {
    throw new HttpsError(
        "unauthenticated",
        "Yêu cầu đăng nhập trước khi nhận tướng hướng dẫn.",
    );
  }

  const callerUid = request.auth.uid;
  const data = request.data || {};
  const heroId = typeof data.heroId === "string" ? data.heroId.trim() : "";
  const rewardRule = TUTORIAL_HERO_REWARDS[heroId];
  if (!rewardRule) {
    throw new HttpsError(
        "invalid-argument",
        `Tướng '${heroId}' không nằm trong danh sách thưởng Tutorial.`,
    );
  }

  const autoDeploy = data.autoDeploy !== false;
  const requestedSlot = Number(data.preferredSlotIndex);
  const isValidSlot = !Number.isNaN(requestedSlot) &&
    requestedSlot >= 0 && requestedSlot <= 8;
  const preferredSlotIndex = isValidSlot ?
    Math.floor(requestedSlot) : rewardRule.defaultSlotIndex;

  const {serverId, shardDb} = await resolveShard(data.serverId);
  const userDataCol = shardDb
      .collection("Users")
      .doc(callerUid)
      .collection("UserData");

  const [heroesSnap, formationSnap, equipSnap] = await Promise.all([
    userDataCol.doc("Heroes").get(),
    userDataCol.doc("Formation").get(),
    userDataCol.doc("Equipments").get(),
  ]);

  const heroesData = Object.assign(
      {},
      (heroesSnap.exists && heroesSnap.data()) || {},
  );
  const equipmentsData = (equipSnap.exists && equipSnap.data()) || {};
  const rawFormation = (formationSnap.exists && formationSnap.data()) || {};

  const rawActiveIdx = Number(rawFormation.ActiveTeamIndex);
  const isValidTeamIdx = !Number.isNaN(rawActiveIdx) &&
    rawActiveIdx >= 1 && rawActiveIdx <= 3;
  const activeTeamIndex = isValidTeamIdx ? Math.floor(rawActiveIdx) : 1;

  const formationDoc = {
    ActiveTeamIndex: activeTeamIndex,
    Team1: normalizeTeamSlots(rawFormation.Team1),
    Team2: normalizeTeamSlots(rawFormation.Team2),
    Team3: normalizeTeamSlots(rawFormation.Team3),
  };

  let newlyGranted = false;
  if (!heroesData[heroId]) {
    newlyGranted = true;
    heroesData[heroId] = {
      HeroId: heroId,
      Level: 1,
      Star: 1,
      Quality: 0,
      Exp: 0,
      SkillLvs: [1, 1, 1],
      EquippedItemIds: [],
    };
  }

  const activeTeamKey = `Team${activeTeamIndex}`;
  const activeTeam = formationDoc[activeTeamKey];
  let deployedSlotIndex = -1;

  const existingSlot = activeTeam.find(
      (s) => s.HeroId.toLowerCase() === heroId.toLowerCase(),
  );
  if (existingSlot) {
    deployedSlotIndex = existingSlot.SlotIndex;
  } else if (autoDeploy && activeTeam.length < MAX_TEAM_SIZE) {
    const occupied = new Set(activeTeam.map((s) => s.SlotIndex));
    const candidateOrder = [preferredSlotIndex, ...AUTO_DEPLOY_PRIORITY];
    const chosenSlot = candidateOrder.find((idx) => !occupied.has(idx));
    if (typeof chosenSlot === "number") {
      activeTeam.push({HeroId: heroId, SlotIndex: chosenSlot});
      deployedSlotIndex = chosenSlot;
    }
  }

  const activeHeroIds = activeTeam.map((s) => s.HeroId);
  const totalCombatPower = await computeTeamCombatPower(
      activeHeroIds,
      heroesData,
      equipmentsData,
  );

  const batch = shardDb.batch();
  batch.set(userDataCol.doc("Heroes"), heroesData);
  batch.set(userDataCol.doc("Formation"), formationDoc);
  batch.set(
      userDataCol.doc("Profile"),
      {TotalCombatPower: totalCombatPower},
      {merge: true},
  );

  if (newlyGranted || deployedSlotIndex >= 0) {
    recordPlayerActivityInBatch(batch, shardDb, callerUid, {
      serverId,
      category: "HERO",
      action: "TUTORIAL_HERO_REWARD",
      summary:
        `Nhận tướng hướng dẫn ${heroId} (mới=${newlyGranted}, ` +
        `slot=${deployedSlotIndex}, CP=${totalCombatPower})`,
      metadata: {
        heroId,
        newlyGranted,
        deployedSlotIndex,
        activeTeamIndex,
        totalCombatPower,
      },
    });
  }

  await batch.commit();
  await syncPlayerLeaderboardSummary(
      shardDb,
      callerUid,
      {
        heroes: heroesData,
        equipments: equipmentsData,
        formation: formationDoc,
      },
      {force: true, serverId},
  );

  logger.info(
      `[claimTutorialHeroReward] UID ${callerUid} (${serverId}) - ` +
      `${heroId} (granted=${newlyGranted}, slot=${deployedSlotIndex}, ` +
      `CP=${totalCombatPower})`,
  );

  return {
    success: true,
    serverId,
    heroId,
    newlyGranted,
    deployedSlotIndex,
    heroes: heroesData,
    formation: formationDoc,
    totalCombatPower,
  };
});

/**
 * Chuẩn hóa mã tướng bỏ prefix "hero_" để so khớp không phân biệt hoa thường.
 * @param {string} rawId Mã tướng thô
 * @return {string} Khóa chuẩn hóa
 */
function normalizeBareHeroKey(rawId) {
  return String(rawId || "").trim().toLowerCase().replace(/^hero_/, "");
}

/**
 * Tìm một mẫu hình ảnh trang bị hợp lệ theo Slot trên database (default)/ItemConfigs.
 * @param {number} slot Ô trang bị (1..6)
 * @return {Promise<{templateId: string, setId: string}>} Mẫu trang bị
 */
async function loadEquipmentTemplateForSlot(slot) {
  const snap = await admin.firestore()
      .collection("ItemConfigs")
      .where("Type", "==", E.ITEM_TYPE_EQUIPMENT)
      .get();
  let fallbackDoc = null;
  for (const doc of snap.docs) {
    const d = doc.data() || {};
    const docSlot = Number(d.Slot);
    if (docSlot === slot) {
      return {
        templateId: String(d.ItemId || doc.id),
        setId: String(d.SetId || ""),
      };
    }
    if (!fallbackDoc && Number.isInteger(docSlot) &&
        docSlot >= 1 && docSlot <= E.EQUIP_SLOT_COUNT) {
      fallbackDoc = {
        templateId: String(d.ItemId || doc.id),
        setId: String(d.SetId || ""),
      };
    }
  }
  return fallbackDoc || {templateId: "equip_weapon_01", setId: ""};
}

/**
 * Cấp vật phẩm / mảnh tướng / trang bị hướng dẫn theo whitelist (idempotent theo rewardKey trong Progress.ClaimedTutorialRewards).
 */
exports.claimTutorialItemReward = onCallSecure("claimTutorialItemReward", async (request) => {
  if (!request.auth || !request.auth.uid) {
    throw new HttpsError(
        "unauthenticated",
        "Yêu cầu đăng nhập trước khi nhận vật phẩm hướng dẫn.",
    );
  }

  const callerUid = request.auth.uid;
  const data = request.data || {};
  const rewardKey = typeof data.rewardKey === "string" ?
    data.rewardKey.trim() : "";
  const rule = TUTORIAL_ITEM_REWARDS[rewardKey];
  if (!rule) {
    throw new HttpsError(
        "invalid-argument",
        `Gói quà hướng dẫn '${rewardKey}' không hợp lệ.`,
    );
  }

  const equipTemplate = rule.grantEquipment ?
    await loadEquipmentTemplateForSlot(Number(rule.grantEquipment.slot) || 1) :
    null;

  const {serverId, shardDb} = await resolveShard(data.serverId);
  const userDataCol = shardDb
      .collection("Users")
      .doc(callerUid)
      .collection("UserData");
  const progressRef = userDataCol.doc("Progress");
  const invRef = userDataCol.doc("Inventory");
  const heroesRef = userDataCol.doc("Heroes");
  const equipRef = userDataCol.doc("Equipments");
  const walletRef = userDataCol.doc("Wallet");

  try {
    const result = await shardDb.runTransaction(async (transaction) => {
      const [
        progressSnap,
        invSnap,
        heroesSnap,
        equipSnap,
        walletSnap,
      ] = await Promise.all([
        transaction.get(progressRef),
        transaction.get(invRef),
        transaction.get(heroesRef),
        transaction.get(equipRef),
        transaction.get(walletRef),
      ]);

      const progressData = progressSnap.exists ?
        (progressSnap.data() || {}) : {};
      const claimedList = Array.isArray(progressData.ClaimedTutorialRewards) ?
        progressData.ClaimedTutorialRewards : [];
      const invData = Object.assign(
          {},
          (invSnap.exists && invSnap.data()) || {},
      );
      const heroesData = (heroesSnap.exists && heroesSnap.data()) || {};
      const equipsData = Object.assign(
          {},
          (equipSnap.exists && equipSnap.data()) || {},
      );
      const walletData = Object.assign(
          {},
          (walletSnap.exists && walletSnap.data()) || {},
      );

      if (claimedList.includes(rewardKey)) {
        return {
          alreadyClaimed: true,
          newlyGranted: false,
          grantedItems: [],
          grantedEquipments: [],
          inventory: invData,
          equipments: equipsData,
          wallet: walletData,
        };
      }

      const skipHeroBare = normalizeBareHeroKey(rule.skipShardIfHeroOwned);
      const alreadyOwnsHero = Boolean(skipHeroBare) && Object.keys(heroesData).some(
          (k) => normalizeBareHeroKey(k) === skipHeroBare,
      );

      const grantedItems = [];
      let invMutated = false;
      if (!alreadyOwnsHero && Array.isArray(rule.grantItems)) {
        for (const itemEntry of rule.grantItems) {
          const itemId = String(itemEntry.itemId || "").trim();
          const qty = Math.max(1, Math.floor(Number(itemEntry.quantity) || 0));
          if (!itemId || qty <= 0) continue;
          invData[itemId] = (Number(invData[itemId]) || 0) + qty;
          grantedItems.push({ItemId: itemId, Quantity: qty});
          invMutated = true;
        }
      }

      if (Array.isArray(rule.ensureMinItems)) {
        for (const minEntry of rule.ensureMinItems) {
          const itemId = String(minEntry.itemId || "").trim();
          const minQty = Math.max(1, Math.floor(Number(minEntry.minQuantity) || 0));
          if (!itemId || minQty <= 0) continue;
          const current = Number(invData[itemId]) || 0;
          if (current < minQty) {
            const delta = minQty - current;
            invData[itemId] = minQty;
            grantedItems.push({ItemId: itemId, Quantity: delta});
            invMutated = true;
          }
        }
      }

      const walletBeforeGold = Number(walletData.Gold) || 0;
      let walletMutated = false;
      if (Number(rule.ensureMinGold) > 0 && walletBeforeGold < rule.ensureMinGold) {
        walletData.Gold = Math.floor(Number(rule.ensureMinGold));
        walletMutated = true;
      }

      const grantedEquipments = [];
      let equipMutated = false;
      if (rule.grantEquipment && equipTemplate) {
        const equipUid = `eq_tut_${Date.now()}_${Math.floor(Math.random() * 10000)}`;
        const slot = Number(rule.grantEquipment.slot) || 1;
        const minR = Number(rule.grantEquipment.minRarity) || 0;
        const maxR = Number(rule.grantEquipment.maxRarity) || 0;
        const newEquip = E.rollDynamicEquipment(
            equipUid,
            equipTemplate.templateId,
            slot,
            equipTemplate.setId,
            minR,
            maxR,
        );
        equipsData[equipUid] = newEquip;
        grantedEquipments.push(newEquip);
        equipMutated = true;
      }

      if (invMutated) {
        transaction.set(invRef, invData, {merge: true});
      }
      if (walletMutated) {
        transaction.set(walletRef, {Gold: walletData.Gold}, {merge: true});
      }
      if (equipMutated && grantedEquipments.length > 0) {
        const equipPatch = {};
        for (const eq of grantedEquipments) {
          equipPatch[eq.EquipUid] = eq;
        }
        transaction.set(equipRef, equipPatch, {merge: true});
      }

      transaction.set(
          progressRef,
          {
            ClaimedTutorialRewards: FieldValue.arrayUnion(rewardKey),
            TutorialUpdatedAt: new Date().toISOString(),
          },
          {merge: true},
      );

      const newlyGranted = grantedItems.length > 0 ||
        grantedEquipments.length > 0 ||
        walletMutated;
      if (newlyGranted) {
        recordPlayerActivityInTx(transaction, shardDb, callerUid, {
          serverId,
          category: "ITEM",
          action: "TUTORIAL_ITEM_REWARD",
          summary: `Nhận quà hướng dẫn (${rewardKey})`,
          walletBefore: {Gold: walletBeforeGold},
          walletAfter: {Gold: Number(walletData.Gold) || 0},
          itemsDelta: {
            Consumed: [],
            Rewarded: grantedItems.map((it) => ({
              ItemId: it.ItemId,
              ItemName: it.ItemId,
              Quantity: it.Quantity,
            })),
          },
          metadata: {
            rewardKey,
            alreadyOwnsHero,
            grantedItems,
            grantedEquipCount: grantedEquipments.length,
          },
        });
      }

      return {
        alreadyClaimed: false,
        newlyGranted,
        grantedItems,
        grantedEquipments,
        inventory: invData,
        equipments: equipsData,
        wallet: walletData,
      };
    });

    logger.info(
        `[claimTutorialItemReward] UID ${callerUid} (${serverId}) - ` +
        `${rewardKey} (newlyGranted=${result.newlyGranted})`,
    );

    return {
      success: true,
      serverId,
      rewardKey,
      alreadyClaimed: result.alreadyClaimed,
      newlyGranted: result.newlyGranted,
      grantedItems: result.grantedItems,
      grantedEquipments: result.grantedEquipments,
      inventory: result.inventory,
      equipments: result.equipments,
      wallet: result.wallet,
    };
  } catch (err) {
    logger.error(`[claimTutorialItemReward] Lỗi: ${err.message}`);
    if (err instanceof HttpsError) throw err;
    throw new HttpsError("internal", err.message);
  }
});
