const crypto = require("crypto");
const admin = require("firebase-admin");

/**
 * Cấu hình & công thức Trang bị Động (Procedural RPG Equipment).
 * PHẢI khớp 1:1 với Assets/Scripts/Model/Equipment/EquipmentConfig.cs.
 * - Phẩm chất 0..4 (Phổ Thông -> Thần Thoại): tối đa +20, +40, +60, +80, +100.
 * - Số dòng phụ ban đầu tăng dần theo phẩm chất (1, 2, 3, 4, 5).
 * - Cường hóa +1 tăng chỉ số chính; mỗi mốc +10 buff ngẫu nhiên 1 dòng phụ.
 * - DataObject/ItemConfigs chỉ dùng để giữ Hình ảnh & Tên mẫu (1-2 mẫu mỗi ô).
 */

const ITEM_TYPE_EQUIPMENT = 2;
const EQUIP_SLOT_COUNT = 6;
const MAX_EQUIPMENTS = 300;
const ENHANCE_STONE_ITEM_ID = "item_07";
const SALVAGE_REFUND_RATE = 0.7;
const MAX_SALVAGE_PER_CALL = 50;
const MAX_GRANT_PER_CALL = 50;
const MILESTONE_STEP = 10;

const SLOT_NAMES = {
  1: "Vũ Khí",
  2: "Mũ",
  3: "Áo Giáp",
  4: "Giày",
  5: "Phụ Kiện",
  6: "Găng Tay",
};

// Danh sách loại chỉ số khớp enum EquipStatType bên Unity C#
const STAT_TYPES = {
  HP: 1,
  ATK: 2,
  DEF: 3,
  SPEED: 4,
  CRIT_RATE: 5,
  CRIT_DAMAGE: 6,
  DODGE_RATE: 7,
  PARRY_RATE: 8,
  HP_PERCENT: 9,
  ATK_PERCENT: 10,
  DEF_PERCENT: 11,
};

// Cấu hình chỉ số gốc dòng chính (ở bậc Rarity 0)
const STAT_META = {
  1: {key: "hp", name: "HP", isInt: true, isPct: false, mainBase: 500},
  2: {key: "atk", name: "ATK", isInt: true, isPct: false, mainBase: 60},
  3: {key: "def", name: "DEF", isInt: true, isPct: false, mainBase: 35},
  4: {key: "speed", name: "Speed", isInt: false, isPct: false, mainBase: 3.0},
  5: {key: "critRate", name: "Crit Rate", isInt: false, isPct: true, mainBase: 2.2},
  6: {
    key: "critDamage", name: "Crit Damage", isInt: false, isPct: true, mainBase: 6.0,
  },
  7: {key: "dodgeRate", name: "Né tránh", isInt: false, isPct: true, mainBase: 0.68},
  8: {key: "parryRate", name: "Đỡ đòn", isInt: false, isPct: true, mainBase: 0.68},
  9: {key: "hpPct", name: "HP%", isInt: false, isPct: true, mainBase: 3.0},
  10: {key: "atkPct", name: "ATK%", isInt: false, isPct: true, mainBase: 3.0},
  11: {key: "defPct", name: "DEF%", isInt: false, isPct: true, mainBase: 3.5},
};

