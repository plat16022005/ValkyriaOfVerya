const {HttpsError} = require("firebase-functions/v2/https");
const {onCallSecure} = require("../shared/secureCall");
const logger = require("firebase-functions/logger");
const admin = require("firebase-admin");
const {FieldValue} = require("firebase-admin/firestore");
const {resolveShard} = require("../shared/serverGuard");
const {
  computeTeamCombatPower,
  loadHeroConfig,
} = require("../shared/combatPower");
const {
  MAX_QUALITY,
  QUALITY_CORE_ITEM_ID,
  clampQuality,
  getQualityTier,
} = require("../shared/heroQuality");
const {
  MAX_STAR,
  clampStar,
  stripHeroPrefix,
  getBaseShardUnit,
  getShardCostToNextStar,
} = require("../shared/heroStar");
const {recordPlayerActivityInTx} = require("../shared/playerLogger");
const {trackGameplayEvent} = require("../analytics/analyticsTracker");
const {
  syncPlayerLeaderboardSummary,
} = require("../leaderboard/leaderboardSync");

/**
 * Kiểm tra đăng nhập, tách heroId và resolve Shard DB từ request onCall.
 * @param {object} request Dữ liệu request từ Firebase Functions v2
 * @param {string} unauthMsg Thông báo lỗi khi chưa đăng nhập
 * @return {Promise<object>} Thông tin callerUid, heroId, serverId, shardDb, refs
 */
async function resolveHeroMutationContext(request, unauthMsg) {
  if (!request.auth || !request.auth.uid) {
    throw new HttpsError("unauthenticated", unauthMsg);
  }
  const callerUid = request.auth.uid;
  const data = request.data || {};
  const heroId = String(data.heroId || "").trim();
  if (!heroId) {
    throw new HttpsError("invalid-argument", "Thiếu mã tướng (heroId).");
  }

  const {serverId, shardDb} = await resolveShard(data.serverId);
  const userDataCol = shardDb
      .collection("Users")
      .doc(callerUid)
      .collection("UserData");

  return {
    callerUid,
    heroId,
    serverId,
    shardDb,
    refs: {
      heroesRef: userDataCol.doc("Heroes"),
      invRef: userDataCol.doc("Inventory"),
      equipRef: userDataCol.doc("Equipments"),
      formationRef: userDataCol.doc("Formation"),
      profileRef: userDataCol.doc("Profile"),
    },
  };
}

/**
 * Đọc danh sách ID Tướng thuộc đội hình đang xuất chiến từ document Formation.
 * @param {FirebaseFirestore.DocumentSnapshot} formationSnap Snapshot Formation
 * @return {string[]} Danh sách heroId đang trong đội hình active
 */
function extractActiveHeroIds(formationSnap) {
  const formation = formationSnap.exists ? (formationSnap.data() || {}) : {};
  const activeIdx = Math.min(
      Math.max(Number(formation.ActiveTeamIndex) || 1, 1),
      3,
  );
  const activeTeam = Array.isArray(formation[`Team${activeIdx}`]) ?
    formation[`Team${activeIdx}`] : [];
  return activeTeam
      .map((slot) => slot && String(slot.HeroId || "").trim())
      .filter(Boolean);
}

/**
 * Tính lại TotalCombatPower nếu tướng vừa thay đổi nằm trong đội hình xuất chiến.
 * @param {string} heroId Mã tướng vừa nâng cấp
 * @param {object} updatedHero Dữ liệu hero mới sau cập nhật
 * @param {object} heroesData Dữ liệu gốc UserData/Heroes
 * @param {FirebaseFirestore.DocumentSnapshot} formationSnap Snapshot Formation
 * @param {object} equipmentsData Nội dung UserData/Equipments
 * @return {Promise<number|null>} CP mới hoặc null nếu tướng không trong đội hình
 */
