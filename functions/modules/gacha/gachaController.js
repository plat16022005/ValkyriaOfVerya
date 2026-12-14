const crypto = require("crypto");
const {HttpsError} = require("firebase-functions/v2/https");
const {onCallSecure} = require("../shared/secureCall");
const logger = require("firebase-functions/logger");
const admin = require("firebase-admin");
const {getFirestore, FieldValue} = require("firebase-admin/firestore");
const {assertValidServerId} = require("../shared/serverGuard");
const {getDuplicateShardAmount} = require("../shared/heroStar");
const {recordPlayerActivityInTx} = require("../shared/playerLogger");
const {trackGameplayEvent} = require("../analytics/analyticsTracker");
const {
  syncPlayerLeaderboardSummary,
} = require("../leaderboard/leaderboardSync");

const TIER_ORDER = ["UR", "SSR", "SR", "R"];
const HIGH_TIERS = ["UR", "SSR"];
const DEFAULT_ITEM_STANDARD_TICKET = "item_04";
const DEFAULT_ITEM_PREMIUM_TICKET = "item_05";

// Xác suất mặc định: 60% ra Mảnh tướng, 40% ra Tướng hoàn chỉnh
const DEFAULT_SHARD_DROP_PROBABILITY = 0.60;

// Phân bổ tỷ lệ phẩm chất bên trong 60% nhánh Mảnh tướng (R: 70%, SR: 25%, SSR: 5%, UR: 1% nếu có trong Pool)
// Tương ứng xác suất tổng thể: Mảnh R = 42%, Mảnh SR = 15%, Mảnh SSR = 3% (Tổng = 60%)
const DEFAULT_SHARD_RARITY_WEIGHTS = {
  UR: 0.01,
  SSR: 0.05,
  SR: 0.25,
  R: 0.70,
};

// Số lượng mảnh nhận được khi quay trúng trực tiếp Mảnh tướng theo từng phẩm chất
const DEFAULT_DIRECT_SHARD_AMOUNTS = {
  R: 5,
  SR: 5,
  SSR: 5,
  UR: 5,
};

/**
 * Lấy Firestore instance theo Server ID Sharding.
 * @param {string} serverId Mã server shard (VD: "server-1").
 * @return {FirebaseFirestore.Firestore} Instance Firestore đích.
 */
function getShardDb(serverId) {
  const defaultDb = admin.firestore();
  return (!serverId || serverId === "(default)") ?
    defaultDb : getFirestore(serverId);
}

/**
 * Sinh số thực ngẫu nhiên chuẩn mật mã trong khoảng [0, 1).
 * @return {number} Giá trị trong [0, 1).
 */
function cryptoRandom() {
  return crypto.randomInt(0, 1000000) / 1000000;
}

/**
 * Chuẩn hóa khóa HeroId (bỏ tiền tố "hero_", viết thường) để so sánh an toàn.
 * @param {string} heroId Mã tướng thô.
 * @return {string} Khóa chuẩn hóa.
 */
function normalizeHeroKey(heroId) {
  if (!heroId) return "";
  const clean = String(heroId).trim().toLowerCase();
  return clean.indexOf("hero_") === 0 ? clean.substring(5) : clean;
}

/**
 * Đảm bảo HeroId lưu kho luôn có tiền tố "hero_" nhất quán nếu chưa có.
 * @param {string} heroId Mã tướng thô.
 * @return {string} HeroId chuẩn hóa.
 */
function toCanonicalHeroId(heroId) {
  const clean = String(heroId || "").trim();
  if (!clean) return "";
  return clean.toLowerCase().indexOf("hero_") === 0 ?
    clean : `hero_${clean.toLowerCase()}`;
}

/**
 * Tìm field trong object không phân biệt chữ hoa/thường.
 * @param {Object} obj Đối tượng nguồn.
 * @param {string} targetKey Khóa cần tìm.
 * @return {*} Giá trị tìm thấy hoặc undefined.
 */
function getIgnoreCase(obj, targetKey) {
  if (!obj || !targetKey) return undefined;
  if (obj[targetKey] !== undefined) return obj[targetKey];

  const lowerTarget = targetKey.toLowerCase();
  const keys = Object.keys(obj);
  for (let i = 0; i < keys.length; i++) {
    if (keys[i].toLowerCase() === lowerTarget) {
      return obj[keys[i]];
    }
  }
  return undefined;
}

/**
 * Kiểm tra thời gian hiện tại có nằm trong khoảng [startIso, endIso] hay không.
 * @param {string|null|undefined} startIso Mốc bắt đầu ISO-8601 UTC.
 * @param {string|null|undefined} endIso Mốc kết thúc ISO-8601 UTC.
 * @param {number} nowMs Epoch milliseconds hiện tại.
 * @return {boolean} True nếu hợp lệ.
 */
function isWithinUtcRange(startIso, endIso, nowMs) {
  if (startIso) {
    const startMs = Date.parse(String(startIso));
    if (!Number.isNaN(startMs) && nowMs < startMs) {
      return false;
    }
  }
  if (endIso) {
    const endMs = Date.parse(String(endIso));
    if (!Number.isNaN(endMs) && nowMs > endMs) {
      return false;
    }
  }
  return true;
}

/**
 * Chọn Season Gacha đang hoạt động tốt nhất trên Master "(default)" nếu client không truyền seasonId.
 * @param {FirebaseFirestore.Firestore} defaultDb Firestore default.
 * @param {string} requestedSeasonId SeasonId yêu cầu (tùy chọn).
 * @param {number} nowMs Thời điểm hiện tại (UTC ms).
 * @return {Promise<Object>} Document data của Season kèm SeasonId.
 */