// Biên độ roll dòng phụ tách biệt hẳn theo từng phẩm chất [min, max]
// Rarity: 0=Phổ Thông, 1=Hiếm, 2=Sử Thi, 3=Huyền Thoại, 4=Thần Thoại
const SUB_STAT_RANGES = {
  1: {
    0: [90, 130], 1: [140, 190], 2: [210, 280], 3: [300, 380], 4: [410, 510],
  }, // HP
  2: {
    0: [9, 14], 1: [16, 23], 2: [26, 36], 3: [39, 52], 4: [56, 72],
  }, // ATK
  3: {
    0: [5, 8], 1: [10, 15], 2: [17, 24], 3: [27, 36], 4: [40, 52],
  }, // DEF
  4: {
    0: [0.5, 0.7], 1: [0.8, 1.1], 2: [1.2, 1.6], 3: [1.7, 2.2], 4: [2.4, 3.0],
  }, // Speed
  5: {
    0: [0.5, 0.7], 1: [0.8, 1.0], 2: [1.1, 1.4], 3: [1.5, 1.9], 4: [2.1, 2.5],
  }, // Crit Rate (%)
  6: {
    0: [1.0, 1.4], 1: [1.6, 2.2], 2: [2.4, 3.2], 3: [3.4, 4.4], 4: [4.8, 6.0],
  }, // Crit Dmg (%)
  7: {
    0: [0.16, 0.23], 1: [0.26, 0.34], 2: [0.38, 0.49], 3: [0.53, 0.68],
    4: [0.75, 0.9],
  }, // Né tránh (%)
  8: {
    0: [0.16, 0.23], 1: [0.26, 0.34], 2: [0.38, 0.49], 3: [0.53, 0.68],
    4: [0.75, 0.9],
  }, // Đỡ đòn (%)
  9: {
    0: [0.7, 1.1], 1: [1.2, 1.7], 2: [1.8, 2.5], 3: [2.7, 3.6], 4: [3.9, 5.0],
  }, // HP (%)
  10: {
    0: [0.7, 1.1], 1: [1.2, 1.7], 2: [1.8, 2.5], 3: [2.7, 3.6], 4: [3.9, 5.0],
  }, // ATK (%)
  11: {
    0: [0.8, 1.3], 1: [1.4, 2.0], 2: [2.1, 2.9], 3: [3.1, 4.1], 4: [4.4, 5.6],
  }, // DEF (%)
};

// Pool chỉ số chính đặc trưng theo từng ô (Speed giữ phẳng, không có Speed%)
const SLOT_MAIN_STAT_POOLS = {
  1: [STAT_TYPES.ATK, STAT_TYPES.ATK_PERCENT, STAT_TYPES.CRIT_RATE],
  2: [STAT_TYPES.HP, STAT_TYPES.HP_PERCENT, STAT_TYPES.DEF, STAT_TYPES.DEF_PERCENT],
  3: [STAT_TYPES.DEF, STAT_TYPES.DEF_PERCENT, STAT_TYPES.HP, STAT_TYPES.HP_PERCENT],
  4: [STAT_TYPES.SPEED, STAT_TYPES.HP, STAT_TYPES.HP_PERCENT, STAT_TYPES.DODGE_RATE],
  5: [
    STAT_TYPES.CRIT_RATE,
    STAT_TYPES.CRIT_DAMAGE,
    STAT_TYPES.ATK,
    STAT_TYPES.ATK_PERCENT,
  ],
  6: [
    STAT_TYPES.ATK,
    STAT_TYPES.ATK_PERCENT,
    STAT_TYPES.CRIT_DAMAGE,
    STAT_TYPES.PARRY_RATE,
  ],
};

const ALL_SUB_STATS = [
  STAT_TYPES.HP,
  STAT_TYPES.ATK,
  STAT_TYPES.DEF,
  STAT_TYPES.SPEED,
  STAT_TYPES.CRIT_RATE,
  STAT_TYPES.CRIT_DAMAGE,
  STAT_TYPES.DODGE_RATE,
  STAT_TYPES.PARRY_RATE,
  STAT_TYPES.HP_PERCENT,
  STAT_TYPES.ATK_PERCENT,
  STAT_TYPES.DEF_PERCENT,
];