async function recomputeActiveTeamCpIfNeeded(
    heroId,
    updatedHero,
    heroesData,
    formationSnap,
    equipmentsData,
) {
  const activeHeroIds = extractActiveHeroIds(formationSnap);
  if (!activeHeroIds.includes(heroId)) return null;

  const updatedHeroes = {
    ...heroesData,
    [heroId]: updatedHero,
  };
  return computeTeamCombatPower(activeHeroIds, updatedHeroes, equipmentsData);
}

/**
 * Tra cứu cấu hình Mảnh Tướng trên database default (ItemConfigs).
 * @param {string} heroId Mã tướng
 * @return {Promise<{shardItemId: string, shardCfg: object|null}>} Cấu hình mảnh
 */
async function loadHeroShardConfig(heroId) {
  const bareKey = stripHeroPrefix(heroId);
  const col = admin.firestore().collection("ItemConfigs");
  const candidates = [
    `shard_hero_${bareKey}`,
    `shard_${bareKey}`,
  ];

  for (const docId of candidates) {
    if (!docId) continue;
    const snap = await col.doc(docId).get();
    if (snap.exists) {
      return {shardItemId: docId, shardCfg: snap.data() || {}};
    }
  }

  const shardSnap = await col.where("Type", "==", 3).get();
  for (const doc of shardSnap.docs) {
    const cfg = doc.data() || {};
    if (stripHeroPrefix(cfg.TargetHeroId) === bareKey) {
      return {shardItemId: doc.id, shardCfg: cfg};
    }
  }

  return {
    shardItemId: bareKey ? `shard_hero_${bareKey}` : "",
    shardCfg: null,
  };
}

/**
 * Tăng phẩm chất (Đột phá) cho Tướng bằng vật phẩm Lõi thăng hoa (item_06).
 * Mở giới hạn cấp độ tối đa và cập nhật TotalCombatPower nếu tướng đang xuất trận.
 */
