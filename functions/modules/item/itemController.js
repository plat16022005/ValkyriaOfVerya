const {HttpsError} = require("firebase-functions/v2/https");
const {onCallSecure} = require("../shared/secureCall");
const logger = require("firebase-functions/logger");
const admin = require("firebase-admin");
const {FieldValue} = require("firebase-admin/firestore");
const {resolveShard} = require("../shared/serverGuard");
const {
  MAX_QUALITY,
  clampQuality,
  getMaxLevelForQuality,
} = require("../shared/heroQuality");
const {recordPlayerActivityInTx} = require("../shared/playerLogger");
const {trackGameplayEvent} = require("../analytics/analyticsTracker");
const {
  syncPlayerLeaderboardSummary,
} = require("../leaderboard/leaderboardSync");

// ── Hằng số cấu hình logic game (nguồn sự thật nằm ở Server) ─────────────────
const ITEM_TYPE_CONSUMABLE = 0;
const ITEM_TYPE_EQUIPMENT = 2;

const CONSUMABLE_ADD_EXP_TO_HERO = 1;
const CONSUMABLE_ADD_ENERGY = 2;
const CONSUMABLE_ADD_GOLD = 3;
const CONSUMABLE_ADD_GEMS = 4;

const MAX_HERO_LEVEL = 100;
const MAX_USE_AMOUNT = 10000;
const MAX_ADD_AMOUNT = 1000000;

// Giá trị EXP dự phòng CHỈ cho 3 thẻ EXP gốc khi ItemConfigs thiếu EffectValue.
const LEGACY_EXP_VALUES = {
  item_01: 200,
  item_02: 2000,
  item_03: 20000,
};

/**
 * Tra giá trị EXP dự phòng (chỉ nhận key riêng của bảng, tránh prototype).
 * @param {string} itemId Mã vật phẩm
 * @return {number} EXP dự phòng hoặc 0
 */
function legacyExp(itemId) {
  return Object.prototype.hasOwnProperty.call(LEGACY_EXP_VALUES, itemId) ?
    LEGACY_EXP_VALUES[itemId] : 0;
}

/**
 * EXP cần để lên cấp tiếp theo (thống nhất cho mọi hàm, khớp client).
 * @param {number} level Cấp hiện tại
 * @return {number} EXP cần
 */
function expRequiredForLevel(level) {
  return level * 1000;
}

/**
 * Cộng EXP và xử lý lên cấp theo trần cấp độ của phẩm chất hiện tại.
 * @param {number} level Cấp hiện tại
 * @param {number} exp EXP hiện tại
 * @param {number} gained EXP nhận thêm
 * @param {number} maxLevel Giới hạn cấp tối đa theo phẩm chất
 * @return {{level: number, exp: number, required: number}} Kết quả
 */
function applyExp(level, exp, gained, maxLevel) {
  const cap = Math.max(
      1,
      Math.min(MAX_HERO_LEVEL, Number(maxLevel) || MAX_HERO_LEVEL),
  );
  let curLevel = Math.min(level, cap);
  let curExp = curLevel >= cap ? 0 : exp + gained;
  let required = expRequiredForLevel(curLevel);
  while (curExp >= required && curLevel < cap) {
    curExp -= required;
    curLevel++;
    required = expRequiredForLevel(curLevel);
  }
  if (curLevel >= cap) {
    curExp = 0;
  }
  return {level: curLevel, exp: curExp, required};
}

/**
 * Tính tổng lượng EXP còn thiếu để đạt tới trần cấp độ (maxLevel).
 * @param {number} level Cấp hiện tại
 * @param {number} exp EXP hiện tại
 * @param {number} maxLevel Giới hạn cấp tối đa theo phẩm chất
 * @return {number} Lượng EXP cần thêm để chạm trần
 */
function expNeededToReachCap(level, exp, maxLevel) {
  const cap = Math.max(
      1,
      Math.min(MAX_HERO_LEVEL, Number(maxLevel) || MAX_HERO_LEVEL),
  );
  if (level >= cap) return 0;
  let needed = -Math.max(0, Number(exp) || 0);
  for (let lv = level; lv < cap; lv++) {
    needed += expRequiredForLevel(lv);
  }
  return Math.max(0, needed);
}