async function resolveActiveSeasonDoc(defaultDb, requestedSeasonId, nowMs) {
  if (requestedSeasonId) {
    const snap = await defaultDb
        .collection("GachaBanners")
        .doc(requestedSeasonId)
        .get();
    if (!snap.exists) {
      throw new HttpsError(
          "not-found",
          `Không tìm thấy mùa Banner '${requestedSeasonId}'.`,
      );
    }
    const season = snap.data() || {};
    if (!season.SeasonId) season.SeasonId = snap.id;
    return season;
  }

  const querySnap = await defaultDb
      .collection("GachaBanners")
      .where("IsActive", "==", true)
      .get();

  const candidates = [];
  querySnap.forEach((doc) => {
    const data = doc.data() || {};
    if (!data.SeasonId) data.SeasonId = doc.id;
    if (data.IsActive) {
      candidates.push(data);
    }
  });

  if (candidates.length === 0) {
    throw new HttpsError(
        "failed-precondition",
        "Hiện không có mùa Banner Gacha nào đang hoạt động.",
    );
  }

  candidates.sort((a, b) => {
    const aOk = isWithinUtcRange(a.StartTime, a.EndTime, nowMs) ? 1 : 0;
    const bOk = isWithinUtcRange(b.StartTime, b.EndTime, nowMs) ? 1 : 0;
    if (aOk !== bOk) return bOk - aOk;

    const verDiff = (Number(b.Version) || 0) - (Number(a.Version) || 0);
    if (verDiff !== 0) return verDiff;

    return String(b.LastUpdated || "").localeCompare(String(a.LastUpdated || ""));
  });

  return candidates[0];
}

/**
 * Chuẩn hóa Pool theo 4 bậc UR / SSR / SR / R.
 * @param {Object} rawPool Map Pool từ Banner config.
 * @return {Object} Map Pool đã lọc các entry hợp lệ.
 */
function sanitizeBannerPool(rawPool) {
  const result = {UR: [], SSR: [], SR: [], R: []};
  if (!rawPool) return result;

  for (let i = 0; i < TIER_ORDER.length; i++) {
    const tier = TIER_ORDER[i];
    const entries = getIgnoreCase(rawPool, tier);
    if (!Array.isArray(entries)) continue;

    for (let j = 0; j < entries.length; j++) {
      const entry = entries[j];
      if (!entry) continue;
      const heroId = String(getIgnoreCase(entry, "HeroId") || "").trim();
      if (!heroId) continue;
      const weight = Math.max(0, Number(getIgnoreCase(entry, "Weight")) || 0);
      result[tier].push({HeroId: heroId, Weight: weight});
    }
  }

  return result;
}

/**
 * Chọn ngẫu nhiên có trọng số một Hero entry từ mảng Pool.
 * @param {Array<Object>} entries Danh sách {HeroId, Weight}.
 * @return {Object} Entry được chọn.
 */
function pickWeightedEntry(entries) {
  if (!entries || entries.length === 0) return null;
  if (entries.length === 1) return entries[0];

  let totalWeight = 0;
  for (let i = 0; i < entries.length; i++) {
    totalWeight += Math.max(0, entries[i].Weight || 0);
  }

  if (totalWeight <= 0) {
    const idx = crypto.randomInt(0, entries.length);
    return entries[idx];
  }

  const target = cryptoRandom() * totalWeight;
  let running = 0;
  for (let i = 0; i < entries.length; i++) {
    running += Math.max(0, entries[i].Weight || 0);
    if (target < running) {
      return entries[i];
    }
  }
  return entries[entries.length - 1];
}

/**
 * Chuẩn hóa tỷ lệ cơ bản chỉ giữ lại các bậc có Pool khác rỗng và tổng bằng 1.0.
 * @param {Object} rawRates Map RarityRates từ Banner config.
 * @param {Object} pool Pool đã chuẩn hóa.
 * @return {Object} Tỷ lệ cơ bản theo UR/SSR/SR/R.
 */
function buildNormalizedRates(rawRates, pool) {
  const rates = {UR: 0, SSR: 0, SR: 0, R: 0};
  let sum = 0;

  for (let i = 0; i < TIER_ORDER.length; i++) {
    const tier = TIER_ORDER[i];
    if (!pool[tier] || pool[tier].length === 0) continue;

    const val = Math.max(0, Number(getIgnoreCase(rawRates, tier)) || 0);
    rates[tier] = val;
    sum += val;
  }

  if (sum <= 0) {
    const activeTiers = TIER_ORDER.filter((t) => pool[t] && pool[t].length > 0);
    if (activeTiers.length === 0) return rates;
    const equalShare = 1 / activeTiers.length;
    for (let i = 0; i < activeTiers.length; i++) {
      rates[activeTiers[i]] = equalShare;
    }
    return rates;
  }

  for (let i = 0; i < TIER_ORDER.length; i++) {
    rates[TIER_ORDER[i]] /= sum;
  }
  return rates;
}

/**
 * Chuẩn hóa tỷ lệ rơi Mảnh tướng theo từng bậc hiếm (R / SR / SSR / UR) bên trong nhánh 60% Mảnh tướng.
 * Nếu Banner không cấu hình ShardRarityRates riêng, sử dụng DEFAULT_SHARD_RARITY_WEIGHTS (R: 70%, SR: 25%, SSR: 5%).
 * @param {Object|null} rawShardRates Map ShardRarityRates từ Banner config (tùy chọn).
 * @param {Object} pool Pool tướng đã chuẩn hóa của Banner.
 * @return {Object} Tỷ lệ mảnh đã chuẩn hóa (tổng bằng 1.0 trên các bậc có trong Pool).
 */
function buildNormalizedShardRates(rawShardRates, pool) {
  const sourceRates = (rawShardRates && typeof rawShardRates === "object" &&
    Object.keys(rawShardRates).length > 0) ?
    rawShardRates : DEFAULT_SHARD_RARITY_WEIGHTS;
  return buildNormalizedRates(sourceRates, pool);
}

/**
 * Quay chọn phẩm chất của Mảnh tướng khi lượt quay rơi vào nhánh 60% Mảnh tướng.
 * @param {Object} shardRates Tỷ lệ mảnh đã chuẩn hóa theo bậc hiếm.
 * @param {Object} pool Pool theo 4 bậc.
 * @return {string} Bậc mảnh trúng thưởng ("R"|"SR"|"SSR"|"UR").
 */
function rollShardTier(shardRates, pool) {
  const draw = cryptoRandom();
  let rolledTier = "R";
  let cumulative = 0;

  for (let i = 0; i < TIER_ORDER.length; i++) {
    const tier = TIER_ORDER[i];
    if (!pool[tier] || pool[tier].length === 0) continue;
    cumulative += shardRates[tier] || 0;
    rolledTier = tier;
    if (draw < cumulative) break;
  }

  return rolledTier;
}

/**
 * Xác định số lượng mảnh nhận được khi quay trúng trực tiếp Mảnh tướng.
 * @param {string} tier Bậc hiếm của mảnh ("R"|"SR"|"SSR"|"UR").
 * @param {Object|null} customAmounts Map ShardDropAmounts trên Banner (tùy chọn).
 * @return {number} Số lượng mảnh nhận được (>= 1).
 */
