const logger = require("firebase-functions/logger");
const admin = require("firebase-admin");
const {
  computeHeroCombatPower,
  extractActiveHeroIds,
  getCachedHeroConfigMap,
  findHeroCfg,
} = require("../shared/combatPower");
const {sumEquippedBonus} = require("../shared/equipmentConfig");

const DEFAULT_HERO_ID = "hero_hitomi";
const BACKFILL_BATCH_SIZE = 20;
const FIRESTORE_WRITE_BATCH_LIMIT = 400;
const SYNC_THROTTLE_MS = 60 * 1000;
const SYNC_THROTTLE_MAX_ENTRIES = 1000;

const lastSyncedAtByPlayer = new Map();

/**
 * Định dạng số nguyên kiểu phân cách dấu phẩy (vd: 125,400).
 * @param {*} val Giá trị số
 * @return {string} Chuỗi đã định dạng
 */
function formatNumber(val) {
  const n = Math.max(0, Math.round(Number(val) || 0));
  return n.toLocaleString("en-US");
}

/**
 * Chuẩn hóa tên tướng hiển thị từ HeroConfigs hoặc heroId thô.
 * @param {string} heroId Mã tướng
 * @param {object|null} cfg Document HeroConfigs
 * @return {string} Tên hiển thị
 */
function resolveHeroDisplayName(heroId, cfg) {
  if (cfg && (cfg.HeroName || cfg.heroName)) {
    return String(cfg.HeroName || cfg.heroName);
  }
  const clean = String(heroId || "Hitomi").replace(/^hero_/i, "");
  if (!clean) return "Valkyrie";
  return clean.charAt(0).toUpperCase() + clean.slice(1);
}

/**
 * Chuẩn hóa mã ải Cốt truyện (vd: "2-5" -> chapter*1000 + stage).
 * @param {string} stageId Chuỗi ải tối đa
 * @return {{label: string, order: number}} Kết quả chuẩn hóa
 */
function parseStageProgress(stageId) {
  const raw = String(stageId || "1-1").trim();
  const match = raw.match(/(\d+)\s*[-:]\s*(\d+)/);
  if (!match) {
    return {label: "1-1", order: 1001};
  }
  const chapter = Math.max(1, parseInt(match[1], 10) || 1);
  const stage = Math.max(1, parseInt(match[2], 10) || 1);
  return {
    label: `${chapter}-${stage}`,
    order: chapter * 1000 + stage,
  };
}

/**
 * Tìm dữ liệu hero tương ứng trong UserData/Heroes không phân biệt hoa thường.
 * @param {object} heroesData Dữ liệu UserData/Heroes
 * @param {string} heroId Mã tướng cần tìm
 * @return {{key: string, entry: object}|null} Dữ liệu tướng hoặc null
 */
function findHeroEntry(heroesData, heroId) {
  if (!heroesData || typeof heroesData !== "object" || !heroId) return null;
  if (heroesData[heroId] && typeof heroesData[heroId] === "object") {
    return {key: heroId, entry: heroesData[heroId]};
  }
  const target = String(heroId).trim().toLowerCase();
  const stripped = target.replace(/^hero_/, "");
  const keys = Object.keys(heroesData);
  for (let i = 0; i < keys.length; i++) {
    const k = keys[i];
    const kl = k.toLowerCase();
    const ks = kl.replace(/^hero_/, "");
    if ((kl === target || ks === stripped) &&
        heroesData[k] &&
        typeof heroesData[k] === "object") {
      return {key: k, entry: heroesData[k]};
    }
  }
  return null;
}

/**
 * Tổng hợp 5 document UserData của người chơi thành 1 bản ghi BXH gọn nhẹ kèm sort key đơn trị.
 * @param {string} uid UID người chơi
 * @param {object} docs Bộ 5 document {profile, heroes, equipments, formation, progress}
 * @param {Map<string, object>} heroConfigMap Map cấu hình HeroConfigs
 * @return {object} Bản ghi lưu vào Leaderboards/Summary/Rankings/{uid}
 */
