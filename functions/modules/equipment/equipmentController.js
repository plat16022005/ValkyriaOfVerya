const crypto = require("crypto");
const {HttpsError} = require("firebase-functions/v2/https");
const {onCallSecure} = require("../shared/secureCall");
const logger = require("firebase-functions/logger");
const admin = require("firebase-admin");
const {FieldValue} = require("firebase-admin/firestore");
const {resolveShard} = require("../shared/serverGuard");
const {
  computeTeamCombatPower,
  extractActiveHeroIds,
} = require("../shared/combatPower");
const E = require("../shared/equipmentConfig");
const {buildSeedConfigs} = require("../shared/equipmentSeed");
const {recordPlayerActivityInTx} = require("../shared/playerLogger");
const {trackGameplayEvent} = require("../analytics/analyticsTracker");
const {
  syncPlayerLeaderboardSummary,
} = require("../leaderboard/leaderboardSync");

const UID_RE = /^[A-Za-z0-9_-]{1,64}$/;
const SLOT_KEYS = [1, 2, 3, 4, 5, 6];

// ── Helpers chung ────────────────────────────────────────────────────────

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
 * Role (viết thường) từ Auth token.
 * @param {object} request Yêu cầu Callable
 * @return {string} Role
 */
function getRole(request) {
  return String((request.auth.token && request.auth.token.role) || "")
      .toLowerCase();
}

/**
 * Chuẩn hóa heroId / equipUid từ client.
 * @param {*} raw Giá trị thô
 * @param {string} label Tên trường
 * @return {string} Chuỗi hợp lệ
 */
function parseId(raw, label) {
  const id = String(raw || "").trim();
  if (!UID_RE.test(id)) {
    throw new HttpsError("invalid-argument", `${label} không hợp lệ.`);
  }
  return id;
}

/**
 * Chuẩn hóa số ô trang bị (1..6).
 * @param {*} raw Giá trị thô
 * @return {number} Số ô
 */
function parseSlot(raw) {
  const n = Number(raw);
  if (!Number.isInteger(n) || n < 1 || n > E.EQUIP_SLOT_COUNT) {
    throw new HttpsError("invalid-argument", "Ô trang bị không hợp lệ (1-6).");
  }
  return n;
}

/**
 * Nhân bản sâu dữ liệu thuần JSON.
 * @param {*} obj Dữ liệu
 * @return {*} Bản sao
 */
function clone(obj) {
  return JSON.parse(JSON.stringify(obj || {}));
}

/**
 * Gán giá trị vào object lồng nhau theo đường dẫn.
 * @param {object} obj Object đích
 * @param {string[]} path Đường dẫn
 * @param {*} value Giá trị
 */
function setIn(obj, path, value) {
  let cur = obj;
  for (let i = 0; i < path.length - 1; i++) {
    if (!cur[path[i]] || typeof cur[path[i]] !== "object") cur[path[i]] = {};
    cur = cur[path[i]];
  }
  cur[path[path.length - 1]] = value;
}

/**
 * Các tham chiếu document UserData cần dùng.
 * @param {object} shardDb Firestore shard
 * @param {string} uid UID người chơi
 * @return {object} Refs
 */
function getRefs(shardDb, uid) {
  const col = shardDb.collection("Users").doc(uid).collection("UserData");
  return {
    heroesRef: col.doc("Heroes"),
    equipRef: col.doc("Equipments"),
    formationRef: col.doc("Formation"),
    invRef: col.doc("Inventory"),
    walletRef: col.doc("Wallet"),
    profileRef: col.doc("Profile"),
  };
}

/**
 * Trạng thái làm việc trong transaction: dữ liệu RAM + các patch cần ghi.
 * @param {object} heroes Dữ liệu Heroes
 * @param {object} equips Dữ liệu Equipments
 * @return {object} State
 */
function createState(heroes, equips) {
  return {
    heroes: clone(heroes),
    equips: clone(equips),
    heroesPatch: {},
    equipPatch: {},
    touchedHeroes: new Set(),
    touchedEquips: new Set(),
    removedEquips: new Set(),
  };
}

/**
 * Tìm tướng đang mặc một món trang bị (quét EquippedSlots, không tin cờ).
 * @param {object} state State
 * @param {string} uid equipUid
 * @return {{heroId: string, slot: number}|null} Chủ sở hữu hiện tại
 */
function findOwner(state, uid) {
  for (const heroId of Object.keys(state.heroes)) {
    const slots = (state.heroes[heroId] || {}).EquippedSlots || {};
    for (const key of Object.keys(slots)) {
      if (slots[key] === uid) return {heroId, slot: Number(key)};
    }
  }
  return null;
}

/**
 * Tháo món đang ở ô `slot` của tướng `heroId` (nếu có).
 * @param {object} state State
 * @param {string} heroId Mã tướng
 * @param {number} slot Số ô
 */