// Tỉ lệ rơi phẩm chất mặc định: 40% Phổ Thông, 30% Hiếm, 18% Sử Thi, 9% Huyền Thoại, 3% Thần Thoại
const RARITY_TIERS = [
  {
    rarity: 0, name: "Phổ Thông", maxEnhance: 20, subStatCount: 1,
    mainGrowth: 0.04, rarityBaseMult: 1.0, weight: 40,
    goldBase: 300, goldStep: 100, stoneBase: 1, stoneStepDiv: 10,
    salvageGold: 200, salvageStone: 1,
  },
  {
    rarity: 1, name: "Hiếm", maxEnhance: 40, subStatCount: 2,
    mainGrowth: 0.045, rarityBaseMult: 1.25, weight: 30,
    goldBase: 500, goldStep: 150, stoneBase: 1, stoneStepDiv: 10,
    salvageGold: 500, salvageStone: 2,
  },
  {
    rarity: 2, name: "Sử Thi", maxEnhance: 60, subStatCount: 3,
    mainGrowth: 0.05, rarityBaseMult: 1.55, weight: 18,
    goldBase: 800, goldStep: 220, stoneBase: 2, stoneStepDiv: 12,
    salvageGold: 1000, salvageStone: 3,
  },
  {
    rarity: 3, name: "Huyền Thoại", maxEnhance: 80, subStatCount: 4,
    mainGrowth: 0.055, rarityBaseMult: 1.92, weight: 9,
    goldBase: 1200, goldStep: 300, stoneBase: 2, stoneStepDiv: 12,
    salvageGold: 2000, salvageStone: 5,
  },
  {
    rarity: 4, name: "Thần Thoại", maxEnhance: 100, subStatCount: 5,
    mainGrowth: 0.06, rarityBaseMult: 2.38, weight: 3,
    goldBase: 1600, goldStep: 400, stoneBase: 3, stoneStepDiv: 15,
    salvageGold: 4000, salvageStone: 8,
  },
];

/**
 * Chuyển giá trị thô sang số hữu hạn.
 * @param {*} v Giá trị thô
 * @param {number} d Giá trị mặc định
 * @return {number} Số hợp lệ
 */
function num(v, d) {
  const n = Number(v);
  return Number.isFinite(n) ? n : (d || 0);
}

/**
 * Làm tròn 2 chữ số thập phân (khớp C#: Math.Round(x*100)/100).
 * @param {number} v Giá trị
 * @return {number} Giá trị đã làm tròn
 */
function round2(v) {
  return Math.round(v * 100) / 100;
}

/**
 * Sinh số thực ngẫu nhiên [min, max] bằng crypto.
 * @param {number} min Cận dưới
 * @param {number} max Cận trên
 * @return {number} Giá trị ngẫu nhiên
 */
function randomFloat(min, max) {
  const r = crypto.randomInt(0, 1000001) / 1000000;
  return min + (max - min) * r;
}

/**
 * Giới hạn rarity hợp lệ [0, 4].
 * @param {*} raw Giá trị thô
 * @return {number} Rarity hợp lệ
 */
function clampRarity(raw) {
  const n = Math.floor(num(raw, 0));
  return Math.max(0, Math.min(RARITY_TIERS.length - 1, n));
}

/**
 * Lấy thông tin bậc phẩm chất trang bị.
 * @param {*} rarity Rarity
 * @return {object} Tier
 */
function getRarityTier(rarity) {
  return RARITY_TIERS[clampRarity(rarity)];
}

/**
 * Giới hạn cấp cường hóa theo phẩm chất.
 * @param {*} raw Cấp thô
 * @param {*} rarity Rarity
 * @return {number} Cấp hợp lệ
 */
function clampEnhanceLevel(raw, rarity) {
  const n = Math.floor(num(raw, 0));
  return Math.max(0, Math.min(getRarityTier(rarity).maxEnhance, n));
}

/**
 * Làm tròn giá trị chỉ số theo kiểu nguyên hoặc 2 chữ số thập phân.
 * @param {number} statType Mã StatType
 * @param {number} val Giá trị gốc
 * @return {number} Giá trị sau làm tròn
 */
function formatRollValue(statType, val) {
  const meta = STAT_META[statType];
  if (!meta) return 0;
  return meta.isInt ? Math.round(val) : round2(val);
}