/**
 * Kiểm tra xem Tướng có còn dư địa lên cấp theo Phẩm chất hiện tại hay không.
 * @param {object} hero Dữ liệu Tướng trong UserData/Heroes
 * @return {number} Giới hạn cấp độ hiện tại của Tướng
 */
function assertHeroCanLevelUp(hero) {
  const oldLevel = Number(hero.Level) || 1;
  const quality = clampQuality(hero.Quality);
  const maxLevel = Math.min(MAX_HERO_LEVEL, getMaxLevelForQuality(quality));
  if (oldLevel >= maxLevel) {
    const hint = quality < MAX_QUALITY ?
      `Tướng đã đạt giới hạn Lv.${maxLevel}. ` +
      "Hãy tăng phẩm chất để mở khóa thêm cấp!" :
      "Tướng đã đạt cấp tối đa.";
    throw new HttpsError("failed-precondition", hint);
  }
  return maxLevel;
}

/**
 * Đọc cấu hình vật phẩm từ ItemConfigs (Database default).
 * Không nuốt lỗi: thiếu cấu hình => từ chối thao tác.
 * @param {string} itemId Mã vật phẩm
 * @return {Promise<object>} Dữ liệu cấu hình
 */
async function loadItemConfig(itemId) {
  if (!/^[A-Za-z0-9_-]{1,64}$/.test(String(itemId))) {
    throw new HttpsError("invalid-argument", "Mã vật phẩm không hợp lệ.");
  }
  const snap = await admin.firestore()
      .collection("ItemConfigs").doc(itemId).get();
  if (!snap.exists) {
    throw new HttpsError(
        "not-found",
        `Vật phẩm '${itemId}' không có cấu hình trên máy chủ.`,
    );
  }
  return snap.data() || {};
}

/**
 * Xác định EXP mỗi thẻ dựa trên cấu hình server.
 * @param {string} itemId Mã vật phẩm
 * @param {object|null} cfg ItemConfigs (có thể null)
 * @return {number} EXP mỗi vật phẩm
 */
function resolveExpPerItem(itemId, cfg) {
  const isExpItem = cfg && Number(cfg.ConsumableType) ===
    CONSUMABLE_ADD_EXP_TO_HERO;
  const effect = cfg ? Number(cfg.EffectValue) || 0 : 0;

  if (isExpItem && effect > 0) return effect;
  if (legacyExp(itemId)) return legacyExp(itemId);

  throw new HttpsError(
      "failed-precondition",
      `Vật phẩm '${itemId}' không phải thẻ EXP hợp lệ.`,
  );
}

/**
 * Bắt buộc đăng nhập và trả về UID thật của người gọi.
 * @param {object} request Yêu cầu Callable
 * @param {string} label Mô tả hành động
 * @return {string} UID
 */
function requireUid(request, label) {
  if (!request.auth || !request.auth.uid) {
    throw new HttpsError("unauthenticated", `Yêu cầu đăng nhập trước khi ${label}.`);
  }
  return request.auth.uid;
}

/**
 * Chuẩn hóa số lượng: phải là số nguyên dương trong giới hạn.
 * @param {*} raw Giá trị thô
 * @param {number} max Giới hạn trên
 * @param {string} label Tên trường (cho thông báo lỗi)
 * @return {number} Số nguyên hợp lệ
 */
function parseAmount(raw, max, label) {
  const n = Number(raw);
  if (!Number.isInteger(n) || n < 1 || n > max) {
    throw new HttpsError(
        "invalid-argument",
        `${label} phải là số nguyên từ 1 đến ${max}.`,
    );
  }
  return n;
}

/**
 * 1. Sử dụng vật phẩm tiêu hao (Callable onCall)
 * Chống hack: mọi hiệu ứng lấy từ ItemConfigs, mọi số liệu đọc từ Firestore.
 */