function detach(state, heroId, slot) {
  const hero = state.heroes[heroId];
  if (!hero || !hero.EquippedSlots) return;
  const uid = hero.EquippedSlots[slot];
  if (!uid) return;

  delete hero.EquippedSlots[slot];
  setIn(state.heroesPatch, [heroId, "EquippedSlots", String(slot)],
      FieldValue.delete());
  state.touchedHeroes.add(heroId);

  if (state.equips[uid]) {
    state.equips[uid].EquippedHeroId = "";
    setIn(state.equipPatch, [uid, "EquippedHeroId"], "");
    state.touchedEquips.add(uid);
  }
}

/**
 * Mặc món `uid` vào ô `slot` của tướng `heroId`.
 * @param {object} state State
 * @param {string} heroId Mã tướng
 * @param {number} slot Số ô
 * @param {string} uid equipUid
 */
function attach(state, heroId, slot, uid) {
  const hero = state.heroes[heroId];
  if (!hero.EquippedSlots) hero.EquippedSlots = {};
  hero.EquippedSlots[slot] = uid;
  setIn(state.heroesPatch, [heroId, "EquippedSlots", String(slot)], uid);
  state.touchedHeroes.add(heroId);

  state.equips[uid].EquippedHeroId = heroId;
  setIn(state.equipPatch, [uid, "EquippedHeroId"], heroId);
  state.touchedEquips.add(uid);
}

/**
 * Tháo món `uid` khỏi chủ hiện tại (nếu có).
 * @param {object} state State
 * @param {string} uid equipUid
 */
function detachFromOwner(state, uid) {
  const owner = findOwner(state, uid);
  if (owner) detach(state, owner.heroId, owner.slot);
}

/**
 * Tính lại TotalCombatPower của đội hình đang xuất chiến.
 * @param {object} formationSnap Snapshot Formation
 * @param {object} heroes Dữ liệu Heroes (sau thay đổi)
 * @param {object} equips Dữ liệu Equipments (sau thay đổi)
 * @return {Promise<number|null>} CP hoặc null nếu chưa có đội hình
 */
async function computeActiveCp(formationSnap, heroes, equips) {
  const ids = extractActiveHeroIds(
    formationSnap.exists ? formationSnap.data() : {});
  if (ids.length === 0) return null;
  return computeTeamCombatPower(ids, heroes, equips);
}

/**
 * Ghi các patch trong state và CP mới vào transaction.
 * @param {object} tx Transaction
 * @param {object} refs Refs UserData
 * @param {object} state State
 * @param {number|null} cp TotalCombatPower mới
 */
function writeState(tx, refs, state, cp) {
  if (Object.keys(state.heroesPatch).length > 0) {
    tx.set(refs.heroesRef, state.heroesPatch, {merge: true});
  }
  if (Object.keys(state.equipPatch).length > 0) {
    tx.set(refs.equipRef, state.equipPatch, {merge: true});
  }
  if (cp !== null && cp !== undefined) {
    tx.set(refs.profileRef, {TotalCombatPower: cp}, {merge: true});
  }
}

/**
 * Dựng gói kết quả trả về client (đủ để cập nhật RAM, không cần đọc lại).
 * @param {object} state State
 * @param {number|null} cp TotalCombatPower mới
 * @return {object} Delta
 */
function buildDelta(state, cp) {
  const heroSlots = {};
  for (const heroId of state.touchedHeroes) {
    heroSlots[heroId] = (state.heroes[heroId] || {}).EquippedSlots || {};
  }
  const equipments = {};
  for (const uid of state.touchedEquips) {
    if (state.equips[uid]) equipments[uid] = state.equips[uid];
  }
  return {
    totalCombatPower: cp,
    heroSlots,
    equipments,
    removedEquipUids: [...state.removedEquips],
  };
}

/**
 * Đọc nhanh Heroes/Equipments/Formation trong transaction.
 * @param {object} tx Transaction
 * @param {object} refs Refs UserData
 * @return {Promise<object>} Dữ liệu + snapshot
 */
async function readCore(tx, refs) {
  const heroesSnap = await tx.get(refs.heroesRef);
  const equipSnap = await tx.get(refs.equipRef);
  const formationSnap = await tx.get(refs.formationRef);
  return {
    heroes: heroesSnap.exists ? (heroesSnap.data() || {}) : {},
    equips: equipSnap.exists ? (equipSnap.data() || {}) : {},
    formationSnap,
  };
}

/**
 * Chạy một thao tác trang bị trong transaction với xử lý lỗi thống nhất.
 * @param {string} name Tên hàm (log)
 * @param {object} shardDb Firestore shard
 * @param {Function} work Hàm xử lý transaction
 * @return {Promise<*>} Kết quả của work
 */