function resolveDirectShardDropAmount(tier, customAmounts) {
  if (customAmounts && typeof customAmounts === "object") {
    const customVal = Math.floor(Number(getIgnoreCase(customAmounts, tier)) || 0);
    if (customVal > 0) return customVal;
  }
  return DEFAULT_DIRECT_SHARD_AMOUNTS[tier] || 5;
}

/**
 * Xác định phẩm chất cho 1 lượt quay dựa trên Hard Pity, Soft Pity và Guaranteed SR+.
 * @param {Object} baseRates Tỷ lệ cơ bản đã chuẩn hóa.
 * @param {Object} pool Pool theo 4 bậc.
 * @param {Object} pityCfg Cấu hình bảo hiểm banner.
 * @param {number} nextSsrPity Lượt tích lũy SSR/UR hiện tại (>= 1).
 * @param {number} nextSrPity Lượt tích lũy SR+ hiện tại (>= 1).
 * @return {string} Bậc trúng thưởng ("UR"|"SSR"|"SR"|"R").
 */
function rollTierWithPity(baseRates, pool, pityCfg, nextSsrPity, nextSrPity) {
  const availableHigh = HIGH_TIERS.filter(
      (t) => pool[t].length > 0 && (baseRates[t] > 0 || (t === "SSR" && pool.UR.length === 0)),
  );
  const softPityStart = Math.max(0, Math.floor(Number(pityCfg.SoftPityStart) || 0));
  const softPityStep = Math.max(0, Number(pityCfg.SoftPityStepRate) || 0);
  const hardPityCount = Math.max(0, Math.floor(Number(pityCfg.HardPityCount) || 0));
  const guaranteedSrEvery = Math.max(0, Math.floor(Number(pityCfg.GuaranteedSrEvery) || 0));

  const chooseHighTier = () => {
    if (availableHigh.length === 1) return availableHigh[0];
    const urRate = baseRates.UR || 0;
    const ssrRate = baseRates.SSR || 0;
    const highTotal = urRate + ssrRate;
    if (highTotal <= 0) return pool.SSR.length > 0 ? "SSR" : "UR";
    return cryptoRandom() < (urRate / highTotal) ? "UR" : "SSR";
  };

  // 1. Hard Pity SSR/UR
  if (hardPityCount > 0 && nextSsrPity >= hardPityCount && availableHigh.length > 0) {
    return chooseHighTier();
  }

  // 2. Soft Pity SSR/UR cộng dồn tỷ lệ
  const rates = {
    UR: baseRates.UR,
    SSR: baseRates.SSR,
    SR: baseRates.SR,
    R: baseRates.R,
  };

  if (softPityStart > 0 && softPityStep > 0 && nextSsrPity >= softPityStart && availableHigh.length > 0) {
    const baseHighSum = rates.UR + rates.SSR;
    const extraHigh = Math.min(Math.max(0, 1 - baseHighSum), (nextSsrPity - softPityStart + 1) * softPityStep);

    if (extraHigh > 0) {
      if (baseHighSum > 0) {
        rates.UR += extraHigh * (rates.UR / baseHighSum);
        rates.SSR += extraHigh * (rates.SSR / baseHighSum);
      } else {
        rates[availableHigh[0]] += extraHigh;
      }

      let toDeduct = extraHigh;
      const fromR = Math.min(rates.R, toDeduct);
      rates.R -= fromR;
      toDeduct -= fromR;

      if (toDeduct > 0) {
        const fromSR = Math.min(rates.SR, toDeduct);
        rates.SR -= fromSR;
      }
    }
  }

  // 3. Quay theo tỷ lệ tích lũy
  const draw = cryptoRandom();
  let rolledTier = "R";
  let cumulative = 0;

  for (let i = 0; i < TIER_ORDER.length; i++) {
    const tier = TIER_ORDER[i];
    if (pool[tier].length === 0) continue;
    cumulative += rates[tier];
    rolledTier = tier;
    if (draw < cumulative) break;
  }

  // 4. Bảo hiểm SR+ mỗi N lượt (GuaranteedSrEvery)
  if (rolledTier === "R" && guaranteedSrEvery > 0 && nextSrPity >= guaranteedSrEvery) {
    if (pool.SR.length > 0) return "SR";
    if (pool.SSR.length > 0) return "SSR";
    if (pool.UR.length > 0) return "UR";
  }

  return rolledTier;
}

/**
 * Chọn Tướng trong bậc đã quay, áp dụng bảo hiểm 50/50 Rate-Up nếu cấu hình bật.
 * @param {string} tier Bậc đã trúng.
 * @param {Array<Object>} tierPool Danh sách entry trong Pool[tier].
 * @param {Set<string>} rateUpSet Tập khóa chuẩn hóa RateUpHeroIds.
 * @param {Object} pityCfg Cấu hình Pity banner.
 * @param {Object} groupState Trạng thái Pity hiện tại của nhóm (được cập nhật trực tiếp).
 * @return {Object} {heroEntry, isRateUp}.
 */
function pickHeroFromTier(tier, tierPool, rateUpSet, pityCfg, groupState) {
  const isHighTier = tier === "UR" || tier === "SSR";
  const rateUpEntries = tierPool.filter((e) => rateUpSet.has(normalizeHeroKey(e.HeroId)));
  const offBannerEntries = tierPool.filter((e) => !rateUpSet.has(normalizeHeroKey(e.HeroId)));

  if (!isHighTier || rateUpEntries.length === 0) {
    const picked = pickWeightedEntry(tierPool);
    return {
      heroEntry: picked,
      isRateUp: picked ? rateUpSet.has(normalizeHeroKey(picked.HeroId)) : false,
    };
  }

  const enableGuarantee = Boolean(pityCfg.EnableRateUpGuarantee);
  const winChance = pityCfg.RateUpWinChance !== undefined ?
    Math.min(1, Math.max(0, Number(pityCfg.RateUpWinChance) || 0)) : 0.5;

  // Khi bảo hiểm chắc chắn trúng Rate-Up đang kích hoạt
  if (enableGuarantee && groupState.GuaranteedRateUp) {
    groupState.GuaranteedRateUp = false;
    return {
      heroEntry: pickWeightedEntry(rateUpEntries),
      isRateUp: true,
    };
  }

  // Nếu không có Pool lệch banner hoặc tắt bảo hiểm lẫn winChance = 0 -> quay trọng số thuần
  if (offBannerEntries.length === 0) {
    if (enableGuarantee) groupState.GuaranteedRateUp = false;
    return {
      heroEntry: pickWeightedEntry(rateUpEntries),
      isRateUp: true,
    };
  }

  if (!enableGuarantee && winChance <= 0) {
    const picked = pickWeightedEntry(tierPool);
    return {
      heroEntry: picked,
      isRateUp: picked ? rateUpSet.has(normalizeHeroKey(picked.HeroId)) : false,
    };
  }

  const wonRateUp = cryptoRandom() < winChance;
  if (wonRateUp) {
    if (enableGuarantee) groupState.GuaranteedRateUp = false;
    return {
      heroEntry: pickWeightedEntry(rateUpEntries),
      isRateUp: true,
    };
  }

  if (enableGuarantee) groupState.GuaranteedRateUp = true;
  return {
    heroEntry: pickWeightedEntry(offBannerEntries),
    isRateUp: false,
  };
}