exports.useItem = onCallSecure("useItem", async (request) => {
  const callerUid = requireUid(request, "dùng vật phẩm");

  const data = request.data || {};
  const itemId = String(data.itemId || "").trim();
  const targetHeroId = String(data.targetHeroId || "").trim();
  if (!itemId) {
    throw new HttpsError("invalid-argument", "Thiếu mã vật phẩm (itemId).");
  }
  const amount = parseAmount(
      data.amount === undefined ? 1 : data.amount, MAX_USE_AMOUNT, "amount");

  const {serverId, shardDb} = await resolveShard(data.serverId);

  // Cấu hình vật phẩm (đọc NGOÀI transaction, không được nuốt lỗi)
  const itemConfig = await loadItemConfig(itemId);
  if (Number(itemConfig.Type) !== ITEM_TYPE_CONSUMABLE) {
    throw new HttpsError("failed-precondition", "Vật phẩm này không thể sử dụng.");
  }
  const consumableType = Number(itemConfig.ConsumableType) || 0;
  const effectValue = Number(itemConfig.EffectValue) || 0;
  const supported = [
    CONSUMABLE_ADD_EXP_TO_HERO, CONSUMABLE_ADD_ENERGY,
    CONSUMABLE_ADD_GOLD, CONSUMABLE_ADD_GEMS,
  ];
  if (!supported.includes(consumableType) || effectValue <= 0) {
    throw new HttpsError(
        "failed-precondition", "Vật phẩm này chưa hỗ trợ sử dụng trực tiếp.");
  }
  if (consumableType === CONSUMABLE_ADD_EXP_TO_HERO && !targetHeroId) {
    throw new HttpsError(
        "invalid-argument", "Cần chọn Tướng để sử dụng thẻ/sách EXP.");
  }

  const userDataCol = shardDb.collection("Users").doc(callerUid)
      .collection("UserData");
  const invRef = userDataCol.doc("Inventory");
  const walletRef = userDataCol.doc("Wallet");
  const heroesRef = userDataCol.doc("Heroes");

  try {
    const result = await shardDb.runTransaction(async (transaction) => {
      // Mọi thao tác ĐỌC phải thực hiện trước khi GHI
      const invSnap = await transaction.get(invRef);
      const walletSnap = await transaction.get(walletRef);
      const heroesSnap = consumableType === CONSUMABLE_ADD_EXP_TO_HERO ?
        await transaction.get(heroesRef) : null;

      if (!invSnap.exists) {
        throw new HttpsError("not-found", "Không tìm thấy kho đồ của người chơi.");
      }
      const currentQty = Number((invSnap.data() || {})[itemId]) || 0;
      if (currentQty < amount) {
        throw new HttpsError(
            "failed-precondition",
            `Số lượng vật phẩm không đủ (Hiện có: ${currentQty}, cần: ${amount}).`,
        );
      }

      const total = effectValue * amount;
      const effects = {};
      const wallet = walletSnap.exists ? (walletSnap.data() || {}) : {};

      if (consumableType === CONSUMABLE_ADD_ENERGY) {
        const maxEnergy = Number(wallet.MaxEnergy) || 120;
        const newEnergy = Math.min(
            maxEnergy * 2, (Number(wallet.Energy) || 0) + total);
        transaction.set(walletRef, {Energy: newEnergy}, {merge: true});
        effects.energyAdded = total;
        effects.newEnergy = newEnergy;
      } else if (consumableType === CONSUMABLE_ADD_GOLD) {
        const newGold = (Number(wallet.Gold) || 0) + total;
        transaction.set(walletRef, {Gold: newGold}, {merge: true});
        effects.goldAdded = total;
        effects.newGold = newGold;
      } else if (consumableType === CONSUMABLE_ADD_GEMS) {
        const newGems = (Number(wallet.Gems) || 0) + total;
        transaction.set(walletRef, {Gems: newGems}, {merge: true});
        effects.gemsAdded = total;
        effects.newGems = newGems;
      } else {
        const heroes = (heroesSnap.exists && heroesSnap.data()) || {};
        const hero = heroes[targetHeroId];
        if (!hero) {
          throw new HttpsError(
              "not-found", `Người chơi không sở hữu tướng ${targetHeroId}.`);
        }
        const oldLevel = Number(hero.Level) || 1;
        const maxLevel = assertHeroCanLevelUp(hero);
        const res = applyExp(oldLevel, Number(hero.Exp) || 0, total, maxLevel);
        transaction.update(heroesRef, {
          [`${targetHeroId}.Level`]: res.level,
          [`${targetHeroId}.Exp`]: res.exp,
        });
        effects.expGained = total;
        effects.newLevel = res.level;
        effects.newExp = res.exp;
      }

      const newQty = currentQty - amount;
      transaction.update(invRef, {
        [itemId]: newQty > 0 ? newQty : FieldValue.delete(),
      });

      const afterWallet = {
        Gold: effects.newGold !== undefined ?
          effects.newGold : (Number(wallet.Gold) || 0),
        Gems: effects.newGems !== undefined ?
          effects.newGems : (Number(wallet.Gems) || 0),
        Energy: effects.newEnergy !== undefined ?
          effects.newEnergy : (Number(wallet.Energy) || 0),
      };

      recordPlayerActivityInTx(transaction, shardDb, callerUid, {
        serverId,
        category: "ITEM",
        action: "USE_CONSUMABLE_ITEM",
        summary:
          `Sử dụng ${amount}x vật phẩm ${itemConfig.Name || itemId}` +
          (targetHeroId ? ` cho tướng ${targetHeroId}` : ""),
        walletBefore: wallet,
        walletAfter: afterWallet,
        itemsDelta: {
          Consumed: [
            {
              ItemId: itemId,
              ItemName: itemConfig.Name || itemId,
              Quantity: amount,
            },
          ],
          Rewarded: [],
        },
        metadata: {
          itemId,
          amountUsed: amount,
          remainingQty: newQty,
          targetHeroId: targetHeroId || "",
          effects,
        },
      });

      return {itemId, amountUsed: amount, remainingQty: newQty, effects};
    });

    if (result && result.effects &&
        (result.effects.playerExp ||
         result.effects.heroExp ||
         result.effects.expGained ||
         result.effects.newLevel)) {
      await syncPlayerLeaderboardSummary(shardDb, callerUid, null, {serverId});
    }

    logger.info(
        `[useItem] UID ${callerUid} (${serverId}) đã dùng ${amount}x ${itemId}`);
    return {
      success: true,
      message: "Sử dụng vật phẩm thành công!",
      data: result,
    };
  } catch (err) {
    logger.error(`[useItem] Lỗi: ${err.message}`);
    if (err instanceof HttpsError) throw err;
    throw new HttpsError("internal", err.message);
  }
});