async function runEquipTx(name, shardDb, work) {
  try {
    return await shardDb.runTransaction(work);
  } catch (err) {
    logger.error(`[${name}] Lỗi: ${err.message}`);
    if (err instanceof HttpsError) throw err;
    throw new HttpsError("internal", err.message);
  }
}

// ── 1. Mặc / Tháo / Mặc nhanh ────────────────────────────────────────────

/**
 * Mặc một trang bị cho tướng. Tự động tháo món cũ cùng ô và tháo món này
 * khỏi tướng khác (nếu đang được mặc).
 */
exports.equipHeroEquipment = onCallSecure("equipHeroEquipment", async (request) => {
  const uid = requireUid(request, "mặc trang bị");
  const data = request.data || {};
  const heroId = parseId(data.heroId, "heroId");
  const equipUid = parseId(data.equipUid, "equipUid");
  const {serverId, shardDb} = await resolveShard(data.serverId);
  const refs = getRefs(shardDb, uid);
  let syncDocs = null;

  const result = await runEquipTx("equipHeroEquipment", shardDb, async (tx) => {
    const {heroes, equips, formationSnap} = await readCore(tx, refs);
    if (!heroes[heroId]) {
      throw new HttpsError("not-found", `Tướng ${heroId} không tồn tại.`);
    }
    const equip = equips[equipUid];
    if (!equip) {
      throw new HttpsError("not-found", "Bạn không sở hữu trang bị này.");
    }
    const slot = parseSlot(equip.Slot);

    const state = createState(heroes, equips);
    detachFromOwner(state, equipUid);
    detach(state, heroId, slot);
    attach(state, heroId, slot, equipUid);

    const cp = await computeActiveCp(formationSnap, state.heroes, state.equips);
    writeState(tx, refs, state, cp);
    syncDocs = {
      heroes: state.heroes,
      equipments: state.equips,
      formation: formationSnap.exists ? (formationSnap.data() || {}) : {},
    };

    recordPlayerActivityInTx(tx, shardDb, uid, {
      serverId,
      category: "EQUIPMENT",
      action: "EQUIP_HERO_EQUIPMENT",
      summary: `Mặc trang bị ${equipUid} (Ô ${slot}) cho tướng ${heroId}`,
      metadata: {
        heroId,
        equipUid,
        slot,
        templateId: equip.TemplateId || "",
        totalCombatPower: cp,
      },
    });

    return {slot, ...buildDelta(state, cp)};
  });

  await syncPlayerLeaderboardSummary(shardDb, uid, syncDocs, {serverId});

  logger.info(`[equipHeroEquipment] ${uid} (${serverId}) ${heroId} <- ${equipUid}`);
  return {
    success: true,
    message: "Mặc trang bị thành công!",
    data: {heroId, equipUid, ...result},
  };
});

/**
 * Tháo trang bị khỏi một ô của tướng.
 */
exports.unequipHeroEquipment = onCallSecure("unequipHeroEquipment", async (request) => {
  const uid = requireUid(request, "tháo trang bị");
  const data = request.data || {};
  const heroId = parseId(data.heroId, "heroId");
  const slot = parseSlot(data.slot);
  const {serverId, shardDb} = await resolveShard(data.serverId);
  const refs = getRefs(shardDb, uid);
  let syncDocs = null;

  const result = await runEquipTx("unequipHeroEquipment", shardDb, async (tx) => {
    const {heroes, equips, formationSnap} = await readCore(tx, refs);
    if (!heroes[heroId]) {
      throw new HttpsError("not-found", `Tướng ${heroId} không tồn tại.`);
    }
    const state = createState(heroes, equips);
    detach(state, heroId, slot);

    const cp = await computeActiveCp(formationSnap, state.heroes, state.equips);
    writeState(tx, refs, state, cp);
    syncDocs = {
      heroes: state.heroes,
      equipments: state.equips,
      formation: formationSnap.exists ? (formationSnap.data() || {}) : {},
    };
    return buildDelta(state, cp);
  });

  await syncPlayerLeaderboardSummary(shardDb, uid, syncDocs, {serverId});

  return {
    success: true,
    message: "Tháo trang bị thành công!",
    data: {heroId, slot, ...result},
  };
});

/**
 * Tháo toàn bộ 6 ô trang bị của một tướng.
 */
