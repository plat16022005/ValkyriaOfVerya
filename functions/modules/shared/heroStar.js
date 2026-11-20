/**
 * Cấu hình 5 bậc Sao (Star Tier: 1 -> 5) cho Tướng.
 * PHẢI khớp 1:1 với Assets/Scripts/Model/HeroStarConfig.cs ở Unity Client.
 */

const MIN_STAR = 1;
const MAX_STAR = 5;
const DUPLICATE_SHARD_RATIO = 0.5;

const STAR_TIERS = [
  {
    star: 1,
    displayName: "1★",
    growthBonusPercent: 0,
    bonusSpeed: 0,
    bonusCritRate: 0,
    bonusCritDamage: 0,
    shardStepMultiplier: 0.5,
  },
  {
    star: 2,
    displayName: "2★",
    growthBonusPercent: 0.15,
    bonusSpeed: 3,
    bonusCritRate: 2,
    bonusCritDamage: 10,
    shardStepMultiplier: 1.0,
  },
  {
    star: 3,
    displayName: "3★",
    growthBonusPercent: 0.35,
    bonusSpeed: 7,
    bonusCritRate: 5,
    bonusCritDamage: 20,
    shardStepMultiplier: 1.5,
  },
  {
    star: 4,
    displayName: "4★",
    growthBonusPercent: 0.6,
    bonusSpeed: 12,
    bonusCritRate: 8,
    bonusCritDamage: 35,
    shardStepMultiplier: 2.0,
  },
  {
    star: 5,
    displayName: "5★",
    growthBonusPercent: 1.0,
    bonusSpeed: 20,
    bonusCritRate: 12,
    bonusCritDamage: 50,
    shardStepMultiplier: 0,
  },
];

const RARITY_BASE_SHARDS = {
  R: 30,
  SR: 50,
  SSR: 100,
  UR: 150,
};

const RARITY_BY_INDEX = ["R", "SR", "SSR", "UR"];

/**
 * Giới hạn số Sao hợp lệ trong [MIN_STAR, MAX_STAR].
 * @param {*} rawStar Giá trị thô từ Firestore hoặc client
 * @return {number} Số sao từ 1 đến 5
 */
function clampStar(rawStar) {
  const n = Number(rawStar);
  if (!Number.isFinite(n)) return MIN_STAR;
  return Math.max(MIN_STAR, Math.min(MAX_STAR, Math.floor(n)));
}

/**
 * Lấy thông tin cấu hình bậc Sao (1..5).
 * @param {*} rawStar Số sao hiện tại
 * @return {object} Thông tin bậc Sao
 */
function getStarTier(rawStar) {
  return STAR_TIERS[clampStar(rawStar) - MIN_STAR];
}

/**
 * Lấy hệ số nhân tăng trưởng chỉ số theo cấp (Hp/Atk/DefGrowthPerLevel).
 * @param {*} rawStar Số sao hiện tại
 * @return {number} Hệ số nhân (VD: 1.35 cho +35%)
 */
function getStarGrowthMultiplier(rawStar) {
  return 1 + getStarTier(rawStar).growthBonusPercent;
}

/**
 * Chuẩn hóa khóa hero (bỏ tiền tố "hero_", viết thường).
 * @param {string} heroId Mã tướng
 * @return {string} Khóa chuẩn hóa
 */
function stripHeroPrefix(heroId) {
  return String(heroId || "").trim().toLowerCase().replace(/^hero_/, "");
}

/**
 * Chuẩn hóa độ hiếm (chữ hoặc số 0..3) sang "R" | "SR" | "SSR" | "UR".
 * @param {*} rawRarity Giá trị Rarity từ HeroConfigs
 * @return {string} Chuỗi độ hiếm
 */
function normalizeRarityKey(rawRarity) {
  if (typeof rawRarity === "string") {
    const key = rawRarity.trim().toUpperCase();
    if (RARITY_BASE_SHARDS[key]) return key;
  }
  const idx = Number(rawRarity);
  if (Number.isFinite(idx)) {
    return RARITY_BY_INDEX[Math.floor(idx)] || "R";
  }
  return "R";
}

/**
 * Lấy số mảnh gốc theo cấu hình mảnh hoặc độ hiếm của Tướng.
 * @param {object|null} heroCfg Cấu hình HeroConfigs
 * @param {object|null} shardCfg Cấu hình ItemConfigs của mảnh
 * @return {number} Số mảnh gốc (30 / 50 / 100 / 150)
 */
function getBaseShardUnit(heroCfg, shardCfg) {
  const fromShard = shardCfg ? Number(shardCfg.RequiredShardsToSummon) : 0;
  if (Number.isFinite(fromShard) && fromShard > 0) {
    return Math.floor(fromShard);
  }
  const rarityKey = normalizeRarityKey(heroCfg && heroCfg.Rarity);
  return RARITY_BASE_SHARDS[rarityKey] || 30;
}

/**
 * Tính số mảnh cần để tăng lên bậc Sao kế tiếp.
 * @param {*} rawStar Số sao hiện tại
 * @param {object|null} heroCfg Cấu hình HeroConfigs
 * @param {object|null} shardCfg Cấu hình ItemConfigs của mảnh
 * @return {number} Số mảnh cần (0 nếu đã tối đa 5 sao)
 */
function getShardCostToNextStar(rawStar, heroCfg, shardCfg) {
  const star = clampStar(rawStar);
  if (star >= MAX_STAR) return 0;

  const tier = getStarTier(star);
  if (tier.shardStepMultiplier <= 0) return 0;

  const baseUnit = getBaseShardUnit(heroCfg, shardCfg);
  return Math.max(1, Math.round(baseUnit * tier.shardStepMultiplier));
}

/**
 * Tính số mảnh nhận được khi quay Gacha trùng Tướng (50% số mảnh cần để ghép).
 * @param {object|null} heroCfg Cấu hình HeroConfigs hoặc {Rarity}
 * @param {object|null} shardCfg Cấu hình ItemConfigs của mảnh
 * @return {number} Số mảnh quy đổi khi trùng (VD: R=15, SR=25, SSR=50, UR=75)
 */
function getDuplicateShardAmount(heroCfg, shardCfg) {
  const baseUnit = getBaseShardUnit(heroCfg, shardCfg);
  return Math.max(1, Math.floor(baseUnit * DUPLICATE_SHARD_RATIO));
}

module.exports = {
  MIN_STAR,
  MAX_STAR,
  DUPLICATE_SHARD_RATIO,
  STAR_TIERS,
  clampStar,
  getStarTier,
  getStarGrowthMultiplier,
  stripHeroPrefix,
  getBaseShardUnit,
  getShardCostToNextStar,
  getDuplicateShardAmount,
};