function buildSummaryRecord(uid, docs, heroConfigMap) {
  const src = docs || {};
  const profile = src.profile || {};
  const heroes = src.heroes || {};
  const equipments = src.equipments || {};
  const formation = src.formation || {};
  const progress = src.progress || {};

  const playerName = String(profile.InGameName || "Valkyrie");
  const level = Math.max(1, Math.trunc(Number(profile.Level) || 1));
  const exp = Math.max(0, Math.trunc(Number(profile.Exp) || 0));
  const avatarId = String(profile.AvatarId || "avatar_hitomi_01");

  // 1. Lực chiến đội hình Active
  const activeHeroIds = extractActiveHeroIds(formation);
  let activeTeamCp = 0;
  for (let i = 0; i < activeHeroIds.length; i++) {
    const found = findHeroEntry(heroes, activeHeroIds[i]);
    const hEntry = found ? found.entry : {};
    const cfg = findHeroCfg(heroConfigMap, activeHeroIds[i]);
    const bonus = sumEquippedBonus(hEntry, equipments);
    activeTeamCp += computeHeroCombatPower(hEntry, cfg, bonus);
  }
  const profileCp = Math.max(
      0,
      Math.round(Number(profile.TotalCombatPower) || 0),
  );
  const combatPower = Math.max(
      0,
      Math.round(activeTeamCp > 0 ? activeTeamCp : profileCp),
  );

  // 2. Tiến độ Cốt truyện
  const stageInfo = parseStageProgress(progress.MaxStage || "1-1");
  let totalStars = 0;
  let clearedCount = 0;
  const starsMap = progress.StarsWon || progress.starsWon;
  if (starsMap && typeof starsMap === "object") {
    const vals = Object.values(starsMap);
    for (let i = 0; i < vals.length; i++) {
      const s = Math.max(0, Math.trunc(Number(vals[i]) || 0));
      if (s > 0) {
        totalStars += s;
        clearedCount += 1;
      }
    }
  }

  // 3. Valkyria mạnh nhất
  let bestHero = null;
  const ownedKeys = Object.keys(heroes);
  for (let i = 0; i < ownedKeys.length; i++) {
    const heroKey = ownedKeys[i];
    const heroEntry = heroes[heroKey];
    if (!heroEntry || typeof heroEntry !== "object") continue;

    const hId = String(heroEntry.HeroId || heroKey);
    const cfg = findHeroCfg(heroConfigMap, hId);
    const bonus = sumEquippedBonus(heroEntry, equipments);
    const heroCp = Math.max(
        0,
        Math.round(computeHeroCombatPower(heroEntry, cfg, bonus)),
    );
    const heroLv = Math.max(1, Math.trunc(Number(heroEntry.Level) || 1));
    const heroStar = Math.max(1, Math.trunc(Number(heroEntry.Star) || 1));
    const heroQual = Math.max(0, Math.trunc(Number(heroEntry.Quality) || 0));

    if (!bestHero ||
        heroCp > bestHero.heroCp ||
        (heroCp === bestHero.heroCp && heroStar > bestHero.heroStar) ||
        (heroCp === bestHero.heroCp &&
         heroStar === bestHero.heroStar &&
         heroLv > bestHero.heroLevel)) {
      bestHero = {
        heroId: hId,
        heroName: resolveHeroDisplayName(hId, cfg),
        heroCp,
        heroLevel: heroLv,
        heroStar,
        heroQuality: heroQual,
      };
    }
  }

  let avatarHeroId = activeHeroIds.length > 0 ? activeHeroIds[0] : "";
  if (!avatarHeroId && bestHero) {
    avatarHeroId = bestHero.heroId;
  }
  if (!avatarHeroId) {
    avatarHeroId = DEFAULT_HERO_ID;
  }

  const hasBestHero = Boolean(bestHero);
  const bestHeroId = bestHero ? bestHero.heroId : "";
  const bestHeroName = bestHero ? bestHero.heroName : "";
  const bestHeroCp = bestHero ? bestHero.heroCp : 0;
  const bestHeroLevel = bestHero ? bestHero.heroLevel : 0;
  const bestHeroStar = bestHero ? bestHero.heroStar : 0;
  const bestHeroQuality = bestHero ? bestHero.heroQuality : 0;

  // Khóa sắp xếp đơn trị (single-field, nằm an toàn trong Number.MAX_SAFE_INTEGER)
  const cappedCp = Math.min(999999999, Math.max(0, combatPower));
  const cappedLv = Math.min(9999, Math.max(0, level));
  const cappedStars = Math.min(99999, Math.max(0, totalStars));
  const cappedCpThousands = Math.min(9999, Math.floor(cappedCp / 1000));
  const cappedBestStar = Math.min(99, Math.max(0, bestHeroStar));
  const cappedBestLv = Math.min(999, Math.max(0, bestHeroLevel));

  const levelSortKey = (level * 1000000000) + cappedCp;
  const combatPowerSortKey = (combatPower * 10000) + cappedLv;
  const storySortKey = (stageInfo.order * 1000000000) +
    (cappedStars * 10000) +
    cappedCpThousands;
  const bestHeroSortKey = hasBestHero ?
    ((bestHeroCp * 100000) + (cappedBestStar * 1000) + cappedBestLv) :
    0;

  return {
    UserId: uid,
    PlayerName: playerName,
    Level: level,
    Exp: exp,
    AvatarHeroId: avatarHeroId,
    AvatarId: avatarId,
    CombatPower: combatPower,
    StageLabel: stageInfo.label,
    StageOrder: stageInfo.order,
    TotalStars: totalStars,
    ClearedCount: clearedCount,
    HasBestHero: hasBestHero,
    BestHeroId: bestHeroId,
    BestHeroName: bestHeroName,
    BestHeroCp: bestHeroCp,
    BestHeroLevel: bestHeroLevel,
    BestHeroStar: bestHeroStar,
    BestHeroQuality: bestHeroQuality,
    LevelSortKey: levelSortKey,
    CombatPowerSortKey: combatPowerSortKey,
    StorySortKey: storySortKey,
    BestHeroSortKey: bestHeroSortKey,
  };
}