exports.unequipAllHeroEquipments = onCallSecure("unequipAllHeroEquipments", async (request) => {
  const uid = requireUid(request, "tháo trang bị");
  const data = request.data || {};
  const heroId = parseId(data.heroId, "heroId");
  const {serverId, shardDb} = await resolveShard(data.serverId);
  const refs = getRefs(shardDb, uid);
  let syncDocs = null;

  const result = await runEquipTx("unequipAllHeroEquipments", shardDb, async (tx) => {
    const {heroes, equips, formationSnap} = await readCore(tx, refs);
    if (!heroes[heroId]) {
      throw new HttpsError("not-found", `Tướng ${heroId} không tồn tại.`);
    }
    const state = createState(heroes, equips);
    for (const slot of SLOT_KEYS) detach(state, heroId, slot);

    const cp = await computeActiveCp(formationSnap, state.heroes, state.equips);
    writeState(tx, refs, state, cp);
    syncDocs = {
      heroes: state.heroes,
      equipments: state.equips,
      formation: formationSnap.exists ? (formationSnap.data() || {}) : {},
    };
    return buildDelta(state, cp);
  });

  await syncPlayerLeaderboardSummary(shardDb, uid, syncDocs, {serverId});

  return {
    success: true,
    message: "Đã tháo toàn bộ trang bị!",
    data: {heroId, ...result},
  };
});

/**
 * Server tự chọn bộ trang bị mạnh nhất (chưa ai mặc hoặc đang ở tướng này)
 * cho cả 6 ô của tướng, trong 1 transaction.
 */
exports.autoEquipBestHero = onCallSecure("autoEquipBestHero", async (request) => {
  const uid = requireUid(request, "mặc nhanh trang bị");
  const data = request.data || {};
  const heroId = parseId(data.heroId, "heroId");
  const {serverId, shardDb} = await resolveShard(data.serverId);
  const refs = getRefs(shardDb, uid);
  let syncDocs = null;

  const result = await runEquipTx("autoEquipBestHero", shardDb, async (tx) => {
    const {heroes, equips, formationSnap} = await readCore(tx, refs);
    if (!heroes[heroId]) {
      throw new HttpsError("not-found", `Tướng ${heroId} không tồn tại.`);
    }

    const state = createState(heroes, equips);

    for (const slot of SLOT_KEYS) {
      let best = null;
      let bestScore = -1;
      for (const equipUid of Object.keys(equips).sort()) {
        const eq = equips[equipUid];
        if (!eq || Number(eq.Slot) !== slot) continue;
        const owner = findOwner(state, equipUid);
        if (owner && owner.heroId !== heroId) continue;
        const score = E.scoreStats(E.computeEquipmentStats(eq));
        if (score > bestScore) {
          bestScore = score;
          best = equipUid;
        }
      }
      if (!best) continue;

      const current = ((state.heroes[heroId] || {}).EquippedSlots || {})[slot];
      if (current === best) continue;
      detachFromOwner(state, best);
      detach(state, heroId, slot);
      attach(state, heroId, slot, best);
    }

    const cp = await computeActiveCp(formationSnap, state.heroes, state.equips);
    writeState(tx, refs, state, cp);
    syncDocs = {
      heroes: state.heroes,
      equipments: state.equips,
      formation: formationSnap.exists ? (formationSnap.data() || {}) : {},
    };
    return buildDelta(state, cp);
  });

  await syncPlayerLeaderboardSummary(shardDb, uid, syncDocs, {serverId});

  return {
    success: true,
    message: "Đã mặc bộ trang bị mạnh nhất!",
    data: {heroId, ...result},
  };
});

// ── 2. Cường hóa ─────────────────────────────────────────────────────────

/**
 * Cường hóa trang bị: trừ Vàng + Đá cường hóa, tăng EnhanceLevel (mỗi +1 tăng chỉ số chính,
 * cứ mỗi mốc +10 đi qua sẽ buff ngẫu nhiên 1 dòng phụ nếu trang bị có dòng phụ).
 * levels: số cấp muốn nâng (1..100), tự dừng ở cấp tối đa của phẩm chất (+20/+40/+60/+80/+100).
 */