exports.promoteHeroQuality = onCallSecure("promoteHeroQuality", async (request) => {
  const {
    callerUid,
    heroId,
    serverId,
    shardDb,
    refs,
  } = await resolveHeroMutationContext(
      request,
      "Yêu cầu đăng nhập trước khi tăng phẩm chất tướng.",
  );

  try {
    let syncDocs = null;
    const result = await shardDb.runTransaction(async (transaction) => {
      const heroesSnap = await transaction.get(refs.heroesRef);
      if (!heroesSnap.exists) {
        throw new HttpsError("not-found", "Không tìm thấy danh sách tướng.");
      }

      const invSnap = await transaction.get(refs.invRef);
      if (!invSnap.exists) {
        throw new HttpsError("not-found", "Không tìm thấy kho đồ.");
      }

      const formationSnap = await transaction.get(refs.formationRef);
      const equipSnap = await transaction.get(refs.equipRef);
      const equipmentsData = equipSnap.exists ? (equipSnap.data() || {}) : {};

      const heroesData = heroesSnap.data() || {};
      const hero = heroesData[heroId];
      if (!hero) {
        throw new HttpsError("not-found", `Không tìm thấy Tướng ${heroId}.`);
      }

      const oldQuality = clampQuality(hero.Quality);
      if (oldQuality >= MAX_QUALITY) {
        throw new HttpsError(
            "failed-precondition",
            "Tướng đã đạt phẩm chất tối đa.",
        );
      }

      const oldTier = getQualityTier(oldQuality);
      const requiredCores = oldTier.coreCostToNext;
      const invData = invSnap.data() || {};
      const currentCores = Number(invData[QUALITY_CORE_ITEM_ID]) || 0;
      if (currentCores < requiredCores) {
        throw new HttpsError(
            "failed-precondition",
            `Không đủ Lõi thăng hoa ` +
            `(Hiện có: ${currentCores}, cần: ${requiredCores}).`,
        );
      }

      const newQuality = oldQuality + 1;
      const newTier = getQualityTier(newQuality);
      const remainingCoreQty = currentCores - requiredCores;

      const totalCombatPower = await recomputeActiveTeamCpIfNeeded(
          heroId,
          {...hero, Quality: newQuality},
          heroesData,
          formationSnap,
          equipmentsData,
      );

      syncDocs = {
        heroes: Object.assign({}, heroesData, {
          [heroId]: Object.assign({}, hero, {Quality: newQuality}),
        }),
        equipments: equipmentsData,
        formation: formationSnap.exists ? (formationSnap.data() || {}) : {},
      };

      transaction.update(refs.heroesRef, {
        [`${heroId}.Quality`]: newQuality,
      });
      transaction.update(refs.invRef, {
        [QUALITY_CORE_ITEM_ID]: remainingCoreQty > 0 ?
          remainingCoreQty : FieldValue.delete(),
      });
      if (totalCombatPower !== null) {
        transaction.set(
            refs.profileRef,
            {TotalCombatPower: totalCombatPower},
            {merge: true},
        );
      }

      recordPlayerActivityInTx(transaction, shardDb, callerUid, {
        serverId,
        category: "HERO",
        action: "PROMOTE_HERO_QUALITY",
        summary:
          `Thăng phẩm chất tướng ${heroId}: ` +
          `${oldTier.displayName} -> ${newTier.displayName} ` +
          `(-${requiredCores} ${QUALITY_CORE_ITEM_ID})`,
        itemsDelta: {
          Consumed: [
            {
              ItemId: QUALITY_CORE_ITEM_ID,
              ItemName: "Lõi thăng hoa",
              Quantity: requiredCores,
            },
          ],
          Rewarded: [],
        },
        metadata: {
          heroId,
          oldQuality,
          newQuality,
          oldQualityName: oldTier.displayName,
          newQualityName: newTier.displayName,
          oldMaxLevel: oldTier.maxLevel,
          newMaxLevel: newTier.maxLevel,
          coresUsed: requiredCores,
          remainingCoreQty,
          totalCombatPower,
        },
      });

      return {
        heroId,
        coreItemId: QUALITY_CORE_ITEM_ID,
        oldQuality,
        newQuality,
        oldQualityName: oldTier.displayName,
        newQualityName: newTier.displayName,
        oldMaxLevel: oldTier.maxLevel,
        newMaxLevel: newTier.maxLevel,
        coresUsed: requiredCores,
        remainingCoreQty,
        totalCombatPower,
      };
    });

    await syncPlayerLeaderboardSummary(shardDb, callerUid, syncDocs, {
      serverId,
    });

    await trackGameplayEvent({
      uid: callerUid,
      serverId,
      category: "HERO",
      action: "PROMOTE_HERO_QUALITY",
      metadata: {
        heroId,
        newQuality: result.newQuality,
      },
    });

    logger.info(
        `[promoteHeroQuality] UID ${callerUid} (${serverId}) tăng phẩm ` +
        `${heroId}: ${result.oldQuality} -> ${result.newQuality} ` +
        `(-${result.coresUsed} ${QUALITY_CORE_ITEM_ID})`,
    );

    return {
      success: true,
      message: `Thăng phẩm thành công lên bậc ${result.newQualityName}!`,
      data: result,
    };
  } catch (err) {
    logger.error(`[promoteHeroQuality] Lỗi: ${err.message}`);
    if (err instanceof HttpsError) throw err;
    throw new HttpsError("internal", err.message);
  }
});

/**
 * Tăng Sao (1 -> 5) cho Tướng bằng chính Mảnh Tướng tương ứng.
 * Tăng hệ số Growth theo cấp, chỉ số Speed/Crit và cập nhật TotalCombatPower.
 */