/**
 * Đọc phần UserData còn thiếu của 1 người chơi và dựng bản ghi tóm tắt.
 * @param {object} shardDb Firestore shard instance
 * @param {string} uid UID người chơi
 * @param {Map<string, object>} heroConfigMap Map cấu hình HeroConfigs
 * @param {object=} preloaded Dữ liệu đã có sẵn trong RAM để tránh đọc lại
 * @return {Promise<object|null>} Bản ghi summary hoặc null nếu người chơi chưa tồn tại
 */
async function loadAndBuildSummaryRecord(shardDb, uid, heroConfigMap, preloaded) {
  const pre = preloaded || {};
  const col = shardDb.collection("Users").doc(uid).collection("UserData");

  const docNames = ["Profile", "Heroes", "Equipments", "Formation", "Progress"];
  const preKeys = ["profile", "heroes", "equipments", "formation", "progress"];
  const fetchTasks = docNames.map((docName, idx) => {
    const val = pre[preKeys[idx]];
    if (val !== undefined && val !== null) {
      return Promise.resolve({exists: true, data: () => val, fromPreload: true});
    }
    return col.doc(docName).get();
  });

  const [
    profileSnap,
    heroesSnap,
    equipSnap,
    formationSnap,
    progressSnap,
  ] = await Promise.all(fetchTasks);

  if (!profileSnap.exists && !heroesSnap.exists) {
    return null;
  }

  return buildSummaryRecord(
      uid,
      {
        profile: profileSnap.exists ? (profileSnap.data() || {}) : {},
        heroes: heroesSnap.exists ? (heroesSnap.data() || {}) : {},
        equipments: equipSnap.exists ? (equipSnap.data() || {}) : {},
        formation: formationSnap.exists ? (formationSnap.data() || {}) : {},
        progress: progressSnap.exists ? (progressSnap.data() || {}) : {},
      },
      heroConfigMap,
  );
}

/**
 * Tạo khóa throttle theo shard + uid người chơi.
 * @param {object} shardDb Firestore shard instance
 * @param {string} uid UID người chơi
 * @param {object=} options Tùy chọn {serverId, force}
 * @return {string} Khóa định danh người chơi
 */
function buildThrottleKey(shardDb, uid, options) {
  const opts = options || {};
  const sid = opts.serverId ||
    (shardDb && shardDb._databaseId && shardDb._databaseId.database) ||
    "default";
  return `${sid}:${uid}`;
}

/**
 * Xóa bộ đếm throttle sync trong RAM (phục vụ kiểm thử).
 */
function clearSyncThrottleForTests() {
  lastSyncedAtByPlayer.clear();
}

/**
 * Cập nhật document Leaderboards/Summary/Rankings/{uid} cho 1 người chơi (không throw).
 * Mặc định throttle 60 giây mỗi người chơi để tránh ghi/đọc thừa khi nâng cấp liên tục.
 * @param {object} shardDb Firestore shard instance
 * @param {string} uid UID người chơi
 * @param {object=} preloaded Bộ dữ liệu có sẵn {profile, heroes, equipments, formation, progress}
 * @param {object=} options Tùy chọn {force: boolean, serverId: string}
 * @return {Promise<object|null>} Bản ghi vừa ghi hoặc null
 */