/**
 * Roll phẩm chất ngẫu nhiên trong khoảng [minRarity, maxRarity] theo trọng số.
 * @param {number=} minRarity Cận dưới (0)
 * @param {number=} maxRarity Cận trên (4)
 * @return {number} Rarity 0..4
 */
function rollRarity(minRarity, maxRarity) {
  const minR = clampRarity(minRarity === undefined ? 0 : minRarity);
  const maxR = Math.max(minR, clampRarity(maxRarity === undefined ? 4 : maxRarity));
  let totalWeight = 0;
  for (let r = minR; r <= maxR; r++) totalWeight += RARITY_TIERS[r].weight;

  let pick = crypto.randomInt(0, Math.max(1, totalWeight));
  for (let r = minR; r <= maxR; r++) {
    pick -= RARITY_TIERS[r].weight;
    if (pick < 0) return r;
  }
  return minR;
}

/**
 * Roll 1 dòng chỉ số chính ngẫu nhiên theo Slot và Phẩm chất.
 * @param {number} slot Ô 1..6
 * @param {number} rarity Phẩm chất 0..4
 * @return {{StatType: number, BaseValue: number, Value: number, UpgradeCount: number}} MainStat
 */
function rollMainStat(slot, rarity) {
  const pool = SLOT_MAIN_STAT_POOLS[slot] || SLOT_MAIN_STAT_POOLS[1];
  const statType = pool[crypto.randomInt(0, pool.length)];
  const meta = STAT_META[statType];
  const tier = getRarityTier(rarity);
  const rollFactor = randomFloat(0.92, 1.08);
  const baseValue = formatRollValue(statType, meta.mainBase * tier.rarityBaseMult * rollFactor);
  return {
    StatType: statType,
    BaseValue: baseValue,
    Value: baseValue,
    UpgradeCount: 0,
  };
}

/**
 * Roll một lần giá trị dòng phụ theo đúng dải tách biệt của từng bậc phẩm chất (0..4).
 * (Dùng lúc tạo đồ hoặc khi buff ở mốc +10).
 * @param {number} statType Mã StatType
 * @param {number} rarity Phẩm chất 0..4
 * @return {number} Giá trị cộng thêm
 */
function rollSubStatValue(statType, rarity) {
  const meta = STAT_META[statType];
  const r = clampRarity(rarity);
  const tiers = SUB_STAT_RANGES[statType];
  if (!meta || !tiers || r < 0 || !tiers[r]) return 0;

  const min = tiers[r][0];
  const max = tiers[r][1];
  if (meta.isInt) {
    return crypto.randomInt(Math.round(min), Math.round(max) + 1);
  }
  return round2(randomFloat(min, max));
}

/**
 * Roll danh sách dòng phụ ban đầu (Phẩm 0 = 1 dòng; mỗi bậc thêm 1 dòng, tối đa 5).
 * Không trùng với MainStat và không trùng nhau.
 * @param {number} rarity Phẩm chất 0..4
 * @param {number} mainStatType Mã StatType chính
 * @return {Array<object>} Mảng SubStats
 */
function rollSubStats(rarity, mainStatType) {
  const tier = getRarityTier(rarity);
  const count = tier.subStatCount;
  if (count <= 0) return [];

  const available = ALL_SUB_STATS.filter((st) => st !== mainStatType);
  for (let i = available.length - 1; i > 0; i--) {
    const j = crypto.randomInt(0, i + 1);
    const tmp = available[i];
    available[i] = available[j];
    available[j] = tmp;
  }

  const subs = [];
  for (let i = 0; i < count && i < available.length; i++) {
    const statType = available[i];
    const val = rollSubStatValue(statType, rarity);
    subs.push({
      StatType: statType,
      BaseValue: val,
      Value: val,
      UpgradeCount: 0,
    });
  }
  return subs;
}

