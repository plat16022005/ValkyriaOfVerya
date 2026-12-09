const admin = require("firebase-admin");
const {getQualityStatMultiplier} = require("./heroQuality");
const {
  clampStar,
  getStarTier,
  getStarGrowthMultiplier,
} = require("./heroStar");
const {
  emptyBonus,
  sumEquippedBonus,
} = require("./equipmentConfig");

/**
 * Công thức Lực chiến (CP) — PHẢI khớp với client
 * (HeroStatService.CreateRuntimeStats + PlayerDataManager.CalculateHeroCombatPower):
 * CP = HP*0.2 + ATK*5 + DEF*3 + SPD*15 + CritRate*25
 *      + max(0, CritDmg-100)*15 + Star*500 + SumSkillLv*200
 * HP/ATK/DEF = (Base + (Level-1) * Growth * hệ số Sao) * hệ số Phẩm chất
 *              * (1 + %Trang bị / 100) + chỉ số phẳng từ Trang bị.
 * Speed/CritRate/CritDamage cộng thẳng bonus từ bậc Sao và Trang bị.
 */
const FALLBACK_HERO_CP = 1000;
const HERO_CONFIG_TTL_MS = 5 * 60 * 1000;

let cachedHeroConfigMap = null;
let cachedHeroConfigAt = 0;

/**
 * Nạp và cache toàn bộ HeroConfigs trong RAM 5 phút để dùng chung cho tính Lực chiến và BXH.
 * @return {Promise<Map<string, object>>} Map tra cứu theo nhiều biến thể heroId
 */
async function getCachedHeroConfigMap() {
  const now = Date.now();
  if (cachedHeroConfigMap && now - cachedHeroConfigAt < HERO_CONFIG_TTL_MS) {
    return cachedHeroConfigMap;
  }

  const map = new Map();
  const snap = await admin.firestore().collection("HeroConfigs").get();
  snap.forEach((doc) => {
    const cfg = doc.data() || {};
    const keys = [
      doc.id,
      cfg.HeroId,
      cfg.heroId,
    ];
    for (let i = 0; i < keys.length; i++) {
      const k = String(keys[i] || "").trim();
      if (!k) continue;
      const lower = k.toLowerCase();
      const stripped = lower.replace(/^hero_/, "");
      if (!map.has(lower)) map.set(lower, cfg);
      if (stripped && !map.has(stripped)) map.set(stripped, cfg);
      if (stripped && !map.has(`hero_${stripped}`)) {
        map.set(`hero_${stripped}`, cfg);
      }
    }
  });

  cachedHeroConfigMap = map;
  cachedHeroConfigAt = now;
  return map;
}

/**
 * Tra cứu HeroConfig từ Map đã nạp sẵn.
 * @param {Map<string, object>} configMap Map HeroConfigs
 * @param {string} heroId Mã tướng
 * @return {object|null} Cấu hình tướng hoặc null
 */
function findHeroCfg(configMap, heroId) {
  if (!configMap || !heroId) return null;
  const lower = String(heroId).trim().toLowerCase();
  if (configMap.has(lower)) return configMap.get(lower);
  const stripped = lower.replace(/^hero_/, "");
  if (configMap.has(stripped)) return configMap.get(stripped);
  if (configMap.has(`hero_${stripped}`)) return configMap.get(`hero_${stripped}`);
  return null;
}

/**
 * Tra cứu cấu hình tướng từ RAM cache HeroConfigs (0 read khi còn TTL).
 * @param {string} heroId Mã tướng
 * @return {Promise<object|null>} Dữ liệu cấu hình hoặc null
 */
async function loadHeroConfig(heroId) {
  if (!heroId) return null;
  const configMap = await getCachedHeroConfigMap();
  return findHeroCfg(configMap, heroId);
}