/**
 * Xác định TicketItemId mặc định của Banner nếu Admin bỏ trống Cost.TicketItemId.
 * @param {Object} banner Config banner.
 * @return {string} Mã item vé.
 */
function resolveBannerTicketItemId(banner) {
  const cost = (banner && banner.Cost) || {};
  if (cost.TicketItemId && String(cost.TicketItemId).trim()) {
    return String(cost.TicketItemId).trim();
  }
  const bType = String((banner && banner.BannerType) || "").toLowerCase();
  if (bType.indexOf("standard") >= 0) {
    return DEFAULT_ITEM_STANDARD_TICKET;
  }
  return DEFAULT_ITEM_PREMIUM_TICKET;
}

/**
 * Thực hiện Transaction quay Gacha hoàn toàn Server-Authoritative (Zero-Trust Client).
 * Input: { serverId, seasonId, bannerId, rollCount }
 */
exports.rollHeroGacha = onCallSecure("rollHeroGacha", async (request) => {
  const callerUid = request.auth ? request.auth.uid : null;
  if (!callerUid) {
    throw new HttpsError(
        "unauthenticated",
        "Bạn cần đăng nhập tài khoản trước khi quay Gacha!",
    );
  }

  const data = request.data || {};
  const serverId = String(data.serverId || "server-1").trim() || "server-1";
  await assertValidServerId(serverId);
  const requestedSeasonId = String(data.seasonId || "").trim();
  const bannerId = String(data.bannerId || "").trim();
  const rollCount = Math.floor(Number(data.rollCount) || 1);

  if (!bannerId) {
    throw new HttpsError("invalid-argument", "Thiếu mã Banner (bannerId).");
  }
  if (rollCount <= 0) {
    throw new HttpsError("invalid-argument", "Số lượt quay không hợp lệ.");
  }

  const nowMs = Date.now();
  const nowIso = new Date(nowMs).toISOString();
  const defaultDb = admin.firestore();
  const shardDb = getShardDb(serverId);

  try {
    // 1. Đọc cấu hình Mùa & Banner trên Master DB "(default)"
    const season = await resolveActiveSeasonDoc(defaultDb, requestedSeasonId, nowMs);
    if (!season.IsActive) {
      throw new HttpsError("failed-precondition", "Mùa Banner Gacha này đã kết thúc hoặc tạm đóng.");
    }
    if (!isWithinUtcRange(season.StartTime, season.EndTime, nowMs)) {
      throw new HttpsError("failed-precondition", "Mùa Banner Gacha hiện chưa nằm trong thời gian mở.");
    }

    const bannersMap = season.Banners || {};
    const banner = bannersMap[bannerId] || getIgnoreCase(bannersMap, bannerId);
    if (!banner) {
      throw new HttpsError("not-found", `Banner '${bannerId}' không tồn tại trong mùa '${season.SeasonId}'.`);
    }
    if (!banner.IsActive) {
      throw new HttpsError("failed-precondition", `Banner '${banner.Title || bannerId}' hiện đã tạm ngưng.`);
    }
    if (!isWithinUtcRange(banner.StartTime, banner.EndTime, nowMs)) {
      throw new HttpsError("failed-precondition", `Banner '${banner.Title || bannerId}' hiện ngoài khung giờ mở quay.`);
    }

    const costCfg = banner.Cost || {};
    const allowedMultiCount = Math.max(1, Math.floor(Number(costCfg.MultiRollCount) || 10));
    if (rollCount !== 1 && rollCount !== allowedMultiCount) {
      throw new HttpsError(
          "invalid-argument",
          `Banner chỉ hỗ trợ quay x1 hoặc x${allowedMultiCount}.`,
      );
    }

    const pool = sanitizeBannerPool(banner.Pool);
    const totalPoolEntries = TIER_ORDER.reduce((acc, t) => acc + pool[t].length, 0);
    if (totalPoolEntries === 0) {
      throw new HttpsError("failed-precondition", "Banner chưa có danh sách Tướng hợp lệ trong Pool.");
    }

    const baseRates = buildNormalizedRates(banner.RarityRates || {}, pool);
    const shardRates = buildNormalizedShardRates(banner.ShardRarityRates || null, pool);
    const rawShardProb = banner.ShardDropRate !== undefined ?
      Number(banner.ShardDropRate) : DEFAULT_SHARD_DROP_PROBABILITY;
    const shardDropProbability = Number.isFinite(rawShardProb) ?
      Math.min(1, Math.max(0, rawShardProb)) : DEFAULT_SHARD_DROP_PROBABILITY;
    const shardDropAmountsCfg = banner.ShardDropAmounts || null;

    const pityCfg = banner.Pity || {};
    const sharedPityGroup = String(pityCfg.SharedPityGroup || bannerId).trim() || bannerId;
    const maxTotalRolls = Math.max(0, Math.floor(Number(banner.MaxTotalRolls) || 0));

    const ticketItemId = resolveBannerTicketItemId(banner);
    let ticketPerRoll = costCfg.TicketPerRoll !== undefined ?
      Math.max(0, Math.floor(Number(costCfg.TicketPerRoll) || 0)) : 1;
    const gemCostPerRoll = Math.max(0, Math.floor(Number(costCfg.GemCostPerRoll) || 0));
    if (costCfg.TicketPerRoll === undefined && gemCostPerRoll <= 0) {
      ticketPerRoll = 1;
    }

    const allowGemFallback = Boolean(costCfg.AllowGemFallback);
    const totalTicketsNeeded = ticketPerRoll * rollCount;
    const totalGemsNeeded = gemCostPerRoll * rollCount;

    const rateUpList = Array.isArray(banner.RateUpHeroIds) ? banner.RateUpHeroIds : [];
    const rateUpSet = new Set(rateUpList.map((id) => normalizeHeroKey(id)).filter(Boolean));
    const dupConfig = banner.DuplicateConversion || {};

    // Tra trước danh sách Mảnh tướng (Type === 3) trên Master nếu có
    const shardItemByHeroKey = {};
    const shardConfigByHeroKey = {};
    try {
      const shardItemsSnap = await defaultDb
          .collection("ItemConfigs")
          .where("Type", "==", 3)
          .get();
      shardItemsSnap.forEach((doc) => {
        const itemData = doc.data() || {};
        const itemId = String(itemData.ItemId || doc.id || "").trim();
        const targetKey = normalizeHeroKey(itemData.TargetHeroId) ||
          normalizeHeroKey(itemId.replace(/^shard_/, ""));
        if (targetKey && itemId) {
          shardItemByHeroKey[targetKey] = itemId;
          shardConfigByHeroKey[targetKey] = itemData;
        }
      });
    } catch (shardQueryErr) {
      logger.warn(`[rollHeroGacha] Không truy vấn được ItemConfigs mảnh tướng: ${shardQueryErr.message}`);
    }

    // 2. Chạy Transaction trên Firestore Shard server-x
    const userDocRef = shardDb.collection("Users").doc(callerUid);
    const userDataCol = userDocRef.collection("UserData");
    const invRef = userDataCol.doc("Inventory");
    const walletRef = userDataCol.doc("Wallet");
    const heroesRef = userDataCol.doc("Heroes");
    const gachaStateRef = userDataCol.doc("GachaState");
    const progressRef = userDataCol.doc("Progress");
    const historyRef = userDocRef.collection("GachaHistory").doc();

    const txResult = await shardDb.runTransaction(async (transaction) => {
      const [
        invSnap,
        walletSnap,
        heroesSnap,
        gachaStateSnap,
        progressSnap,
      ] = await Promise.all([
        transaction.get(invRef),
        transaction.get(walletRef),
        transaction.get(heroesRef),
        transaction.get(gachaStateRef),
        transaction.get(progressRef),
      ]);

      const rawInv = invSnap.exists ? (invSnap.data() || {}) : {};
      const workingInv = {};
      Object.keys(rawInv).forEach((k) => {
        const qty = Math.floor(Number(rawInv[k]) || 0);
        if (qty > 0) workingInv[k] = qty;
      });

      const walletData = walletSnap.exists ? (walletSnap.data() || {}) : {};
      const initialGems = Math.max(0, Math.floor(Number(walletData.Gems) || 0));
      let currentGems = initialGems;

      const heroesData = heroesSnap.exists ? (heroesSnap.data() || {}) : {};
      const ownedHeroSet = new Set();
      Object.keys(heroesData).forEach((k) => {
        if (heroesData[k]) ownedHeroSet.add(normalizeHeroKey(k));
      });

      const gachaStateData = gachaStateSnap.exists ? (gachaStateSnap.data() || {}) : {};
      const pityByGroup = Object.assign({}, gachaStateData.PityByGroup || {});
      const prevGroup = pityByGroup[sharedPityGroup] || {};
      const groupState = {
        SsrPityCounter: Math.max(0, Math.floor(Number(prevGroup.SsrPityCounter) || 0)),
        SrPityCounter: Math.max(0, Math.floor(Number(prevGroup.SrPityCounter) || 0)),
        GuaranteedRateUp: Boolean(prevGroup.GuaranteedRateUp),
        TotalRolls: Math.max(0, Math.floor(Number(prevGroup.TotalRolls) || 0)),
        ClaimedMilestones: Array.isArray(prevGroup.ClaimedMilestones) ?
          [...prevGroup.ClaimedMilestones] : [],
        LastRollAt: nowIso,
      };

      const totalRollsByBanner = Object.assign({}, gachaStateData.TotalRollsByBanner || {});
      const currentBannerRolls = Math.max(0, Math.floor(Number(totalRollsByBanner[bannerId]) || 0));

      if (maxTotalRolls > 0 && currentBannerRolls + rollCount > maxTotalRolls) {
        throw new HttpsError(
            "failed-precondition",
            `Banner đã đạt giới hạn tối đa ${maxTotalRolls} lượt (đã quay ${currentBannerRolls}).`,
        );
      }

      // Kiểm tra & trừ chi phí (Vé trước, nếu thiếu và bật AllowGemFallback thì trừ Gems)
      let costType = "ticket";
      let costItemId = ticketItemId;
      let costAmount = totalTicketsNeeded;
      const ownedTickets = ticketItemId ? (workingInv[ticketItemId] || 0) : 0;
      const canUseTickets = Boolean(ticketItemId) && totalTicketsNeeded > 0;

      if (canUseTickets && ownedTickets >= totalTicketsNeeded) {
        workingInv[ticketItemId] = ownedTickets - totalTicketsNeeded;
      } else if ((!canUseTickets || allowGemFallback) && totalGemsNeeded > 0) {
        if (currentGems < totalGemsNeeded) {
          throw new HttpsError(
              "failed-precondition",
              `Không đủ vé (${ownedTickets}/${totalTicketsNeeded}) hoặc Đá Quý (${currentGems}/${totalGemsNeeded}) để quay.`,
          );
        }
        costType = "gems";
        costItemId = "gems";
        costAmount = totalGemsNeeded;
        currentGems -= totalGemsNeeded;
      } else if (canUseTickets) {
        throw new HttpsError(
            "failed-precondition",
            `Không đủ vật phẩm triệu hồi (Hiện có: ${ownedTickets}, cần: ${totalTicketsNeeded}).`,
        );
      } else {
        throw new HttpsError("failed-precondition", "Cấu hình chi phí Banner chưa hợp lệ.");
      }

      // 3. Quay từng lượt theo RNG (60% Mảnh tướng / 40% Tướng hoàn chỉnh) + Pity
      // Khi mở x10 (rollCount > 1), chắc chắn ra ít nhất 1 Tướng hoàn chỉnh nằm trong Pool SR
      const results = [];
      const newHeroesAdded = {};
      const hardPityCount = Math.max(0, Math.floor(Number(pityCfg.HardPityCount) || 0));
      const guaranteedSrEvery = Math.max(0, Math.floor(Number(pityCfg.GuaranteedSrEvery) || 0));
      const isMultiRoll = rollCount > 1;
      const hasSrPool = Array.isArray(pool.SR) && pool.SR.length > 0;
      let hasFullSrHeroInBatch = false;

      const progressData = progressSnap.exists ? (progressSnap.data() || {}) : {};
      const bannerTypeLower = String(banner.BannerType || "").trim().toLowerCase();
      const isTutorialGuaranteedAyu = (Boolean(data.isTutorialRoll) ||
        (groupState.TotalRolls === 0 && bannerTypeLower.indexOf("standard") >= 0)) &&
        rollCount === 1 &&
        !ownedHeroSet.has("ayu") &&
        !progressData.TutorialGachaAyuClaimed;
      const isTutorialGuaranteedYuki = (Boolean(data.isTutorialRoll) ||
        bannerTypeLower.indexOf("standard") >= 0) &&
        rollCount >= 10 &&
        !ownedHeroSet.has("yuki") &&
        !progressData.TutorialGachaYukiClaimed;

      for (let i = 0; i < rollCount; i++) {
        const nextSsrPity = groupState.SsrPityCounter + 1;
        const nextSrPity = groupState.SrPityCounter + 1;
        const isHardPityRoll = hardPityCount > 0 && nextSsrPity >= hardPityCount;

        // Kiểm tra điều kiện ép chắc chắn ra Tướng hoàn chỉnh thuộc Pool SR khi quay x10
        const nextRollWillBeHardPity = hardPityCount > 0 && (nextSsrPity + 1) >= hardPityCount;
        const isLastSlotForMultiSrGuarantee = isMultiRoll && hasSrPool && !hasFullSrHeroInBatch &&
          (i === rollCount - 1 || (i === rollCount - 2 && nextRollWillBeHardPity));
        const isSrPityRoll = guaranteedSrEvery > 0 && nextSrPity >= guaranteedSrEvery && hasSrPool;
        const forceSrPoolHero = !isHardPityRoll && isLastSlotForMultiSrGuarantee;

        const forceTutorialAyu = isTutorialGuaranteedAyu && i === 0;
        const forceTutorialYuki = isTutorialGuaranteedYuki && i === 0;

        // Quyết định nhánh phần thưởng: 60% ra Mảnh tướng, 40% ra Tướng
        // (Các lượt Hard Pity, SR Pity, lượt bảo hiểm Tướng SR của x10 hoặc lượt Tutorial luôn ra Tướng hoàn chỉnh)
        const isShardDrop = !forceTutorialAyu && !forceTutorialYuki &&
          !isHardPityRoll && !forceSrPoolHero && !isSrPityRoll &&
          (cryptoRandom() < shardDropProbability);

        let rolledTier = "R";
        let picked = null;
        let pulledHeroId = "";
        const pityCountAtRoll = nextSsrPity;

        if (forceTutorialAyu) {
          rolledTier = "R";
          pulledHeroId = "hero_ayu";
          picked = {
            heroEntry: {HeroId: "hero_ayu"},
            isRateUp: false,
          };
          groupState.SsrPityCounter = nextSsrPity;
          groupState.SrPityCounter = nextSrPity;
        } else if (forceTutorialYuki) {
          rolledTier = "SR";
          pulledHeroId = "hero_yuki";
          picked = {
            heroEntry: {HeroId: "hero_yuki"},
            isRateUp: false,
          };
          hasFullSrHeroInBatch = true;
          groupState.SsrPityCounter = nextSsrPity;
          groupState.SrPityCounter = 0;
        } else if (isShardDrop) {
          // Nhánh 60%: Quay bậc hiếm của Mảnh tướng (R / SR / SSR có tỷ lệ riêng biệt)
          rolledTier = rollShardTier(shardRates, pool);
          const tierPool = pool[rolledTier] || [];
          const pickedEntry = pickWeightedEntry(tierPool);
          pulledHeroId = pickedEntry ? pickedEntry.HeroId : "";
          picked = {
            heroEntry: pickedEntry,
            isRateUp: pickedEntry ? rateUpSet.has(normalizeHeroKey(pickedEntry.HeroId)) : false,
          };

          // Lượt ra Mảnh tướng vẫn tích lũy bộ đếm Pity Tướng để không làm mất bảo hiểm của người chơi
          groupState.SsrPityCounter = nextSsrPity;
          groupState.SrPityCounter = nextSrPity;
        } else {
          // Nhánh 40% (hoặc lượt bảo hiểm): Quay Tướng hoàn chỉnh
          if (forceSrPoolHero) {
            rolledTier = "SR";
          } else {
            rolledTier = rollTierWithPity(baseRates, pool, pityCfg, nextSsrPity, nextSrPity);
          }

          picked = pickHeroFromTier(rolledTier, pool[rolledTier], rateUpSet, pityCfg, groupState);
          pulledHeroId = picked && picked.heroEntry ? picked.heroEntry.HeroId : "";

          if (rolledTier === "SR") {
            hasFullSrHeroInBatch = true;
          }

          if (rolledTier === "UR" || rolledTier === "SSR") {
            groupState.SsrPityCounter = 0;
            groupState.SrPityCounter = 0;
          } else if (rolledTier === "SR") {
            groupState.SsrPityCounter = nextSsrPity;
            groupState.SrPityCounter = 0;
          } else {
            groupState.SsrPityCounter = nextSsrPity;
            groupState.SrPityCounter = nextSrPity;
          }
        }

        if (!pulledHeroId) {
          throw new HttpsError("internal", `Pool bậc ${rolledTier} không hợp lệ.`);
        }

        groupState.TotalRolls += 1;

        const canonicalKey = normalizeHeroKey(pulledHeroId);
        let isNewHero = false;
        let convertedShardItemId = "";
        let convertedShardAmount = 0;
        let convertedBonusItemId = "";
        let convertedBonusQty = 0;

        if (isShardDrop) {
          // Nhận trực tiếp Mảnh tướng vào túi đồ
          convertedShardAmount = resolveDirectShardDropAmount(rolledTier, shardDropAmountsCfg);
          convertedShardItemId = shardItemByHeroKey[canonicalKey] || `shard_${toCanonicalHeroId(pulledHeroId)}`;
          workingInv[convertedShardItemId] = (workingInv[convertedShardItemId] || 0) + convertedShardAmount;
        } else {
          isNewHero = !ownedHeroSet.has(canonicalKey);
          if (isNewHero) {
            ownedHeroSet.add(canonicalKey);
            const heroDocKey = pulledHeroId;
            newHeroesAdded[heroDocKey] = {
              HeroId: heroDocKey,
              Level: 1,
              Star: 1,
              Quality: 0,
              Exp: 0,
              SkillLvs: [1, 1, 1],
              EquippedItemIds: [],
            };
          } else {
            const dupRule = getIgnoreCase(dupConfig, rolledTier) || {};
            const shardCfg = shardConfigByHeroKey[canonicalKey] || null;
            // Trùng tướng hoàn chỉnh -> Nhận 50% số lượng mảnh cần thiết để ghép nhân vật đó
            convertedShardAmount = getDuplicateShardAmount(
                {Rarity: rolledTier},
                shardCfg,
            );
            convertedBonusItemId = String(getIgnoreCase(dupRule, "BonusItemId") || "").trim();
            convertedBonusQty = Math.max(0, Math.floor(Number(getIgnoreCase(dupRule, "BonusQty")) || 0));

            if (convertedShardAmount > 0) {
              convertedShardItemId = shardItemByHeroKey[canonicalKey] || `shard_${toCanonicalHeroId(pulledHeroId)}`;
              workingInv[convertedShardItemId] = (workingInv[convertedShardItemId] || 0) + convertedShardAmount;
            }
            if (convertedBonusItemId && convertedBonusQty > 0) {
              workingInv[convertedBonusItemId] = (workingInv[convertedBonusItemId] || 0) + convertedBonusQty;
            }
          }
        }

        results.push({
          RewardType: isShardDrop ? "shard" : "hero",
          IsShardDrop: isShardDrop,
          HeroId: pulledHeroId,
          Rarity: rolledTier,
          IsRateUp: Boolean(picked && picked.isRateUp),
          IsNewHero: isNewHero,
          ConvertedShardItemId: convertedShardItemId,
          ConvertedShardAmount: convertedShardAmount,
          ConvertedBonusItemId: convertedBonusItemId,
          ConvertedBonusQty: convertedBonusQty,
          PityCountAtRoll: pityCountAtRoll,
        });
      }

      // 4. Chuẩn bị các bản cập nhật nguyên tử (Atomic Writes)
      const nextBannerRolls = currentBannerRolls + rollCount;
      pityByGroup[sharedPityGroup] = groupState;
      totalRollsByBanner[bannerId] = nextBannerRolls;

      // Inventory update (xóa key nếu còn 0 khi doc đã tồn tại)
      const finalInventory = {};
      const invUpdateMap = {};
      const allInvKeys = new Set([...Object.keys(rawInv), ...Object.keys(workingInv)]);
      allInvKeys.forEach((k) => {
        const finalQty = Math.max(0, Math.floor(Number(workingInv[k]) || 0));
        if (finalQty > 0) {
          finalInventory[k] = finalQty;
          if (finalQty !== rawInv[k]) {
            invUpdateMap[k] = finalQty;
          }
        } else if (rawInv[k] !== undefined) {
          invUpdateMap[k] = FieldValue.delete();
        }
      });

      if (Object.keys(invUpdateMap).length > 0) {
        if (invSnap.exists) {
          transaction.update(invRef, invUpdateMap);
        } else if (Object.keys(finalInventory).length > 0) {
          transaction.set(invRef, finalInventory);
        }
      }

      if (costType === "gems") {
        transaction.set(walletRef, {Gems: currentGems}, {merge: true});
      }

      if (Object.keys(newHeroesAdded).length > 0) {
        transaction.set(heroesRef, newHeroesAdded, {merge: true});
      }

      transaction.set(gachaStateRef, {
        PityByGroup: pityByGroup,
        TotalRollsByBanner: totalRollsByBanner,
        LastUpdated: nowIso,
      }, {merge: true});

      if (isTutorialGuaranteedAyu) {
        transaction.set(progressRef, {TutorialGachaAyuClaimed: true}, {merge: true});
      }
      if (isTutorialGuaranteedYuki) {
        transaction.set(progressRef, {TutorialGachaYukiClaimed: true}, {merge: true});
      }

      const historyDoc = {
        SeasonId: season.SeasonId,
        BannerId: bannerId,
        BannerTitle: banner.Title || bannerId,
        SharedPityGroup: sharedPityGroup,
        CostType: costType,
        CostItemId: costItemId,
        CostAmount: costAmount,
        RollCount: rollCount,
        Results: results,
        CreatedAt: nowIso,
      };
      transaction.set(historyRef, historyDoc);

      const rewardedShardsMap = {};
      for (let i = 0; i < results.length; i++) {
        const r = results[i];
        if (r.ConvertedShardItemId && r.ConvertedShardAmount > 0) {
          rewardedShardsMap[r.ConvertedShardItemId] =
            (rewardedShardsMap[r.ConvertedShardItemId] || 0) +
            r.ConvertedShardAmount;
        }
        if (r.ConvertedBonusItemId && r.ConvertedBonusQty > 0) {
          rewardedShardsMap[r.ConvertedBonusItemId] =
            (rewardedShardsMap[r.ConvertedBonusItemId] || 0) +
            r.ConvertedBonusQty;
        }
      }
      const newHeroIds = Object.keys(newHeroesAdded);
      const costSummary = costType === "gems" ?
        `${costAmount} Ngọc` :
        `${costAmount}x ${costItemId}`;

      recordPlayerActivityInTx(transaction, shardDb, callerUid, {
        serverId,
        category: "GACHA",
        action: "ROLL_HERO_GACHA",
        summary:
          `Triệu hồi x${rollCount} Banner '${banner.Title || bannerId}' ` +
          `(Tiêu hao: ${costSummary}) -> ` +
          `Tướng mới: ${newHeroIds.length}, ` +
          `Loại mảnh nhận: ${Object.keys(rewardedShardsMap).length}`,
        walletBefore: {
          Gold: Number(walletData.Gold) || 0,
          Gems: initialGems,
          Energy: Number(walletData.Energy) || 0,
        },
        walletAfter: {
          Gold: Number(walletData.Gold) || 0,
          Gems: currentGems,
          Energy: Number(walletData.Energy) || 0,
        },
        itemsDelta: {
          Consumed: costType === "ticket" && costItemId ?
            [{ItemId: costItemId, ItemName: costItemId, Quantity: costAmount}] :
            [],
          Rewarded: rewardedShardsMap,
        },
        metadata: {
          historyId: historyRef.id,
          seasonId: season.SeasonId,
          bannerId,
          bannerTitle: banner.Title || bannerId,
          rollCount,
          costType,
          costItemId,
          costAmount,
          newHeroIds,
          ssrPityAfter: groupState.SsrPityCounter,
          srPityAfter: groupState.SrPityCounter,
        },
        createdAt: nowIso,
      });

      return {
        seasonId: season.SeasonId,
        bannerTitle: banner.Title || bannerId,
        sharedPityGroup,
        costType,
        costItemId,
        costAmount,
        results,
        updatedWallet: {Gems: currentGems},
        updatedInventory: finalInventory,
        newHeroes: newHeroesAdded,
        gachaState: {
          pityGroup: sharedPityGroup,
          ssrPityCounter: groupState.SsrPityCounter,
          srPityCounter: groupState.SrPityCounter,
          guaranteedRateUp: groupState.GuaranteedRateUp,
          totalRolls: groupState.TotalRolls,
          bannerTotalRolls: nextBannerRolls,
        },
        historyId: historyRef.id,
        createdAt: nowIso,
      };
    });

    if (txResult && txResult.newHeroes && Object.keys(txResult.newHeroes).length > 0) {
      await syncPlayerLeaderboardSummary(shardDb, callerUid, null, {serverId});
    }

    await trackGameplayEvent({
      uid: callerUid,
      serverId,
      category: "GACHA",
      action: "ROLL_HERO_GACHA",
      metadata: {
        bannerId,
        rollCount,
        costType: txResult.costType,
        costAmount: txResult.costAmount,
        newHeroCount: txResult.newHeroes ? Object.keys(txResult.newHeroes).length : 0,
      },
    });

    logger.info(
        `[rollHeroGacha] UID ${callerUid} (${serverId}) quay ${rollCount}x ` +
      `Banner '${bannerId}' (${txResult.costType}: ${txResult.costAmount} ${txResult.costItemId}) ` +
      `-> Pity SSR=${txResult.gachaState.ssrPityCounter}, SR=${txResult.gachaState.srPityCounter}`,
    );

    return {
      success: true,
      message: `Triệu hồi thành công x${rollCount} trên Banner ${txResult.bannerTitle}!`,
      serverId,
      seasonId: txResult.seasonId,
      bannerId,
      bannerTitle: txResult.bannerTitle,
      sharedPityGroup: txResult.sharedPityGroup,
      rollCount,
      costType: txResult.costType,
      costItemId: txResult.costItemId,
      costAmount: txResult.costAmount,
      results: txResult.results,
      updatedWallet: txResult.updatedWallet,
      updatedInventory: txResult.updatedInventory,
      newHeroes: txResult.newHeroes,
      gachaState: txResult.gachaState,
      historyId: txResult.historyId,
      createdAt: txResult.createdAt,
    };
  } catch (err) {
    logger.error(`[rollHeroGacha] Lỗi UID ${callerUid} (${serverId}): ${err.message}`);
    if (err instanceof HttpsError) throw err;
    throw new HttpsError("internal", err.message || "Lỗi xử lý quay Gacha tại máy chủ.");
  }
});