/**
 * Tạo mới một thực thể trang bị động hoàn chỉnh (Rarity, MainStat, SubStats roll ngẫu nhiên).
 * @param {string} equipUid UID duy nhất của trang bị
 * @param {string} templateId ID mẫu hình ảnh/tên từ ItemConfigs
 * @param {number} slot Ô trang bị 1..6
 * @param {string} setId SetId (nếu có)
 * @param {number=} minRarity Cận dưới Rarity
 * @param {number=} maxRarity Cận trên Rarity
 * @return {object} Document thực thể trang bị
 */
function rollDynamicEquipment(equipUid, templateId, slot, setId, minRarity, maxRarity) {
  const rarity = rollRarity(minRarity, maxRarity);
  const mainStat = rollMainStat(slot, rarity);
  const subStats = rollSubStats(rarity, mainStat.StatType);
  return {
    EquipUid: equipUid,
    TemplateId: templateId,
    Slot: Number(slot),
    Rarity: rarity,
    EnhanceLevel: 0,
    EquippedHeroId: "",
    IsLocked: false,
    SetId: String(setId || ""),
    CreatedAt: Date.now(),
    MainStat: mainStat,
    SubStats: subStats,
  };
}

/**
 * Bộ chỉ số rỗng.
 * @return {object} Bonus bằng 0
 */
function emptyBonus() {
  return {
    hp: 0, atk: 0, def: 0, speed: 0,
    critRate: 0, critDamage: 0, dodgeRate: 0, parryRate: 0,
    hpPct: 0, atkPct: 0, defPct: 0,
  };
}

/**
 * Tính giá trị thực tế của dòng chính tại cấp cường hóa L.
 * @param {number} statType Mã StatType
 * @param {number} baseValue Giá trị gốc ở +0
 * @param {number} rarity Phẩm chất
 * @param {number} enhanceLevel Cấp cường hóa hiện tại
 * @return {number} Giá trị sau nâng cấp
 */
function computeMainStatValue(statType, baseValue, rarity, enhanceLevel) {
  const tier = getRarityTier(rarity);
  const lv = clampEnhanceLevel(enhanceLevel, rarity);
  const mult = 1 + lv * tier.mainGrowth;
  return formatRollValue(statType, num(baseValue) * mult);
}

/**
 * Tính tổng chỉ số thực tế của một món trang bị tại cấp hiện tại.
 * @param {object} eq Dữ liệu thực thể UserEquipmentData
 * @return {object} Bộ chỉ số trang bị
 */
function computeEquipmentStats(eq) {
  const bonus = emptyBonus();
  if (!eq || !eq.MainStat || Number(eq.MainStat.StatType) <= 0) return bonus;

  const rarity = clampRarity(eq.Rarity);
  const lv = clampEnhanceLevel(eq.EnhanceLevel, rarity);
  const mainType = Number(eq.MainStat.StatType);
  const mainMeta = STAT_META[mainType];
  if (mainMeta) {
    bonus[mainMeta.key] += computeMainStatValue(
        mainType, eq.MainStat.BaseValue, rarity, lv);
  }
  if (Array.isArray(eq.SubStats)) {
    for (const sub of eq.SubStats) {
      if (!sub) continue;
      const meta = STAT_META[Number(sub.StatType)];
      if (meta) bonus[meta.key] += num(sub.Value);
    }
  }
  return bonus;
}

/**
 * Điểm đánh giá nhanh một bộ chỉ số (cùng trọng số với công thức CP + Dodge/Parry).
 * @param {object} s Chỉ số
 * @return {number} Điểm
 */
function scoreStats(s) {
  return s.hp * 0.2 + s.atk * 5 + s.def * 3 + s.speed * 15 +
    s.critRate * 25 + s.critDamage * 15 +
    s.dodgeRate * 12 + s.parryRate * 12 +
    num(s.hpPct) * 18 + num(s.atkPct) * 35 + num(s.defPct) * 15;
}

/**
 * Chi phí cường hóa từ cấp fromLevel lên toLevel.
 * @param {*} rarity Rarity
 * @param {number} fromLevel Cấp hiện tại
 * @param {number} toLevel Cấp đích
 * @return {{gold: number, stones: number}} Chi phí
 */