exports.enhanceEquipment = onCallSecure("enhanceEquipment", async (request) => {
  const uid = requireUid(request, "cường hóa trang bị");
  const data = request.data || {};
  const equipUid = parseId(data.equipUid, "equipUid");
  const levels = Number(data.levels === undefined ? 1 : data.levels);
  if (!Number.isInteger(levels) || levels < 1 || levels > 100) {
    throw new HttpsError("invalid-argument", "levels phải là số nguyên 1-100.");
  }
  const {serverId, shardDb} = await resolveShard(data.serverId);
  const refs = getRefs(shardDb, uid);
  let syncDocs = null;
  let isEquipped = false;

  const result = await runEquipTx("enhanceEquipment", shardDb, async (tx) => {
    const {heroes, equips, formationSnap} = await readCore(tx, refs);
    const walletSnap = await tx.get(refs.walletRef);
    const invSnap = await tx.get(refs.invRef);

    const equip = equips[equipUid];
    if (!equip) {
      throw new HttpsError("not-found", "Bạn không sở hữu trang bị này.");
    }

    const rarity = E.clampRarity(equip.Rarity);
    const tier = E.getRarityTier(rarity);
    const oldLevel = E.clampEnhanceLevel(equip.EnhanceLevel, rarity);
    if (oldLevel >= tier.maxEnhance) {
      throw new HttpsError(
          "failed-precondition",
          `Trang bị đã đạt cấp tối đa +${tier.maxEnhance}.`);
    }
    const newLevel = Math.min(oldLevel + levels, tier.maxEnhance);
    const cost = E.getEnhanceCost(rarity, oldLevel, newLevel);

    const wallet = walletSnap.exists ? (walletSnap.data() || {}) : {};
    const inv = invSnap.exists ? (invSnap.data() || {}) : {};
    const gold = Number(wallet.Gold) || 0;
    const stones = Number(inv[E.ENHANCE_STONE_ITEM_ID]) || 0;
    if (gold < cost.gold) {
      throw new HttpsError(
          "failed-precondition",
          `Không đủ Vàng (Hiện có: ${gold}, cần: ${cost.gold}).`);
    }
    if (stones < cost.stones) {
      throw new HttpsError(
          "failed-precondition",
          `Không đủ Đá cường hóa (Hiện có: ${stones}, cần: ${cost.stones}).`);
    }

    const state = createState(heroes, equips);
    const targetEq = state.equips[equipUid];
    targetEq.EnhanceLevel = newLevel;
    setIn(state.equipPatch, [equipUid, "EnhanceLevel"], newLevel);
    state.touchedEquips.add(equipUid);

    const upgradedMilestones = [];
    if (Array.isArray(targetEq.SubStats) && targetEq.SubStats.length > 0) {
      for (let m = E.MILESTONE_STEP; m <= newLevel; m += E.MILESTONE_STEP) {
        if (m <= oldLevel) continue;
        const idx = crypto.randomInt(0, targetEq.SubStats.length);
        const sub = targetEq.SubStats[idx];
        const statType = Number(sub.StatType);
        const gain = E.rollSubStatValue(statType, rarity);
        sub.Value = E.formatRollValue(statType, Number(sub.Value || 0) + gain);
        sub.UpgradeCount = (Number(sub.UpgradeCount) || 0) + 1;
        const meta = E.STAT_META[statType] || {};
        upgradedMilestones.push({
          level: m,
          statType,
          statName: meta.name || "",
          gained: gain,
        });
      }
      if (upgradedMilestones.length > 0) {
        setIn(state.equipPatch, [equipUid, "SubStats"], targetEq.SubStats);
      }
    }

    isEquipped = Boolean(findOwner(state, equipUid));
    const cp = isEquipped ?
      await computeActiveCp(formationSnap, state.heroes, state.equips) : null;

    const newGold = gold - cost.gold;
    const remainStones = stones - cost.stones;
    writeState(tx, refs, state, cp);
    if (isEquipped) {
      syncDocs = {
        heroes: state.heroes,
        equipments: state.equips,
        formation: formationSnap.exists ? (formationSnap.data() || {}) : {},
      };
    }
    tx.set(refs.walletRef, {Gold: newGold}, {merge: true});
    tx.set(refs.invRef, {
      [E.ENHANCE_STONE_ITEM_ID]: remainStones > 0 ?
        remainStones : FieldValue.delete(),
    }, {merge: true});

    recordPlayerActivityInTx(tx, shardDb, uid, {
      serverId,
      category: "EQUIPMENT",
      action: "ENHANCE_EQUIPMENT",
      summary:
        `Cường hóa trang bị ${equipUid} (${equip.TemplateId || ""}): ` +
        `+${oldLevel} -> +${newLevel} ` +
        `(-${cost.gold} Vàng, -${cost.stones} Đá cường hóa)`,
      walletBefore: wallet,
      walletAfter: {
        ...wallet,
        Gold: newGold,
      },
      itemsDelta: {
        Consumed: cost.stones > 0 ? [
          {
            ItemId: E.ENHANCE_STONE_ITEM_ID,
            ItemName: "Đá cường hóa",
            Quantity: cost.stones,
          },
        ] : [],
        Rewarded: [],
      },
      metadata: {
        equipUid,
        templateId: equip.TemplateId || "",
        rarity,
        oldLevel,
        newLevel,
        goldSpent: cost.gold,
        stonesSpent: cost.stones,
        upgradedMilestones,
        totalCombatPower: cp,
      },
    });

    return {
      ...buildDelta(state, cp),
      oldLevel,
      newLevel,
      goldSpent: cost.gold,
      stonesSpent: cost.stones,
      newGold,
      remainingStones: remainStones,
      upgradedMilestones,
    };
  });

  if (isEquipped) {
    await syncPlayerLeaderboardSummary(shardDb, uid, syncDocs, {serverId});
  }

  let msg = `Cường hóa thành công lên +${result.newLevel}!`;
  if (result.upgradedMilestones.length > 0) {
    const names = [...new Set(result.upgradedMilestones.map((x) => x.statName).filter(Boolean))];
    if (names.length > 0) {
      msg = `Cường hóa +${result.newLevel}! Buff dòng phụ: ${names.join(", ")}`;
    }
  }

  await trackGameplayEvent({
    uid,
    serverId,
    category: "EQUIPMENT",
    action: "ENHANCE_EQUIPMENT",
    walletDelta: {
      GoldBefore: result.goldSpent || 0,
      GoldAfter: 0,
      GemsBefore: 0,
      GemsAfter: 0,
      EnergyBefore: 0,
      EnergyAfter: 0,
    },
    metadata: {
      equipUid,
      oldLevel: result.oldLevel,
      newLevel: result.newLevel,
    },
  });

  logger.info(
      `[enhanceEquipment] ${uid} (${serverId}) ${equipUid} ` +
      `+${result.oldLevel} -> +${result.newLevel}` +
      (result.upgradedMilestones.length > 0 ? ` (milestones: ${result.upgradedMilestones.length})` : ""));
  return {
    success: true,
    message: msg,
    data: {equipUid, ...result},
  };
});

