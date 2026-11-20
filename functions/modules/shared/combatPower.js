const admin = require("firebase-admin");
const {getQualityStatMultiplier} = require("./heroQuality");
const {
  clampStar,
  getStarTier,
  getStarGrowthMultiplier,
} = require("./heroStar");

/**
 * Công thức Lực chiến (CP) — PHẢI khớp với client
 * (HeroStatService.CreateRuntimeStats + PlayerDataManager.CalculateHeroCombatPower):
 * CP = HP*0.2 + ATK*5 + DEF*3 + SPD*15 + CritRate*25
 *      + max(0, CritDmg-100)*15 + Star*500 + SumSkillLv*200
 * HP/ATK/DEF = (Base + (Level-1) * Growth * hệ số Sao) * hệ số Phẩm chất.
 * Speed/CritRate/CritDamage cộng thẳng bonus từ bậc Sao.
 */
const FALLBACK_HERO_CP = 1000;

/**
 * Tra cứu cấu hình tướng trên Database default (HeroConfigs).
 * Thử docId nguyên bản, sau đó thử bỏ/đắp tiền tố "hero_".
 * @param {string} heroId Mã tướng
 * @return {Promise<object|null>} Dữ liệu cấu hình hoặc null
 */
async function loadHeroConfig(heroId) {
  const col = admin.firestore().collection("HeroConfigs");
  const stripped = heroId.replace(/^hero_/, "");
  const candidates = [heroId, stripped, `hero_${stripped}`];
  const tried = new Set();

  for (const id of candidates) {
    if (!id || tried.has(id)) continue;
    tried.add(id);
    const snap = await col.doc(id).get();
    if (snap.exists) return snap.data();
  }
  return null;
}

/**
 * Tính CP của một tướng từ dữ liệu sở hữu thật (Firestore) + cấu hình gốc.
 * @param {object} hero Dữ liệu tướng trong UserData/Heroes
 * @param {object|null} cfg Cấu hình HeroConfigs
 * @return {number} Lực chiến (làm tròn)
 */
function computeHeroCombatPower(hero, cfg) {
  if (!cfg) return FALLBACK_HERO_CP;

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

  const hp = (num(cfg.BaseHp, 1000) +
    offset * num(cfg.HpGrowthPerLevel, 100) * growthMult) * qualityMult;
  const atk = (num(cfg.BaseAtk, 100) +
    offset * num(cfg.AtkGrowthPerLevel, 10) * growthMult) * qualityMult;
  const def = (num(cfg.BaseDef, 50) +
    offset * num(cfg.DefGrowthPerLevel, 5) * growthMult) * qualityMult;
  const spd = num(cfg.BaseSpeed, 100) + starTier.bonusSpeed;
  const critRate = num(cfg.BaseCritRate, 5) + starTier.bonusCritRate;
  const critDmg = num(cfg.BaseCritDamage, 150) + starTier.bonusCritDamage;

  let skillSum = 0;
  if (Array.isArray(hero.SkillLvs)) {
    for (const lv of hero.SkillLvs) skillSum += num(lv, 0);
  }

  const base = (hp * 0.2) + (atk * 5) + (def * 3) + (spd * 15) +
    (critRate * 25) + (Math.max(0, critDmg - 100) * 15);

  return Math.round(base + star * 500 + skillSum * 200);
}

/**
 * Tính tổng CP của đội hình dựa trên dữ liệu server.
 * @param {string[]} heroIds Danh sách heroId trong đội
 * @param {object} heroesData Nội dung document UserData/Heroes
 * @return {Promise<number>} Tổng lực chiến
 */
async function computeTeamCombatPower(heroIds, heroesData) {
  let total = 0;
  for (const heroId of heroIds) {
    const hero = heroesData[heroId] || {};
    const cfg = await loadHeroConfig(heroId);
    total += computeHeroCombatPower(hero, cfg);
  }
  return total;
}

module.exports = {
  computeHeroCombatPower,
  computeTeamCombatPower,
  loadHeroConfig,
};