function getEnhanceCost(rarity, fromLevel, toLevel) {
  const tier = getRarityTier(rarity);
  let gold = 0;
  let stones = 0;
  for (let l = fromLevel; l < toLevel; l++) {
    gold += tier.goldBase + tier.goldStep * l;
    stones += tier.stoneBase + Math.floor(l / tier.stoneStepDiv);
  }
  return {gold, stones};
}

/**
 * Phần thưởng khi phân giải: giá trị gốc + 70% tài nguyên đã cường hóa.
 * @param {*} rarity Rarity
 * @param {number} enhanceLevel Cấp cường hóa hiện tại
 * @return {{gold: number, stones: number}} Phần thưởng
 */
function getSalvageReward(rarity, enhanceLevel) {
  const tier = getRarityTier(rarity);
  const invested = getEnhanceCost(rarity, 0, enhanceLevel);
  return {
    gold: tier.salvageGold + Math.floor(invested.gold * SALVAGE_REFUND_RATE),
    stones: tier.salvageStone +
      Math.floor(invested.stones * SALVAGE_REFUND_RATE),
  };
}

/**
 * Sinh mã định danh duy nhất cho một thực thể trang bị (an toàn làm field).
 * @return {string} equipUid
 */
function newEquipUid() {
  return `eq_${Date.now().toString(36)}_${crypto.randomBytes(4).toString("hex")}`;
}

/**
 * Đọc cấu hình trang bị (ItemConfigs, Database default) theo danh sách ID.
 * @param {Iterable<string>} ids Danh sách templateId
 * @return {Promise<Map<string, object>>} Map templateId -> dữ liệu
 */
async function loadEquipmentTemplates(ids) {
  const result = new Map();
  const unique = [...new Set([...ids].filter(Boolean))];
  if (unique.length === 0) return result;

  const db = admin.firestore();
  const col = db.collection("ItemConfigs");
  const snaps = await db.getAll(...unique.map((id) => col.doc(id)));
  for (const snap of snaps) {
    if (snap.exists) result.set(snap.id, snap.data() || {});
  }
  return result;
}

/**
 * Tổng chỉ số cộng thêm từ 6 ô trang bị của một tướng.
 * Bỏ qua món không tồn tại hoặc sai ô (Slot != khóa ô).
 * @param {object} hero Dữ liệu tướng
 * @param {object} equipments UserData/Equipments
 * @return {object} Tổng bonus
 */
function sumEquippedBonus(hero, equipments) {
  const total = emptyBonus();
  const slots = (hero && hero.EquippedSlots) || {};
  for (const key of Object.keys(slots)) {
    const eq = equipments[slots[key]];
    if (!eq || Number(eq.Slot) !== Number(key)) continue;
    const s = computeEquipmentStats(eq);
    for (const field of Object.keys(total)) total[field] += s[field];
  }
  return total;
}

module.exports = {
  ITEM_TYPE_EQUIPMENT,
  EQUIP_SLOT_COUNT,
  MAX_EQUIPMENTS,
  ENHANCE_STONE_ITEM_ID,
  SALVAGE_REFUND_RATE,
  MAX_SALVAGE_PER_CALL,
  MAX_GRANT_PER_CALL,
  MILESTONE_STEP,
  SLOT_NAMES,
  STAT_TYPES,
  STAT_META,
  RARITY_TIERS,
  clampRarity,
  getRarityTier,
  clampEnhanceLevel,
  formatRollValue,
  rollRarity,
  rollMainStat,
  rollSubStatValue,
  rollSubStats,
  rollDynamicEquipment,
  emptyBonus,
  computeMainStatValue,
  computeEquipmentStats,
  scoreStats,
  getEnhanceCost,
  getSalvageReward,
  newEquipUid,
  loadEquipmentTemplates,
  sumEquippedBonus,
};
