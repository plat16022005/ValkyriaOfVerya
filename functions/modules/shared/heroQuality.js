/**
 * Cấu hình 6 bậc Phẩm chất (Quality Tier: 0 -> 5) cho Tướng.
 * PHẢI khớp 1:1 với Assets/Scripts/Model/HeroQualityConfig.cs ở Unity Client.
 */

const MAX_QUALITY = 5;
const QUALITY_CORE_ITEM_ID = "item_06";

const QUALITY_TIERS = [
  {
    quality: 0,
    displayName: "Thường",
    maxLevel: 20,
    statBonusPercent: 0,
    coreCostToNext: 1,
  },
  {
    quality: 1,
    displayName: "Lục",
    maxLevel: 40,
    statBonusPercent: 0.1,
    coreCostToNext: 2,
  },
  {
    quality: 2,
    displayName: "Lam",
    maxLevel: 60,
    statBonusPercent: 0.25,
    coreCostToNext: 4,
  },
  {
    quality: 3,
    displayName: "Tím",
    maxLevel: 80,
    statBonusPercent: 0.45,
    coreCostToNext: 6,
  },
  {
    quality: 4,
    displayName: "Vàng",
    maxLevel: 90,
    statBonusPercent: 0.7,
    coreCostToNext: 10,
  },
  {
    quality: 5,
    displayName: "Đỏ",
    maxLevel: 100,
    statBonusPercent: 1.0,
    coreCostToNext: 0,
  },
];

/**
 * Giới hạn giá trị phẩm chất hợp lệ trong [0, MAX_QUALITY].
 * @param {*} rawQuality Giá trị thô từ Firestore hoặc client
 * @return {number} Bậc phẩm chất từ 0 đến 5
 */
function clampQuality(rawQuality) {
  const n = Number(rawQuality);
  if (!Number.isFinite(n)) return 0;
  return Math.max(0, Math.min(MAX_QUALITY, Math.floor(n)));
}

/**
 * Lấy thông tin bậc phẩm chất theo cấp Quality.
 * @param {*} rawQuality Bậc phẩm chất
 * @return {object} Thông tin bậc phẩm chất
 */
function getQualityTier(rawQuality) {
  return QUALITY_TIERS[clampQuality(rawQuality)];
}

/**
 * Lấy giới hạn cấp độ tối đa tương ứng với phẩm chất hiện tại của Tướng.
 * @param {*} rawQuality Bậc phẩm chất
 * @return {number} Cấp tối đa được phép nâng
 */
function getMaxLevelForQuality(rawQuality) {
  return getQualityTier(rawQuality).maxLevel;
}

/**
 * Lấy số lượng Lõi thăng hoa (item_06) cần để nâng lên phẩm chất kế tiếp.
 * @param {*} rawQuality Bậc phẩm chất hiện tại
 * @return {number} Số lượng Lõi cần (0 nếu đã tối đa)
 */
function getCoreCostForNextQuality(rawQuality) {
  return getQualityTier(rawQuality).coreCostToNext;
}

/**
 * Lấy hệ số nhân chỉ số nền (HP, ATK, DEF) theo phẩm chất hiện tại.
 * @param {*} rawQuality Bậc phẩm chất
 * @return {number} Hệ số nhân (VD: 1.25 cho +25%)
 */
function getQualityStatMultiplier(rawQuality) {
  return 1 + getQualityTier(rawQuality).statBonusPercent;
}

module.exports = {
  MAX_QUALITY,
  QUALITY_CORE_ITEM_ID,
  QUALITY_TIERS,
  clampQuality,
  getQualityTier,
  getMaxLevelForQuality,
  getCoreCostForNextQuality,
  getQualityStatMultiplier,
};