// ── 3. Khóa / Phân giải ──────────────────────────────────────────────────

/**
 * Đảo trạng thái khóa của một trang bị (chống phân giải nhầm).
 */
exports.toggleEquipmentLock = onCallSecure("toggleEquipmentLock", async (request) => {
  const uid = requireUid(request, "khóa trang bị");
  const data = request.data || {};
  const equipUid = parseId(data.equipUid, "equipUid");
  const {shardDb} = await resolveShard(data.serverId);
  const refs = getRefs(shardDb, uid);

  const result = await runEquipTx("toggleEquipmentLock", shardDb, async (tx) => {
    const {heroes, equips} = await readCore(tx, refs);
    const equip = equips[equipUid];
    if (!equip) {
      throw new HttpsError("not-found", "Bạn không sở hữu trang bị này.");
    }
    const state = createState(heroes, equips);
    const locked = !state.equips[equipUid].IsLocked;
    state.equips[equipUid].IsLocked = locked;
    setIn(state.equipPatch, [equipUid, "IsLocked"], locked);
    state.touchedEquips.add(equipUid);
    writeState(tx, refs, state, null);
    return {isLocked: locked, ...buildDelta(state, null)};
  });

  return {
    success: true,
    message: result.isLocked ? "Đã khóa trang bị." : "Đã mở khóa trang bị.",
    data: {equipUid, ...result},
  };
});

/**
 * Phân giải hàng loạt trang bị (chưa khóa, chưa mặc) thành Vàng + Đá.
 */
exports.salvageEquipments = onCallSecure("salvageEquipments", async (request) => {
  const uid = requireUid(request, "phân giải trang bị");
  const data = request.data || {};
  const raw = Array.isArray(data.equipUids) ? data.equipUids : [];
  const equipUids = [...new Set(raw.map((x) => parseId(x, "equipUid")))];
  if (equipUids.length === 0 || equipUids.length > E.MAX_SALVAGE_PER_CALL) {
    throw new HttpsError(
        "invalid-argument",
        `Chọn từ 1 đến ${E.MAX_SALVAGE_PER_CALL} trang bị để phân giải.`);
  }
  const {serverId, shardDb} = await resolveShard(data.serverId);
  const refs = getRefs(shardDb, uid);

  const result = await runEquipTx("salvageEquipments", shardDb, async (tx) => {
    const {heroes, equips} = await readCore(tx, refs);
    const walletSnap = await tx.get(refs.walletRef);
    const invSnap = await tx.get(refs.invRef);

    const state = createState(heroes, equips);
    let gold = 0;
    let stones = 0;
    for (const equipUid of equipUids) {
      const eq = equips[equipUid];
      if (!eq) {
        throw new HttpsError("not-found", `Không tìm thấy trang bị ${equipUid}.`);
      }
      if (eq.IsLocked) {
        throw new HttpsError("failed-precondition", "Trang bị đang bị khóa.");
      }
      if (findOwner(state, equipUid) || eq.EquippedHeroId) {
        throw new HttpsError(
            "failed-precondition", "Hãy tháo trang bị trước khi phân giải.");
      }
      const reward = E.getSalvageReward(eq.Rarity, eq.EnhanceLevel);
      gold += reward.gold;
      stones += reward.stones;
      state.removedEquips.add(equipUid);
    }

    const removePatch = {};
    for (const equipUid of equipUids) {
      removePatch[equipUid] = FieldValue.delete();
    }
    tx.set(refs.equipRef, removePatch, {merge: true});

    const wallet = walletSnap.exists ? (walletSnap.data() || {}) : {};
    const inv = invSnap.exists ? (invSnap.data() || {}) : {};
    const newGold = (Number(wallet.Gold) || 0) + gold;
    const newStones = (Number(inv[E.ENHANCE_STONE_ITEM_ID]) || 0) + stones;
    tx.set(refs.walletRef, {Gold: newGold}, {merge: true});
    tx.set(refs.invRef, {[E.ENHANCE_STONE_ITEM_ID]: newStones}, {merge: true});

    recordPlayerActivityInTx(tx, shardDb, uid, {
      serverId,
      category: "EQUIPMENT",
      action: "SALVAGE_EQUIPMENTS",
      summary:
        `Phân giải ${equipUids.length} trang bị -> ` +
        `Nhận +${gold} Vàng, +${stones} Đá cường hóa`,
      walletBefore: wallet,
      walletAfter: {
        ...wallet,
        Gold: newGold,
      },
      itemsDelta: {
        Consumed: [],
        Rewarded: stones > 0 ? [
          {
            ItemId: E.ENHANCE_STONE_ITEM_ID,
            ItemName: "Đá cường hóa",
            Quantity: stones,
          },
        ] : [],
      },
      metadata: {
        salvagedCount: equipUids.length,
        salvagedEquipUids: equipUids,
        goldGained: gold,
        stonesGained: stones,
      },
    });

    return {
      ...buildDelta(state, null),
      goldGained: gold,
      stonesGained: stones,
      newGold,
      remainingStones: newStones,
    };
  });

  await trackGameplayEvent({
    uid,
    serverId,
    category: "EQUIPMENT",
    action: "SALVAGE_EQUIPMENTS",
    walletDelta: {
      GoldBefore: 0,
      GoldAfter: result.goldGained || 0,
      GemsBefore: 0,
      GemsAfter: 0,
      EnergyBefore: 0,
      EnergyAfter: 0,
    },
    metadata: {
      salvagedCount: equipUids.length,
    },
  });

  logger.info(
      `[salvageEquipments] ${uid} (${serverId}) x${equipUids.length} ` +
      `+${result.goldGained}G +${result.stonesGained} đá`);
  return {
    success: true,
    message: `Phân giải thành công ${equipUids.length} trang bị!`,
    data: result,
  };
});