/**
 * 2. Mặc trang bị cho Tướng (Callable onCall)
 * Yêu cầu: vật phẩm là Equipment (ItemConfigs) và người chơi thực sự sở hữu
 * (số bản đã mặc trên mọi tướng + 1 <= số lượng trong kho).
 */
exports.equipHeroItem = onCallSecure("equipHeroItem", async (request) => {
  const callerUid = requireUid(request, "mặc trang bị");

  const data = request.data || {};
  const heroId = String(data.heroId || "").trim();
  const equipmentItemId = String(data.equipmentItemId || "").trim();
  if (!heroId || !equipmentItemId) {
    throw new HttpsError("invalid-argument", "Thiếu heroId hoặc equipmentItemId.");
  }

  const {serverId, shardDb} = await resolveShard(data.serverId);

  const itemConfig = await loadItemConfig(equipmentItemId);
  if (Number(itemConfig.Type) !== ITEM_TYPE_EQUIPMENT) {
    throw new HttpsError("failed-precondition", "Vật phẩm này không phải là trang bị.");
  }

  const userDataCol = shardDb.collection("Users").doc(callerUid)
      .collection("UserData");
  const heroesRef = userDataCol.doc("Heroes");
  const invRef = userDataCol.doc("Inventory");

  try {
    await shardDb.runTransaction(async (transaction) => {
      const snap = await transaction.get(heroesRef);
      const invSnap = await transaction.get(invRef);
      if (!snap.exists) throw new HttpsError("not-found", "Không tìm thấy dữ liệu Tướng.");

      const heroes = snap.data() || {};
      const hero = heroes[heroId];
      if (!hero) throw new HttpsError("not-found", `Tướng ${heroId} không tồn tại.`);

      const equipped = Array.isArray(hero.EquippedItemIds) ?
        [...hero.EquippedItemIds] : [];
      if (equipped.includes(equipmentItemId)) return; // Đã mặc: idempotent

      let equippedCount = 0;
      for (const h of Object.values(heroes)) {
        if (h && Array.isArray(h.EquippedItemIds)) {
          equippedCount += h.EquippedItemIds
              .filter((id) => id === equipmentItemId).length;
        }
      }
      const owned = invSnap.exists ?
        Number((invSnap.data() || {})[equipmentItemId]) || 0 : 0;
      if (owned < equippedCount + 1) {
        throw new HttpsError(
            "failed-precondition", "Bạn không sở hữu trang bị này.");
      }

      equipped.push(equipmentItemId);
      transaction.update(heroesRef, {
        [`${heroId}.EquippedItemIds`]: equipped,
      });
    });

    await syncPlayerLeaderboardSummary(shardDb, callerUid, null, {serverId});

    return {
      success: true,
      message: "Mặc trang bị thành công!",
      heroId,
      equipmentItemId,
    };
  } catch (err) {
    logger.error(`[equipHeroItem] Lỗi: ${err.message}`);
    if (err instanceof HttpsError) throw err;
    throw new HttpsError("internal", err.message);
  }
});