exports.promoteHeroStar = onCallSecure("promoteHeroStar", async (request) => {
  const {
    callerUid,
    heroId,
    serverId,
    shardDb,
    refs,
  } = await resolveHeroMutationContext(
      request,
      "Yêu cầu đăng nhập trước khi tăng sao tướng.",
  );

  try {
    const [heroCfg, shardInfo] = await Promise.all([
      loadHeroConfig(heroId),
      loadHeroShardConfig(heroId),
    ]);

    const {shardItemId, shardCfg} = shardInfo;
    if (!shardItemId) {
      throw new HttpsError(
          "failed-precondition",
          `Không tìm thấy vật phẩm mảnh cho Tướng ${heroId}.`,
      );
    }

    let syncDocs = null;
    const result = await shardDb.runTransaction(async (transaction) => {
      const heroesSnap = await transaction.get(refs.heroesRef);
      if (!heroesSnap.exists) {
        throw new HttpsError("not-found", "Không tìm thấy danh sách tướng.");
      }

      const invSnap = await transaction.get(refs.invRef);
      if (!invSnap.exists) {
        throw new HttpsError("not-found", "Không tìm thấy kho đồ.");
      }

      const formationSnap = await transaction.get(refs.formationRef);
      const equipSnap = await transaction.get(refs.equipRef);
      const equipmentsData = equipSnap.exists ? (equipSnap.data() || {}) : {};

      const heroesData = heroesSnap.data() || {};
      const hero = heroesData[heroId];
      if (!hero) {
        throw new HttpsError("not-found", `Không tìm thấy Tướng ${heroId}.`);
      }

      const oldStar = clampStar(hero.Star);
      if (oldStar >= MAX_STAR) {
        throw new HttpsError(
            "failed-precondition",
            `Tướng đã đạt cấp sao tối đa (${MAX_STAR} sao).`,
        );
      }

      const requiredShards = getShardCostToNextStar(oldStar, heroCfg, shardCfg);
      const invData = invSnap.data() || {};
      const currentShards = Number(invData[shardItemId]) || 0;
      if (currentShards < requiredShards) {
        throw new HttpsError(
            "failed-precondition",
            `Không đủ Mảnh Tướng ` +
            `(Hiện có: ${currentShards}, cần: ${requiredShards}).`,
        );
      }

      const newStar = oldStar + 1;
      const remainingShardQty = currentShards - requiredShards;

      const totalCombatPower = await recomputeActiveTeamCpIfNeeded(
          heroId,
          {...hero, Star: newStar},
          heroesData,
          formationSnap,
          equipmentsData,
      );

      syncDocs = {
        heroes: Object.assign({}, heroesData, {
          [heroId]: Object.assign({}, hero, {Star: newStar}),
        }),
        equipments: equipmentsData,
        formation: formationSnap.exists ? (formationSnap.data() || {}) : {},
      };

      transaction.update(refs.heroesRef, {
        [`${heroId}.Star`]: newStar,
      });
      transaction.update(refs.invRef, {
        [shardItemId]: remainingShardQty > 0 ?
          remainingShardQty : FieldValue.delete(),
      });
      if (totalCombatPower !== null) {
        transaction.set(
            refs.profileRef,
            {TotalCombatPower: totalCombatPower},
            {merge: true},
        );
      }

      recordPlayerActivityInTx(transaction, shardDb, callerUid, {
        serverId,
        category: "HERO",
        action: "PROMOTE_HERO_STAR",
        summary:
          `Nâng sao tướng ${heroId}: ${oldStar} Sao -> ${newStar} Sao ` +
          `(-${requiredShards} ${shardItemId})`,
        itemsDelta: {
          Consumed: [
            {
              ItemId: shardItemId,
              ItemName: (shardCfg && shardCfg.Name) || shardItemId,
              Quantity: requiredShards,
            },
          ],
          Rewarded: [],
        },
        metadata: {
          heroId,
          shardItemId,
          oldStar,
          newStar,
          shardsUsed: requiredShards,
          remainingShardQty,
          totalCombatPower,
        },
      });

      return {
        heroId,
        shardItemId,
        oldStar,
        newStar,
        shardsUsed: requiredShards,
        remainingShardQty,
        totalCombatPower,
      };
    });

    await syncPlayerLeaderboardSummary(shardDb, callerUid, syncDocs, {
      serverId,
    });

    await trackGameplayEvent({
      uid: callerUid,
      serverId,
      category: "HERO",
      action: "PROMOTE_HERO_STAR",
      metadata: {
        heroId,
        newStar: result.newStar,
      },
    });

    logger.info(
        `[promoteHeroStar] UID ${callerUid} (${serverId}) tăng sao ` +
        `${heroId}: ${result.oldStar} -> ${result.newStar} ` +
        `(-${result.shardsUsed} ${shardItemId})`,
    );

    return {
      success: true,
      message: `Tăng sao thành công lên ${result.newStar} sao!`,
      data: result,
    };
  } catch (err) {
    logger.error(`[promoteHeroStar] Lỗi: ${err.message}`);
    if (err instanceof HttpsError) throw err;
    throw new HttpsError("internal", err.message);
  }
});