/**
 * Lấy lịch sử quay Gacha phân trang của người chơi trên Server Shard (Callable onCall).
 * Input: { serverId, limit }
 */
exports.getGachaHistory = onCallSecure("getGachaHistory", async (request) => {
  const callerUid = request.auth ? request.auth.uid : null;
  if (!callerUid) {
    throw new HttpsError(
        "unauthenticated",
        "Bạn cần đăng nhập để xem lịch sử quay Gacha!",
    );
  }

  const data = request.data || {};
  const serverId = String(data.serverId || "server-1").trim() || "server-1";
  await assertValidServerId(serverId);
  const limitCount = Math.min(50, Math.max(1, Math.floor(Number(data.limit) || 20)));
  const shardDb = getShardDb(serverId);

  try {
    const snap = await shardDb
        .collection("Users")
        .doc(callerUid)
        .collection("GachaHistory")
        .orderBy("CreatedAt", "desc")
        .limit(limitCount)
        .get();

    const entries = [];
    snap.forEach((doc) => {
      entries.push(Object.assign({HistoryId: doc.id}, doc.data() || {}));
    });

    return {
      success: true,
      serverId,
      entries,
    };
  } catch (err) {
    logger.error(`[getGachaHistory] Lỗi UID ${callerUid}: ${err.message}`);
    if (err instanceof HttpsError) throw err;
    throw new HttpsError("internal", err.message || "Không thể đọc lịch sử quay Gacha.");
  }
});