/**
 * 3. Tháo trang bị khỏi Tướng (Callable onCall)
 */
exports.unequipHeroItem = onCallSecure("unequipHeroItem", async (request) => {
  const callerUid = requireUid(request, "tháo trang bị");

  const data = request.data || {};
  const heroId = String(data.heroId || "").trim();
  const equipmentItemId = String(data.equipmentItemId || "").trim();
  if (!heroId || !equipmentItemId) {
    throw new HttpsError("invalid-argument", "Thiếu heroId hoặc equipmentItemId.");
  }

  const {serverId, shardDb} = await resolveShard(data.serverId);
  const heroesRef = shardDb.collection("Users").doc(callerUid)
      .collection("UserData").doc("Heroes");

  try {
    await shardDb.runTransaction(async (transaction) => {
      const snap = await transaction.get(heroesRef);
      if (!snap.exists) throw new HttpsError("not-found", "Không tìm thấy dữ liệu Tướng.");

      const heroes = snap.data() || {};
      const hero = heroes[heroId];
      if (!hero) throw new HttpsError("not-found", `Tướng ${heroId} không tồn tại.`);

      const equipped = (Array.isArray(hero.EquippedItemIds) ?
        hero.EquippedItemIds : []).filter((id) => id !== equipmentItemId);

      transaction.update(heroesRef, {
        [`${heroId}.EquippedItemIds`]: equipped,
      });
    });

    await syncPlayerLeaderboardSummary(shardDb, callerUid, null, {serverId});

    return {
      success: true,
      message: "Tháo trang bị thành công!",
      heroId,
      equipmentItemId,
    };
  } catch (err) {
    logger.error(`[unequipHeroItem] Lỗi: ${err.message}`);
    if (err instanceof HttpsError) throw err;
    throw new HttpsError("internal", err.message);
  }
});

/**
 * 4. Nâng cấp Tướng bằng loạt Thẻ EXP (Batch Level Up)
 * Client gửi { targetHeroId, items: { "item_01": 5 } }. Server tự tra EXP từ
 * ItemConfigs, trừ thẻ, cộng EXP trong 1 transaction và trả về kết quả.
 */