/**
 * Ghép đủ số lượng Mảnh Tướng trong túi đồ để triệu hồi/mở khóa Tướng mới.
 * Nếu người chơi đã sở hữu Tướng mục tiêu thì từ chối (dùng mảnh để Tăng Sao).
 */
exports.summonHeroFromShard = onCallSecure("summonHeroFromShard", async (request) => {
  if (!request.auth || !request.auth.uid) {
    throw new HttpsError(
        "unauthenticated",
        "Yêu cầu đăng nhập trước khi ghép mảnh tướng.",
    );
  }

  const callerUid = request.auth.uid;
  const data = request.data || {};
  const shardItemId = String(data.shardItemId || "").trim();
  if (!/^[A-Za-z0-9_-]{1,64}$/.test(shardItemId)) {
    throw new HttpsError("invalid-argument", "Mã mảnh tướng không hợp lệ.");
  }

  const {serverId, shardDb} = await resolveShard(data.serverId);

  try {
    const shardSnap = await admin.firestore()
        .collection("ItemConfigs")
        .doc(shardItemId)
        .get();
    if (!shardSnap.exists) {
      throw new HttpsError(
          "not-found",
          `Không tìm thấy cấu hình mảnh '${shardItemId}'.`,
      );
    }

    const shardCfg = shardSnap.data() || {};
    if (Number(shardCfg.Type) !== 3) {
      throw new HttpsError(
          "failed-precondition",
          "Vật phẩm này không phải là mảnh tướng.",
      );
    }

    let targetHeroId = String(shardCfg.TargetHeroId || "").trim();
    if (!targetHeroId) {
      if (shardItemId.startsWith("shard_hero_")) {
        targetHeroId = `hero_${shardItemId.slice("shard_hero_".length)}`;
      } else if (shardItemId.startsWith("shard_")) {
        targetHeroId = `hero_${shardItemId.slice("shard_".length)}`;
      }
    }
    if (!targetHeroId) {
      throw new HttpsError(
          "failed-precondition",
          "Mảnh tướng chưa liên kết với tướng mục tiêu.",
      );
    }

    const heroCfg = await loadHeroConfig(targetHeroId);
    if (!heroCfg) {
      throw new HttpsError(
          "not-found",
          `Không tìm thấy cấu hình tướng '${targetHeroId}'.`,
      );
    }

    const requiredShards = getBaseShardUnit(heroCfg, shardCfg);
    if (requiredShards <= 0) {
      throw new HttpsError(
          "failed-precondition",
          "Số lượng mảnh yêu cầu không hợp lệ.",
      );
    }

    const userDataCol = shardDb
        .collection("Users")
        .doc(callerUid)
        .collection("UserData");
    const refs = {
      heroesRef: userDataCol.doc("Heroes"),
      invRef: userDataCol.doc("Inventory"),
      equipRef: userDataCol.doc("Equipments"),
      formationRef: userDataCol.doc("Formation"),
    };

    let syncDocs = null;
    const result = await shardDb.runTransaction(async (transaction) => {
      const [heroesSnap, invSnap, equipSnap, formationSnap] = await Promise.all([
        transaction.get(refs.heroesRef),
        transaction.get(refs.invRef),
        transaction.get(refs.equipRef),
        transaction.get(refs.formationRef),
      ]);

      if (!invSnap.exists) {
        throw new HttpsError("not-found", "Không tìm thấy kho đồ.");
      }

      const heroesData = heroesSnap.exists ? (heroesSnap.data() || {}) : {};
      const targetBareKey = stripHeroPrefix(targetHeroId);
      const alreadyOwned = Object.keys(heroesData).some(
          (k) => stripHeroPrefix(k) === targetBareKey,
      );
      if (alreadyOwned) {
        throw new HttpsError(
            "failed-precondition",
            "Bạn đã sở hữu tướng này rồi. Hãy dùng mảnh để Tăng Sao!",
        );
      }

      const invData = invSnap.data() || {};
      const currentShards = Number(invData[shardItemId]) || 0;
      if (currentShards < requiredShards) {
        throw new HttpsError(
            "failed-precondition",
            `Không đủ mảnh tướng ` +
            `(Hiện có: ${currentShards}, cần: ${requiredShards}).`,
        );
      }

      const remainingShardQty = currentShards - requiredShards;
      const newHero = {
        HeroId: targetHeroId,
        Level: 1,
        Star: 1,
        Quality: 0,
        Exp: 0,
        SkillLvs: [1, 1, 1],
        EquippedItemIds: [],
      };

      if (heroesSnap.exists) {
        transaction.update(refs.heroesRef, {[targetHeroId]: newHero});
      } else {
        transaction.set(refs.heroesRef, {[targetHeroId]: newHero});
      }

      transaction.update(refs.invRef, {
        [shardItemId]: remainingShardQty > 0 ?
          remainingShardQty : FieldValue.delete(),
      });

      const equipmentsData = equipSnap.exists ? (equipSnap.data() || {}) : {};
      const formationData = formationSnap.exists ?
        (formationSnap.data() || {}) : {};
      syncDocs = {
        heroes: Object.assign({}, heroesData, {[targetHeroId]: newHero}),
        equipments: equipmentsData,
        formation: formationData,
      };

      const heroName = (heroCfg && heroCfg.HeroName) || targetHeroId;
      recordPlayerActivityInTx(transaction, shardDb, callerUid, {
        serverId,
        category: "HERO",
        action: "SUMMON_HERO_FROM_SHARD",
        summary:
          `Ghép ${requiredShards}x ${shardCfg.Name || shardItemId} ` +
          `nhận tướng ${heroName}`,
        itemsDelta: {
          Consumed: [
            {
              ItemId: shardItemId,
              ItemName: (shardCfg && shardCfg.Name) || shardItemId,
              Quantity: requiredShards,
            },
          ],
          Rewarded: [],
        },
        metadata: {
          heroId: targetHeroId,
          heroName,
          shardItemId,
          shardsUsed: requiredShards,
          remainingShardQty,
        },
      });

      return {
        heroId: targetHeroId,
        heroName,
        shardItemId,
        shardsUsed: requiredShards,
        remainingShardQty,
        hero: newHero,
      };
    });

    await syncPlayerLeaderboardSummary(shardDb, callerUid, syncDocs, {
      serverId,
    });

    await trackGameplayEvent({
      uid: callerUid,
      serverId,
      category: "HERO",
      action: "SUMMON_HERO_FROM_SHARD",
      metadata: {
        heroId: result.heroId,
      },
    });

    logger.info(
        `[summonHeroFromShard] UID ${callerUid} (${serverId}) ghép thành công ` +
        `${result.heroId} (-${result.shardsUsed} ${shardItemId})`,
    );

    return {
      success: true,
      message: `Ghép thành công tướng ${result.heroName}!`,
      data: result,
    };
  } catch (err) {
    logger.error(`[summonHeroFromShard] Lỗi: ${err.message}`);
    if (err instanceof HttpsError) throw err;
    throw new HttpsError("internal", err.message);
  }
});