// ── 4. Công cụ Dev / Admin ───────────────────────────────────────────────

/**
 * Tải toàn bộ mẫu hình ảnh trang bị hợp lệ trong (default)/ItemConfigs.
 * @return {Promise<object[]>} Danh sách {id, data}
 */
async function loadAllEquipmentVisualTemplates() {
  const snap = await admin.firestore()
      .collection("ItemConfigs")
      .where("Type", "==", E.ITEM_TYPE_EQUIPMENT)
      .get();
  const list = [];
  for (const doc of snap.docs) {
    const d = doc.data() || {};
    const slot = Number(d.Slot);
    if (Number.isInteger(slot) && slot >= 1 && slot <= E.EQUIP_SLOT_COUNT) {
      list.push({id: doc.id, data: d});
    }
  }
  return list;
}

/**
 * Cấp trang bị động ngẫu nhiên cho tài khoản gọi (CÔNG CỤ DEV/QUẢN TRỊ).
 * Chỉ role admin/developer.
 * Payload hỗ trợ:
 * - { templateIds: [...], minRarity?, maxRarity?, serverId? } hoặc
 * - { count: 1..50, slots?: [1..6], minRarity?: 0..4, maxRarity?: 0..4, serverId? }
 * Phẩm chất, Chỉ số chính và Dòng phụ đều roll ngẫu nhiên 100%; TemplateId chỉ quyết định hình ảnh/tên mẫu.
 */