exports.useHeroExpBatch = onCallSecure("useHeroExpBatch", async (request) => {
  const callerUid = requireUid(request, "nâng cấp tướng");

  const data = request.data || {};
  const rawItems = data.items;
  const targetHeroId = String(data.targetHeroId || "").trim();

  if (!targetHeroId || !rawItems || typeof rawItems !== "object" ||
      Array.isArray(rawItems) || Object.keys(rawItems).length === 0) {
    throw new HttpsError("invalid-argument", "Thiếu targetHeroId hoặc danh sách items.");
  }

  // Chuẩn hóa danh sách thẻ
  const items = {};
  for (const [id, rawQty] of Object.entries(rawItems)) {
    const qty = Number(rawQty);
    if (!Number.isFinite(qty) || qty <= 0) continue;
    items[id] = parseAmount(qty, MAX_USE_AMOUNT, `Số lượng ${id}`);
  }
  if (Object.keys(items).length === 0) {
    throw new HttpsError("invalid-argument", "Danh sách items không hợp lệ.");
  }

  const {serverId, shardDb} = await resolveShard(data.serverId);

  // EXP mỗi thẻ: tra ItemConfigs ngoài transaction, không nuốt lỗi
  const expPerItem = {};
  for (const id of Object.keys(items)) {
    let cfg = null;
    try {
      cfg = await loadItemConfig(id);
    } catch (e) {
      if (!legacyExp(id)) throw e;
    }
    expPerItem[id] = resolveExpPerItem(id, cfg);
  }

  const userDataCol = shardDb.collection("Users").doc(callerUid)
      .collection("UserData");
  const invRef = userDataCol.doc("Inventory");
  const heroesRef = userDataCol.doc("Heroes");

  try {
    const result = await shardDb.runTransaction(async (transaction) => {
      const invSnap = await transaction.get(invRef);
      if (!invSnap.exists) throw new HttpsError("not-found", "Không tìm thấy kho đồ.");
      const heroesSnap = await transaction.get(heroesRef);
      if (!heroesSnap.exists) throw new HttpsError("not-found", "Không tìm thấy danh sách tướng.");

      const invData = invSnap.data() || {};
      const hero = (heroesSnap.data() || {})[targetHeroId];
      if (!hero) throw new HttpsError("not-found", `Không tìm thấy Tướng ${targetHeroId}.`);

      const oldLevel = Number(hero.Level) || 1;
      const oldExp = Number(hero.Exp) || 0;
      const maxLevel = assertHeroCanLevelUp(hero);
      const neededToCap = expNeededToReachCap(oldLevel, oldExp, maxLevel);

      for (const [id, qty] of Object.entries(items)) {
        const currentQty = Number(invData[id]) || 0;
        if (currentQty < qty) {
          throw new HttpsError(
              "failed-precondition",
              `Không đủ thẻ ${id} (Có: ${currentQty}, Cần: ${qty}).`,
          );
        }
      }

      // Sắp xếp thẻ theo giá trị EXP giảm dần và chỉ trừ đúng số thẻ cần thiết để đạt maxLevel
      const sortedEntries = Object.entries(items).sort(
          (a, b) => (expPerItem[b[0]] || 0) - (expPerItem[a[0]] || 0),
      );

      let totalExpGained = 0;
      const invUpdates = {};
      const usedItems = {};
      for (const [id, qty] of sortedEntries) {
        const stillNeeded = neededToCap - totalExpGained;
        if (stillNeeded <= 0) continue;

        const unitExp = expPerItem[id];
        const maxNeededQty = Math.ceil(stillNeeded / unitExp);
        const usedQty = Math.min(qty, maxNeededQty);
        if (usedQty <= 0) continue;

        const currentQty = Number(invData[id]) || 0;
        totalExpGained += unitExp * usedQty;
        usedItems[id] = usedQty;
        const remain = currentQty - usedQty;
        invUpdates[id] = remain > 0 ? remain : FieldValue.delete();
      }

      const res = applyExp(oldLevel, oldExp, totalExpGained, maxLevel);

      if (Object.keys(invUpdates).length > 0) {
        transaction.update(invRef, invUpdates);
      }
      transaction.update(heroesRef, {
        [`${targetHeroId}.Level`]: res.level,
        [`${targetHeroId}.Exp`]: res.exp,
      });

      recordPlayerActivityInTx(transaction, shardDb, callerUid, {
        serverId,
        category: "HERO",
        action: "LEVEL_UP_HERO_BATCH",
        summary:
          `Nâng cấp tướng ${targetHeroId}: ` +
          `Lv.${oldLevel} -> Lv.${res.level} (+${totalExpGained} EXP)`,
        itemsDelta: {
          Consumed: usedItems,
          Rewarded: [],
        },
        metadata: {
          heroId: targetHeroId,
          oldLevel,
          newLevel: res.level,
          oldExp,
          newExp: res.exp,
          totalExpGained,
          usedItems,
        },
      });

      return {
        heroId: targetHeroId,
        oldLevel,
        newLevel: res.level,
        oldExp,
        newExp: res.exp,
        maxExpForNewLevel: res.required,
        totalExpGained,
        usedItems,
      };
    });

    await syncPlayerLeaderboardSummary(shardDb, callerUid, null, {serverId});

    await trackGameplayEvent({
      uid: callerUid,
      serverId,
      category: "HERO",
      action: "LEVEL_UP_HERO_BATCH",
      metadata: {
        heroId: targetHeroId,
        newLevel: result.newLevel,
      },
    });

    logger.info(
        `[useHeroExpBatch] UID ${callerUid} (${serverId}) nâng tướng ` +
        `${targetHeroId}: Lv.${result.oldLevel} -> Lv.${result.newLevel} ` +
        `(+${result.totalExpGained} EXP)`);
    return {
      success: true,
      message: `Nâng cấp thành công! (+${result.totalExpGained} EXP)`,
      data: result,
    };
  } catch (err) {
    logger.error(`[useHeroExpBatch] Lỗi: ${err.message}`);
    if (err instanceof HttpsError) throw err;
    throw new HttpsError("internal", err.message);
  }
});