async function syncPlayerLeaderboardSummary(shardDb, uid, preloaded, options) {
  if (!shardDb || !uid) return null;
  const opts = options || {};
  const force = Boolean(opts.force);
  const throttleKey = buildThrottleKey(shardDb, uid, opts);

  if (!force) {
    const now = Date.now();
    const lastAt = lastSyncedAtByPlayer.get(throttleKey);
    if (lastAt !== undefined && now - lastAt < SYNC_THROTTLE_MS) {
      return null;
    }
  }

  try {
    const heroConfigMap = await getCachedHeroConfigMap();
    const record = await loadAndBuildSummaryRecord(
        shardDb,
        uid,
        heroConfigMap,
        preloaded,
    );
    if (!record) return null;

    const targetRef = shardDb
        .collection("Leaderboards")
        .doc("Summary")
        .collection("Rankings")
        .doc(uid);

    await targetRef.set(
        Object.assign({}, record, {
          UpdatedAt: admin.firestore.FieldValue.serverTimestamp(),
        }),
        {merge: true},
    );

    if (lastSyncedAtByPlayer.size >= SYNC_THROTTLE_MAX_ENTRIES) {
      const oldestKey = lastSyncedAtByPlayer.keys().next().value;
      if (oldestKey !== undefined) {
        lastSyncedAtByPlayer.delete(oldestKey);
      }
    }
    lastSyncedAtByPlayer.set(throttleKey, Date.now());

    return record;
  } catch (err) {
    logger.warn(
        `[syncPlayerLeaderboardSummary] Không thể đồng bộ ${uid}: ${err.message}`,
    );
    return null;
  }
}

/**
 * Quét toàn bộ Users trên shard hiện tại (chỉ chạy 1 lần hoặc khi admin rebuild) để tạo collection Summary.
 * @param {object} shardDb Firestore shard instance
 * @param {number=} maxUsers Giới hạn tối đa số user backfill (mặc định 2000)
 * @return {Promise<{totalSynced: number}>} Số lượng người chơi đã đồng bộ
 */
async function backfillServerLeaderboardSummary(shardDb, maxUsers) {
  const limitUsers = Math.max(1, Math.trunc(Number(maxUsers) || 2000));
  const [userRefs, heroConfigMap] = await Promise.all([
    shardDb.collection("Users").listDocuments(),
    getCachedHeroConfigMap(),
  ]);

  const uids = [];
  for (let i = 0; i < userRefs.length && i < limitUsers; i++) {
    uids.push(userRefs[i].id);
  }

  const records = [];
  for (let start = 0; start < uids.length; start += BACKFILL_BATCH_SIZE) {
    const slice = uids.slice(start, start + BACKFILL_BATCH_SIZE);
    const results = await Promise.all(
        slice.map((uid) =>
          loadAndBuildSummaryRecord(shardDb, uid, heroConfigMap, null).catch(
              (err) => {
                logger.warn(
                    `[backfillServerLeaderboardSummary] Bỏ qua ${uid}: ${err.message}`,
                );
                return null;
              },
          ),
        ),
    );
    for (let j = 0; j < results.length; j++) {
      if (results[j]) records.push(results[j]);
    }
  }

  const rankingsCol = shardDb
      .collection("Leaderboards")
      .doc("Summary")
      .collection("Rankings");
  const serverNow = admin.firestore.FieldValue.serverTimestamp();

  for (let start = 0; start < records.length; start += FIRESTORE_WRITE_BATCH_LIMIT) {
    const slice = records.slice(start, start + FIRESTORE_WRITE_BATCH_LIMIT);
    const batch = shardDb.batch();
    for (let j = 0; j < slice.length; j++) {
      const rec = slice[j];
      batch.set(
          rankingsCol.doc(rec.UserId),
          Object.assign({}, rec, {UpdatedAt: serverNow}),
          {merge: true},
      );
    }
    await batch.commit();
  }

  await shardDb.collection("Leaderboards").doc("Summary").set(
      {
        backfilledV1: true,
        totalSynced: records.length,
        lastBackfillAt: serverNow,
      },
      {merge: true},
  );

  return {totalSynced: records.length};
}

module.exports = {
  DEFAULT_HERO_ID,
  formatNumber,
  parseStageProgress,
  resolveHeroDisplayName,
  getCachedHeroConfigMap,
  buildSummaryRecord,
  syncPlayerLeaderboardSummary,
  backfillServerLeaderboardSummary,
  clearSyncThrottleForTests,
};