/**
 * Tính CP của một tướng từ dữ liệu sở hữu thật (Firestore) + cấu hình gốc.
 * @param {object} hero Dữ liệu tướng trong UserData/Heroes
 * @param {object|null} cfg Cấu hình HeroConfigs
 * @param {object=} equipBonus Tổng chỉ số cộng thêm từ trang bị
 * @return {number} Lực chiến (làm tròn)
 */
function computeHeroCombatPower(hero, cfg, equipBonus) {
  if (!cfg) return FALLBACK_HERO_CP;

  const eb = equipBonus || emptyBonus();
  const num = (v, d) => {
    const n = Number(v);
    return Number.isFinite(n) ? n : d;
  };

  const level = Math.max(1, Math.floor(num(hero.Level, 1)));
  const star = clampStar(hero.Star);
  const starTier = getStarTier(star);
  const growthMult = getStarGrowthMultiplier(star);
  const qualityMult = getQualityStatMultiplier(hero.Quality);
  const offset = level - 1;

  const scaledHp = (num(cfg.BaseHp, 1000) +
    offset * num(cfg.HpGrowthPerLevel, 100) * growthMult) * qualityMult;
  const scaledAtk = (num(cfg.BaseAtk, 100) +
    offset * num(cfg.AtkGrowthPerLevel, 10) * growthMult) * qualityMult;
  const scaledDef = (num(cfg.BaseDef, 50) +
    offset * num(cfg.DefGrowthPerLevel, 5) * growthMult) * qualityMult;

  const hp = Math.max(1,
      scaledHp * (1 + num(eb.hpPct, 0) / 100) + eb.hp);
  const atk = Math.max(0,
      scaledAtk * (1 + num(eb.atkPct, 0) / 100) + eb.atk);
  const def = Math.max(0,
      scaledDef * (1 + num(eb.defPct, 0) / 100) + eb.def);
  const spd = Math.max(1, num(cfg.BaseSpeed, 100) + starTier.bonusSpeed +
    eb.speed);
  const critRate = Math.max(0, Math.min(100,
      num(cfg.BaseCritRate, 5) + starTier.bonusCritRate + eb.critRate));
  const critDmg = Math.max(100,
      num(cfg.BaseCritDamage, 150) + starTier.bonusCritDamage +
      eb.critDamage);

  let skillSum = 0;
  if (Array.isArray(hero.SkillLvs)) {
    for (const lv of hero.SkillLvs) skillSum += num(lv, 0);
  }

  const base = (hp * 0.2) + (atk * 5) + (def * 3) + (spd * 15) +
    (critRate * 25) + (Math.max(0, critDmg - 100) * 15);

  return Math.round(base + star * 500 + skillSum * 200);
}

/**
 * Đọc danh sách ID Tướng thuộc đội hình đang xuất chiến.
 * @param {object} formationData Nội dung document UserData/Formation
 * @return {string[]} Danh sách heroId đang trong đội hình active
 */
function extractActiveHeroIds(formationData) {
  const formation = formationData || {};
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
 * Tính tổng CP của đội hình dựa trên dữ liệu server (gồm cả trang bị).
 * @param {string[]} heroIds Danh sách heroId trong đội
 * @param {object} heroesData Nội dung document UserData/Heroes
 * @param {object=} equipmentsData Nội dung document UserData/Equipments
 * @return {Promise<number>} Tổng lực chiến
 */
async function computeTeamCombatPower(heroIds, heroesData, equipmentsData) {
  const equipments = equipmentsData || {};
  const configMap = await getCachedHeroConfigMap();

  let total = 0;
  for (const heroId of heroIds) {
    const hero = heroesData[heroId] || {};
    const cfg = findHeroCfg(configMap, heroId);
    const bonus = sumEquippedBonus(hero, equipments);
    total += computeHeroCombatPower(hero, cfg, bonus);
  }
  return total;
}

module.exports = {
  computeHeroCombatPower,
  computeTeamCombatPower,
  extractActiveHeroIds,
  loadHeroConfig,
  getCachedHeroConfigMap,
  findHeroCfg,
};