/**
 * 5. Thêm vật phẩm vào kho (CÔNG CỤ DEV/QUẢN TRỊ).
 * Chỉ tài khoản có Auth token role "admin" hoặc "developer" mới được gọi,
 * và mọi vật phẩm phải tồn tại trong ItemConfigs.
 * Payload: { items: { "item_01": 50 }, serverId: "server-1" }
 */
exports.addInventoryItems = onCallSecure("addInventoryItems", async (request) => {
  const callerUid = requireUid(request, "thêm vật phẩm");

  const role = String(
      (request.auth.token && request.auth.token.role) || "").toLowerCase();
  if (role !== "admin" && role !== "developer") {
    throw new HttpsError(
        "permission-denied", "Chỉ Admin/Developer mới được thêm vật phẩm.");
  }

  const data = request.data || {};
  const rawItems = data.items;
  if (!rawItems || typeof rawItems !== "object" || Array.isArray(rawItems) ||
      Object.keys(rawItems).length === 0) {
    throw new HttpsError("invalid-argument", "Danh sách items không được để trống.");
  }

  const items = {};
  for (const [itemId, rawAmount] of Object.entries(rawItems)) {
    const amount = Number(rawAmount);
    if (!Number.isFinite(amount) || amount <= 0) continue;
    items[itemId] = parseAmount(amount, MAX_ADD_AMOUNT, `Số lượng ${itemId}`);
    await loadItemConfig(itemId); // Thiếu cấu hình => từ chối
  }
  if (Object.keys(items).length === 0) {
    throw new HttpsError("invalid-argument", "Danh sách items không hợp lệ.");
  }

  const {serverId, shardDb} = await resolveShard(data.serverId);
  const invRef = shardDb.collection("Users").doc(callerUid)
      .collection("UserData").doc("Inventory");

  try {
    const updatedInventory = await shardDb.runTransaction(async (transaction) => {
      const invSnap = await transaction.get(invRef);
      const currentInv = invSnap.exists ? (invSnap.data() || {}) : {};

      const updates = {};
      const resultQuantities = {...currentInv};
      for (const [itemId, amount] of Object.entries(items)) {
        const newQty = (Number(currentInv[itemId]) || 0) + amount;
        updates[itemId] = newQty;
        resultQuantities[itemId] = newQty;
      }

      transaction.set(invRef, updates, {merge: true});

      recordPlayerActivityInTx(transaction, shardDb, callerUid, {
        serverId,
        category: "ADMIN",
        action: "ADMIN_GRANT_ITEMS",
        summary:
          `Quản trị viên [${role}] cấp vật phẩm vào túi đồ ` +
          `(${Object.keys(items).length} loại vật phẩm)`,
        itemsDelta: {
          Consumed: [],
          Rewarded: items,
        },
        metadata: {
          grantedByRole: role,
          items,
        },
      });

      return resultQuantities;
    });

    logger.info(
        `[addInventoryItems] UID ${callerUid} (${serverId}) [${role}] nhận:`,
        items);
    return {
      success: true,
      message: "Thêm vật phẩm vào kho đồ và lưu lên Firestore thành công!",
      inventory: updatedInventory,
    };
  } catch (err) {
    logger.error(`[addInventoryItems] Lỗi: ${err.message}`);
    if (err instanceof HttpsError) throw err;
    throw new HttpsError("internal", err.message);
  }
});

exports._test = {
  expRequiredForLevel,
  applyExp,
  expNeededToReachCap,
  assertHeroCanLevelUp,
  resolveExpPerItem,
  parseAmount,
};