exports.grantEquipments = onCallSecure("grantEquipments", async (request) => {
  const uid = requireUid(request, "cấp trang bị");
  const role = getRole(request);
  if (role !== "admin" && role !== "developer") {
    throw new HttpsError(
        "permission-denied", "Chỉ Admin/Developer mới được cấp trang bị.");
  }

  const data = request.data || {};
  const minRarity = data.minRarity !== undefined ? E.clampRarity(data.minRarity) : 0;
  const maxRarity = Math.max(minRarity, data.maxRarity !== undefined ? E.clampRarity(data.maxRarity) : 4);

  const chosenTemplates = [];
  const rawTemplateIds = Array.isArray(data.templateIds) ? data.templateIds : [];

  if (rawTemplateIds.length > 0) {
    const templateIds = rawTemplateIds.map((x) => parseId(x, "templateId"));
    if (templateIds.length > E.MAX_GRANT_PER_CALL) {
      throw new HttpsError(
          "invalid-argument",
          `Danh sách templateIds tối đa ${E.MAX_GRANT_PER_CALL} phần tử.`);
    }
    const templates = await E.loadEquipmentTemplates(templateIds);
    for (const id of templateIds) {
      const t = templates.get(id);
      if (!t || Number(t.Type) !== E.ITEM_TYPE_EQUIPMENT) {
        throw new HttpsError(
            "failed-precondition",
            `'${id}' không phải trang bị hợp lệ trong ItemConfigs.`);
      }
      parseSlot(t.Slot);
      chosenTemplates.push({id, data: t});
    }
  } else {
    const count = Number(data.count === undefined ? 6 : data.count);
    if (!Number.isInteger(count) || count < 1 || count > E.MAX_GRANT_PER_CALL) {
      throw new HttpsError(
          "invalid-argument",
          `count phải là số nguyên 1-${E.MAX_GRANT_PER_CALL}.`);
    }
    const allVisuals = await loadAllEquipmentVisualTemplates();
    if (allVisuals.length === 0) {
      throw new HttpsError(
          "failed-precondition",
          "Chưa có mẫu hình trang bị nào trong ItemConfigs. Hãy chạy seedEquipmentConfigs trước.");
    }

    const reqSlots = Array.isArray(data.slots) && data.slots.length > 0 ?
      data.slots.map((s) => parseSlot(s)) : null;

    const bySlot = new Map();
    for (const item of allVisuals) {
      const s = Number(item.data.Slot);
      if (!bySlot.has(s)) bySlot.set(s, []);
      bySlot.get(s).push(item);
    }

    const validPools = [...bySlot.keys()];
    for (let i = 0; i < count; i++) {
      let targetSlot = reqSlots ? reqSlots[i % reqSlots.length] : SLOT_KEYS[i % SLOT_KEYS.length];
      if (!bySlot.has(targetSlot)) {
        targetSlot = validPools[crypto.randomInt(0, validPools.length)];
      }
      const candidates = bySlot.get(targetSlot);
      chosenTemplates.push(candidates[crypto.randomInt(0, candidates.length)]);
    }
  }

  const {serverId, shardDb} = await resolveShard(data.serverId);
  const refs = getRefs(shardDb, uid);

  const result = await runEquipTx("grantEquipments", shardDb, async (tx) => {
    const equipSnap = await tx.get(refs.equipRef);
    const equips = equipSnap.exists ? (equipSnap.data() || {}) : {};
    if (Object.keys(equips).length + chosenTemplates.length > E.MAX_EQUIPMENTS) {
      throw new HttpsError(
          "resource-exhausted",
          `Kho trang bị tối đa ${E.MAX_EQUIPMENTS} món.`);
    }

    const created = {};
    for (const tpl of chosenTemplates) {
      const equipUid = E.newEquipUid();
      created[equipUid] = E.rollDynamicEquipment(
          equipUid,
          tpl.id,
          Number(tpl.data.Slot),
          tpl.data.SetId,
          minRarity,
          maxRarity);
    }
    tx.set(refs.equipRef, created, {merge: true});

    recordPlayerActivityInTx(tx, shardDb, uid, {
      serverId,
      category: "ADMIN",
      action: "ADMIN_GRANT_EQUIPMENTS",
      summary:
        `Quản trị viên [${role}] cấp ${chosenTemplates.length} trang bị động`,
      metadata: {
        grantedByRole: role,
        createdCount: chosenTemplates.length,
        createdEquipUids: Object.keys(created),
      },
    });

    return {equipments: created};
  });

  return {
    success: true,
    message: `Đã cấp ${chosenTemplates.length} trang bị ngẫu nhiên.`,
    data: result,
  };
});

/**
 * Nạp bộ ItemConfigs trang bị mẫu (2 mẫu ngoại hình/ô) + Đá cường hóa vào (default)/ItemConfigs,
 * đồng thời dọn các document mẫu tĩnh cũ `equip_<slot>_<rarity>_01` nếu còn tồn tại.
 * Chỉ role admin.
 */
exports.seedEquipmentConfigs = onCallSecure("seedEquipmentConfigs", async (request) => {
  requireUid(request, "nạp cấu hình trang bị");
  if (getRole(request) !== "admin") {
    throw new HttpsError("permission-denied", "Chỉ Admin mới được nạp cấu hình.");
  }

  const docs = buildSeedConfigs();
  const db = admin.firestore();
  const col = db.collection("ItemConfigs");
  const keepIds = new Set(docs.map((d) => d.ItemId));
  const legacyRe = /^equip_(weapon|helmet|armor|boots|accessory|gloves)_(common|rare|epic|legendary|mythic)_01$/;

  const existingSnap = await col.where("Type", "==", E.ITEM_TYPE_EQUIPMENT).get();
  const batch = db.batch();
  for (const snap of existingSnap.docs) {
    if (!keepIds.has(snap.id) && legacyRe.test(snap.id)) {
      batch.delete(snap.ref);
    }
  }
  for (const doc of docs) {
    batch.set(col.doc(doc.ItemId), doc);
  }
  await batch.commit();

  logger.info(`[seedEquipmentConfigs] Đã nạp ${docs.length} ItemConfigs.`);
  return {
    success: true,
    message: `Đã nạp ${docs.length} cấu hình mẫu trang bị & Đá cường hóa.`,
    data: {count: docs.length, itemIds: docs.map((d) => d.ItemId)},
  };
});