/**
 * Lấy trạng thái Pity & lượt quay Gacha trên Shard Server.
 * Input: { serverId }
 */
exports.getGachaState = onCallSecure("getGachaState", async (request) => {
  const callerUid = request.auth ? request.auth.uid : null;
  if (!callerUid) {
    throw new HttpsError(
        "unauthenticated",
        "Bạn cần đăng nhập để tải trạng thái Gacha!",
    );
  }

  const data = request.data || {};
  const serverId = String(data.serverId || "server-1").trim() || "server-1";
  await assertValidServerId(serverId);
  const shardDb = getShardDb(serverId);

  try {
    const stateSnap = await shardDb
        .collection("Users")
        .doc(callerUid)
        .collection("UserData")
        .doc("GachaState")
        .get();

    const raw = (stateSnap.exists && stateSnap.data()) || {};
    let lastUpdated = "";
    if (typeof raw.LastUpdated === "string") {
      lastUpdated = raw.LastUpdated;
    } else if (
      raw.LastUpdated &&
      typeof raw.LastUpdated.toDate === "function"
    ) {
      lastUpdated = raw.LastUpdated.toDate().toISOString();
    }

    return {
      success: true,
      serverId,
      exists: stateSnap.exists,
      gachaState: {
        PityByGroup: raw.PityByGroup || {},
        TotalRollsByBanner: raw.TotalRollsByBanner || {},
        LastUpdated: lastUpdated,
      },
    };
  } catch (error) {
    logger.error(`[getGachaState] Lỗi: ${error.message}`);
    throw new HttpsError("internal", "Không thể tải trạng thái Gacha.");
  }
});

exports._test = {
  TIER_ORDER,
  HIGH_TIERS,
  DEFAULT_SHARD_DROP_PROBABILITY,
  normalizeHeroKey,
  toCanonicalHeroId,
  getIgnoreCase,
};
