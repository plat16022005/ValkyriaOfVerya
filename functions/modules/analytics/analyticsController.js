const {HttpsError} = require("firebase-functions/v2/https");
const {onCallSecure} = require("../shared/secureCall");
const {onSchedule} = require("firebase-functions/v2/scheduler");
const logger = require("firebase-functions/logger");
const admin = require("firebase-admin");
const {getFirestore} = require("firebase-admin/firestore");
const {
  getValidServerIds,
  resolveShard,
} = require("../shared/serverGuard");
const {getVietnamDateKey} = require("../shared/playerLogger");
const {
  recordPlaytimeAnalytics,
  normalizePlatformKey,
} = require("./analyticsTracker");
const {FieldValue} = require("firebase-admin/firestore");

const STAFF_ROLES = ["admin", "manager", "developer"];
const DAY_MS = 24 * 60 * 60 * 1000;
const PLATFORM_KEYS = ["pc", "web", "android", "ios", "other"];

/**
 * Xác thực quyền nhân sự quản trị (Admin / Manager / Developer) từ Auth Token hoặc Users/{uid}.Role.
 * @param {object} request Yêu cầu Callable
 * @return {Promise<{uid: string, role: string}>} Thông tin nhân sự hợp lệ
 */
async function requireStaffCaller(request) {
  if (!request.auth || !request.auth.uid) {
    throw new HttpsError(
        "unauthenticated",
        "Yêu cầu đăng nhập trước khi xem thống kê hệ thống.",
    );
  }

  const uid = request.auth.uid;
  let role = String(
      (request.auth.token && request.auth.token.role) || "",
  ).toLowerCase();

  if (!STAFF_ROLES.includes(role)) {
    try {
      const snap = await admin.firestore().collection("Users").doc(uid).get();
      if (snap.exists && snap.data() && snap.data().Role) {
        role = String(snap.data().Role).toLowerCase();
      }
    } catch (err) {
      // Bỏ qua lỗi đọc phụ, kiểm tra role bên dưới
    }
  }

  if (!STAFF_ROLES.includes(role)) {
    throw new HttpsError(
        "permission-denied",
        "Chỉ Admin, Manager hoặc Developer mới có quyền xem báo cáo thống kê.",
    );
  }

  return {uid, role};
}

/**
 * Phân giải timestamp (ms) an toàn từ ISO string, Date, Firestore Timestamp hoặc number.
 * @param {*} value Giá trị thời gian thô
 * @return {number} Epoch milliseconds hoặc 0 nếu không hợp lệ
 */
function parseTimeMs(value) {
  if (!value) return 0;
  if (typeof value === "number" && Number.isFinite(value)) {
    return value > 1e12 ? value : value * 1000;
  }
  if (value instanceof Date) {
    const t = value.getTime();
    return Number.isNaN(t) ? 0 : t;
  }
  if (typeof value.toDate === "function") {
    const d = value.toDate();
    return d && !Number.isNaN(d.getTime()) ? d.getTime() : 0;
  }
  if (typeof value === "string" && value.trim()) {
    const t = Date.parse(value.trim());
    return Number.isNaN(t) ? 0 : t;
  }
  return 0;
}

/**
 * Cộng/trừ N ngày trên khóa YYYY-MM-DD (UTC+7).
 * @param {string} dateKey Khóa ngày YYYY-MM-DD
 * @param {number} deltaDays Số ngày cộng/trừ
 * @return {string} Khóa ngày mới
 */
function shiftDateKey(dateKey, deltaDays) {
  const parts = String(dateKey || "").split("-");
  if (parts.length !== 3) return dateKey;
  const y = Number(parts[0]);
  const m = Number(parts[1]) - 1;
  const d = Number(parts[2]);
  const ms = Date.UTC(y, m, d) + deltaDays * DAY_MS;
  const dt = new Date(ms);
  const yy = dt.getUTCFullYear();
  const mm = String(dt.getUTCMonth() + 1).padStart(2, "0");
  const dd = String(dt.getUTCDate()).padStart(2, "0");
  return `${yy}-${mm}-${dd}`;
}

/**
 * Tính phần trăm làm tròn 2 chữ số thập phân.
 * @param {number} num Tử số
 * @param {number} den Mẫu số
 * @return {number} Tỷ lệ % (0..100)
 */
function toPercent(num, den) {
  if (!den || den <= 0) return 0;
  return Math.round((num / den) * 10000) / 100;
}

/**
 * Phân loại nhóm Level phục vụ biểu đồ phân bố cấp độ.
 * @param {number} lv Cấp độ người chơi
 * @return {string} Nhãn nhóm cấp độ
 */
function getLevelBucket(lv) {
  if (lv <= 5) return "1-5";
  if (lv <= 10) return "6-10";
  if (lv <= 20) return "11-20";
  if (lv <= 30) return "21-30";
  if (lv <= 50) return "31-50";
  return "51+";
}

/**
 * Phân loại nhóm thời gian chơi tích lũy (giây) cho biểu đồ phân bố.
 * @param {number} totalSeconds Tổng số giây chơi
 * @return {string} Nhãn nhóm thời gian chơi
 */
function getPlaytimeBucket(totalSeconds) {
  const sec = Math.max(0, Number(totalSeconds) || 0);
  if (sec <= 0) return "0m";
  if (sec < 900) return "<15m";
  if (sec < 3600) return "15-60m";
  if (sec < 18000) return "1-5h";
  if (sec < 72000) return "5-20h";
  return "20h+";
}

/**
 * Phân loại nhóm FPS trung bình để vẽ phân bố hiệu năng thiết bị.
 * @param {number} fps Giá trị FPS trung bình
 * @return {string} Nhãn nhóm FPS
 */
function getFpsBucket(fps) {
  const v = Number(fps) || 0;
  if (v <= 0) return "";
  if (v < 30) return "<30";
  if (v < 45) return "30-45";
  if (v < 60) return "45-60";
  if (v < 90) return "60-90";
  return "90+";
}

/**
 * Tạo map đếm mặc định cho 5 nhóm nền tảng (pc, web, android, ios, other).
 * @return {object} Map nền tảng khởi tạo bằng 0
 */
function createEmptyPlatformMap() {
  return {pc: 0, web: 0, android: 0, ios: 0, other: 0};
}

/**
 * Tạo bộ tích lũy FPS có trọng số theo từng nền tảng.
 * @return {object} Map bộ tích lũy FPS
 */
function createEmptyPlatformFpsAcc() {
  return {
    pc: {sum: 0, weight: 0, users: 0, playtimeSec: 0},
    web: {sum: 0, weight: 0, users: 0, playtimeSec: 0},
    android: {sum: 0, weight: 0, users: 0, playtimeSec: 0},
    ios: {sum: 0, weight: 0, users: 0, playtimeSec: 0},
    other: {sum: 0, weight: 0, users: 0, playtimeSec: 0},
  };
}

/**
 * Chuyển bộ tích lũy FPS theo nền tảng sang object kết quả cho Web Admin.
 * @param {object} acc Bộ tích lũy theo nền tảng
 * @param {object} [userCounts] Số user theo nền tảng (nếu tách riêng)
 * @return {object} Thống kê theo từng nền tảng
 */
function finalizePlatformFpsSummary(acc, userCounts) {
  const out = {};
  for (let i = 0; i < PLATFORM_KEYS.length; i++) {
    const pKey = PLATFORM_KEYS[i];
    const row = acc[pKey] || {sum: 0, weight: 0, users: 0, playtimeSec: 0};
    const usersCount = userCounts ? (userCounts[pKey] || 0) : (row.users || 0);
    out[pKey] = {
      UsersCount: usersCount,
      FpsTrackedUsersCount: row.users || 0,
      PlaytimeHours: Math.round(((row.playtimeSec || 0) / 3600) * 100) / 100,
      AvgFps: row.weight > 0 ? Math.round((row.sum / row.weight) * 10) / 10 : 0,
    };
  }
  return out;
}

/**
 * Tăng bộ đếm trong object map một cách an toàn.
 * @param {object} mapObj Map đích
 * @param {string} key Khóa
 * @param {number} [amount] Giá trị cộng
 */
function incMap(mapObj, key, amount = 1) {
  const clean = String(key || "").trim();
  if (!clean) return;
  mapObj[clean] = (mapObj[clean] || 0) + amount;
}

/**
 * Phân tích dữ liệu của 1 Server Shard thông qua collectionGroup("UserData").
 * @param {string} serverId ID máy chủ
 * @param {number} nowMs Thời điểm hiện tại
 * @return {Promise<{serverSummary: object, perUser: Map<string, object>}>}
 */
async function collectShardAnalytics(serverId, nowMs) {
  const shardDb = getFirestore(serverId);
  const [userDataSnap, arenaSnap] = await Promise.all([
    shardDb.collectionGroup("UserData").get(),
    shardDb.collection("ArenaRankings").get().catch(() => null),
  ]);

  const perUser = new Map();
  userDataSnap.forEach((docSnap) => {
    const docId = docSnap.id;
    const userDataCol = docSnap.ref.parent;
    const userDocRef = userDataCol ? userDataCol.parent : null;
    const uid = userDocRef ? userDocRef.id : "";
    if (!uid) return;

    if (!perUser.has(uid)) {
      perUser.set(uid, {});
    }
    perUser.get(uid)[docId] = docSnap.data() || {};
  });

  const levelDist = {
    "1-5": 0,
    "6-10": 0,
    "11-20": 0,
    "21-30": 0,
    "31-50": 0,
    "51+": 0,
  };
  const stageMaxDist = {};
  const stageClearCounts = {};
  const tutorialCounts = {};
  const heroOwnership = {};
  const heroPickRate = {};
  const equipRarityDist = {0: 0, 1: 0, 2: 0, 3: 0, 4: 0};
  const playtimeDist = {"0m": 0, "<15m": 0, "15-60m": 0, "1-5h": 0, "5-20h": 0, "20h+": 0};
  const platformUsers = createEmptyPlatformMap();
  const platformFpsAcc = createEmptyPlatformFpsAcc();

  let playersCount = 0;
  let active24h = 0;
  let active7d = 0;
  let active30d = 0;
  let sumLevel = 0;
  let maxLevel = 0;
  let sumCp = 0;
  let maxCp = 0;
  let totalGold = 0;
  let totalGems = 0;
  let totalEnergy = 0;
  let totalHeroesOwned = 0;
  let totalEquipsOwned = 0;
  let totalPlaytimeSeconds = 0;
  let totalSessions = 0;
  let playtimeTrackedPlayers = 0;
  let serverFpsSum = 0;
  let serverFpsWeight = 0;
  let fpsTrackedPlayers = 0;

  perUser.forEach((docs) => {
    playersCount++;
    const prof = docs.Profile || {};
    const wallet = docs.Wallet || {};
    const heroes = docs.Heroes || {};
    const formation = docs.Formation || {};
    const equips = docs.Equipments || {};
    const progress = docs.Progress || {};
    const stats = docs.Stats || {};

    const lv = Math.max(1, Math.trunc(Number(prof.Level) || 1));
    const cp = Math.max(0, Math.round(Number(prof.TotalCombatPower) || 0));
    sumLevel += lv;
    if (lv > maxLevel) maxLevel = lv;
    sumCp += cp;
    if (cp > maxCp) maxCp = cp;
    incMap(levelDist, getLevelBucket(lv), 1);

    const lastStatMs = parseTimeMs(stats.LastActiveAt);
    if (lastStatMs > 0) {
      const diff = nowMs - lastStatMs;
      if (diff <= DAY_MS) active24h++;
      if (diff <= 7 * DAY_MS) active7d++;
      if (diff <= 30 * DAY_MS) active30d++;
    }

    const pSec = Math.max(0, Math.trunc(Number(stats.TotalPlaytimeSeconds) || 0));
    const pSess = Math.max(0, Math.trunc(Number(stats.TotalSessions) || 0));
    totalPlaytimeSeconds += pSec;
    totalSessions += pSess;
    if (pSec > 0) playtimeTrackedPlayers++;
    incMap(playtimeDist, getPlaytimeBucket(pSec), 1);

    const lastPlatformKey = normalizePlatformKey(stats.LastPlatform);
    if (lastPlatformKey) {
      platformUsers[lastPlatformKey] = (platformUsers[lastPlatformKey] || 0) + 1;
    }

    const playByPlat = (stats.PlaytimeByPlatform && typeof stats.PlaytimeByPlatform === "object") ?
      stats.PlaytimeByPlatform :
      {};
    for (const [rawP, rawPTime] of Object.entries(playByPlat)) {
      const pk = normalizePlatformKey(rawP);
      if (pk && platformFpsAcc[pk]) {
        platformFpsAcc[pk].playtimeSec += Math.max(0, Math.trunc(Number(rawPTime) || 0));
      }
    }

    const uFpsSum = Number(stats.FpsWeightedSum) || 0;
    const uFpsWeight = Number(stats.FpsWeightSeconds) || 0;
    if (uFpsSum > 0 && uFpsWeight > 0) {
      serverFpsSum += uFpsSum;
      serverFpsWeight += uFpsWeight;
      fpsTrackedPlayers++;
    }

    const fpsByPlat = (stats.FpsByPlatform && typeof stats.FpsByPlatform === "object") ?
      stats.FpsByPlatform :
      {};
    for (const [rawP, pFpsObj] of Object.entries(fpsByPlat)) {
      const pk = normalizePlatformKey(rawP);
      if (!pk || !platformFpsAcc[pk] || !pFpsObj || typeof pFpsObj !== "object") continue;
      const wSum = Number(pFpsObj.WeightedSum) || 0;
      const wSec = Number(pFpsObj.WeightSeconds) || 0;
      if (wSum > 0 && wSec > 0) {
        platformFpsAcc[pk].sum += wSum;
        platformFpsAcc[pk].weight += wSec;
        platformFpsAcc[pk].users += 1;
      }
    }

    totalGold += Math.max(0, Math.trunc(Number(wallet.Gold) || 0));
    totalGems += Math.max(0, Math.trunc(Number(wallet.Gems) || 0));
    totalEnergy += Math.max(0, Math.trunc(Number(wallet.Energy) || 0));

    const maxStage = String(progress.MaxStage || "1-1").trim() || "1-1";
    incMap(stageMaxDist, maxStage, 1);

    const starsMap = progress.StarsWon || {};
    if (starsMap && typeof starsMap === "object") {
      for (const [stId, stVal] of Object.entries(starsMap)) {
        if (Number(stVal) > 0) incMap(stageClearCounts, stId, 1);
      }
    }

    const tutList = Array.isArray(progress.CompletedTutorials) ?
      progress.CompletedTutorials :
      [];
    for (let i = 0; i < tutList.length; i++) {
      incMap(tutorialCounts, tutList[i], 1);
    }

    if (heroes && typeof heroes === "object") {
      for (const [hKey, hVal] of Object.entries(heroes)) {
        if (!hVal || typeof hVal !== "object") continue;
        totalHeroesOwned++;
        const hid = String(hVal.HeroId || hKey).trim();
        incMap(heroOwnership, hid, 1);
      }
    }

    const activeIdx = Math.max(1, Math.min(3, Number(formation.ActiveTeamIndex) || 1));
    const teamKey = `Team${activeIdx}`;
    const teamSlots = Array.isArray(formation[teamKey]) ?
      formation[teamKey] :
      (Array.isArray(formation.Team1) ? formation.Team1 : []);
    const seenInTeam = new Set();
    for (let i = 0; i < teamSlots.length; i++) {
      const sl = teamSlots[i];
      const hid = sl && typeof sl.HeroId === "string" ? sl.HeroId.trim() : "";
      if (hid && !seenInTeam.has(hid)) {
        seenInTeam.add(hid);
        incMap(heroPickRate, hid, 1);
      }
    }

    if (equips && typeof equips === "object") {
      for (const eqVal of Object.values(equips)) {
        if (!eqVal || typeof eqVal !== "object") continue;
        totalEquipsOwned++;
        const rar = Math.max(0, Math.min(4, Math.trunc(Number(eqVal.Rarity) || 0)));
        equipRarityDist[rar] = (equipRarityDist[rar] || 0) + 1;
      }
    }
  });

  const arenaParticipants = arenaSnap ? arenaSnap.size : 0;

  return {
    serverSummary: {
      ServerId: serverId,
      PlayersCount: playersCount,
      Active24h: active24h,
      Active7d: active7d,
      Active30d: active30d,
      AvgLevel: playersCount > 0 ? Math.round((sumLevel / playersCount) * 10) / 10 : 0,
      MaxLevel: maxLevel,
      AvgCombatPower: playersCount > 0 ? Math.round(sumCp / playersCount) : 0,
      MaxCombatPower: maxCp,
      AvgHeroesPerPlayer: playersCount > 0 ? Math.round((totalHeroesOwned / playersCount) * 10) / 10 : 0,
      AvgEquipsPerPlayer: playersCount > 0 ? Math.round((totalEquipsOwned / playersCount) * 10) / 10 : 0,
      LevelDistribution: levelDist,
      StageMaxDistribution: stageMaxDist,
      StageClearCounts: stageClearCounts,
      TutorialCompletionCounts: tutorialCounts,
      HeroOwnership: heroOwnership,
      HeroFormationPickRate: heroPickRate,
      EquipmentRarityDist: equipRarityDist,
      TotalPlaytimeSeconds: totalPlaytimeSeconds,
      TotalPlaytimeHours: Math.round((totalPlaytimeSeconds / 3600) * 100) / 100,
      TotalSessions: totalSessions,
      PlaytimeTrackedPlayers: playtimeTrackedPlayers,
      AvgPlaytimeMinutesPerPlayer: playtimeTrackedPlayers > 0 ?
        Math.round((totalPlaytimeSeconds / playtimeTrackedPlayers / 60) * 10) / 10 :
        0,
      AvgSessionMinutes: totalSessions > 0 ?
        Math.round((totalPlaytimeSeconds / totalSessions / 60) * 10) / 10 :
        0,
      PlaytimeDistribution: playtimeDist,
      PlatformBreakdown: platformUsers,
      AvgFps: serverFpsWeight > 0 ?
        Math.round((serverFpsSum / serverFpsWeight) * 10) / 10 :
        0,
      FpsTrackedPlayers: fpsTrackedPlayers,
      FpsByPlatform: finalizePlatformFpsSummary(platformFpsAcc, platformUsers),
      EconomyHoldings: {
        TotalGold: totalGold,
        AvgGold: playersCount > 0 ? Math.round(totalGold / playersCount) : 0,
        TotalGems: totalGems,
        AvgGems: playersCount > 0 ? Math.round(totalGems / playersCount) : 0,
        TotalEnergy: totalEnergy,
      },
      ArenaParticipants: arenaParticipants,
      UpdatedAt: new Date(nowMs).toISOString(),
    },
    perUser,
  };
}

/**
 * Tính toán và lưu toàn bộ tài liệu thống kê lên Master DB (Analytics/*).
 * @param {object} [options] Tùy chọn { targetServerId?: string }
 * @return {Promise<object>} Kết quả tổng hợp
 */
async function computeAndPersistAnalytics(options = {}) {
  const nowMs = Date.now();
  const nowIso = new Date(nowMs).toISOString();
  const todayKey = getVietnamDateKey(nowMs);
  const db = admin.firestore();

  const targetServerId = options && options.targetServerId ?
    String(options.targetServerId).trim() :
    "";

  const [usersSnap, ticketsSnap, giftcodesSnap, serverSet] = await Promise.all([
    db.collection("Users").get(),
    db.collection("Tickets").get().catch(() => null),
    db.collection("Giftcodes").get().catch(() => null),
    getValidServerIds(),
  ]);

  const allServerIds = Array.from(serverSet);
  const shardIdsToProcess = targetServerId && serverSet.has(targetServerId) ?
    [targetServerId] :
    (allServerIds.length > 0 ? allServerIds : ["server-1"]);

  // Đọc dữ liệu điểm danh ActiveUsers 31 ngày gần nhất để tính Retention & WAU/MAU chính xác
  const dailyDateKeys = [];
  for (let offset = 0; offset <= 30; offset++) {
    dailyDateKeys.push(shiftDateKey(todayKey, -offset));
  }

  const dailyActiveUsersByDate = new Map();
  const dailyDocsByDate = new Map();
  await Promise.all(
      dailyDateKeys.map(async (dKey) => {
        const dayRef = db.collection("Analytics").doc("Daily").collection("Days").doc(dKey);
        const [dSnap, auSnap] = await Promise.all([
          dayRef.get().catch(() => null),
          dayRef.collection("ActiveUsers").get().catch(() => null),
        ]);
        if (dSnap && dSnap.exists) {
          dailyDocsByDate.set(dKey, dSnap.data() || {});
        }
        const uidSet = new Set();
        if (auSnap) {
          auSnap.forEach((auDoc) => uidSet.add(auDoc.id));
        }
        dailyActiveUsersByDate.set(dKey, uidSet);
      }),
  );

  // Thu thập dữ liệu từng Server Shard song song
  const shardResults = await Promise.all(
      shardIdsToProcess.map((sId) => collectShardAnalytics(sId, nowMs)),
  );

  const serverSummaries = {};
  const userBestShard = new Map();
  const shardUsersByUid = new Map();

  for (let i = 0; i < shardResults.length; i++) {
    const res = shardResults[i];
    const sId = res.serverSummary.ServerId;
    serverSummaries[sId] = res.serverSummary;

    res.perUser.forEach((docs, uid) => {
      if (!shardUsersByUid.has(uid)) {
        shardUsersByUid.set(uid, []);
      }
      shardUsersByUid.get(uid).push({serverId: sId, docs});

      const prof = docs.Profile || {};
      const cp = Math.max(0, Math.round(Number(prof.TotalCombatPower) || 0));
      const lv = Math.max(1, Math.trunc(Number(prof.Level) || 1));
      const prev = userBestShard.get(uid);
      if (!prev || cp > prev.cp || (cp === prev.cp && lv > prev.lv)) {
        userBestShard.set(uid, {serverId: sId, docs, cp, lv});
      }
    });
  }

  // Phân tích toàn bộ Users trên Master DB
  const providerBreakdown = {Email: 0, Google: 0, Guest: 0, Other: 0};
  const roleBreakdown = {};
  const lifecycleCounts = {
    New7d: 0,
    ActiveCore: 0,
    Casual: 0,
    AtRisk7to14d: 0,
    Churned14dPlus: 0,
    Banned: 0,
  };

  let totalUsers = 0;
  let activeCount = 0;
  let bannedCount = 0;
  let newToday = 0;
  let newLast7d = 0;
  let newLast30d = 0;

  const dauSet = new Set(dailyActiveUsersByDate.get(todayKey) || []);
  const wauSet = new Set();
  const mauSet = new Set();

  for (let i = 0; i < 7; i++) {
    const setI = dailyActiveUsersByDate.get(shiftDateKey(todayKey, -i));
    if (setI) setI.forEach((u) => wauSet.add(u));
  }
  for (let i = 0; i < 30; i++) {
    const setI = dailyActiveUsersByDate.get(shiftDateKey(todayKey, -i));
    if (setI) setI.forEach((u) => mauSet.add(u));
  }

  const cohortBuckets = new Map();
  const playerRankRows = [];
  const globalPlaytimeDist = {"0m": 0, "<15m": 0, "15-60m": 0, "1-5h": 0, "5-20h": 0, "20h+": 0};
  const globalFpsDist = {"<30": 0, "30-45": 0, "45-60": 0, "60-90": 0, "90+": 0};
  const globalPlatformUsers = createEmptyPlatformMap();
  const globalPlatformFpsAcc = createEmptyPlatformFpsAcc();
  let globalPlaytimeSec = 0;
  let globalSessions = 0;
  let playtimeTrackedUsers = 0;
  let globalFpsSum = 0;
  let globalFpsWeight = 0;
  let globalFpsTrackedUsers = 0;

  // Bộ đếm Funnel toàn cục
  let funnelEnteredServer = 0;
  let funnelRenamed = 0;
  let funnelTut01 = 0;
  let funnelTut02 = 0;
  let funnelStage11 = 0;
  let funnelTut05 = 0;
  let funnelStage13 = 0;
  let funnelStage14 = 0;
  let funnelStage15 = 0;
  let funnelTut08 = 0;
  let funnelGachaRolled = 0;
  let funnelArenaJoined = 0;
  let funnelShopUsed = 0;
  let funnelLinkedAccount = 0;

  usersSnap.forEach((uSnap) => {
    totalUsers++;
    const u = uSnap.data() || {};
    const uid = u.UserId || uSnap.id;

    const rawProvider = String(u.Provider || "Email").trim();
    if (rawProvider === "Email") providerBreakdown.Email++;
    else if (rawProvider === "Google") providerBreakdown.Google++;
    else if (rawProvider === "Guest") providerBreakdown.Guest++;
    else providerBreakdown.Other++;

    if (rawProvider && rawProvider !== "Guest") {
      funnelLinkedAccount++;
    }

    const role = String(u.Role || "player").trim().toLowerCase() || "player";
    incMap(roleBreakdown, role, 1);

    const isBanned = Boolean(u.IsBanned) ||
      String(u.Status || "").trim().toLowerCase() === "banned";
    if (isBanned) bannedCount++;
    else activeCount++;

    const createdMs = parseTimeMs(u.CreatedAt);
    const lastLoginMs = parseTimeMs(u.LastLogin);
    const createdDateKey = createdMs > 0 ? getVietnamDateKey(createdMs) : "";
    const lastLoginDateKey = lastLoginMs > 0 ? getVietnamDateKey(lastLoginMs) : "";

    if (createdMs > 0) {
      const ageMs = nowMs - createdMs;
      if (createdDateKey === todayKey) newToday++;
      if (ageMs <= 7 * DAY_MS) newLast7d++;
      if (ageMs <= 30 * DAY_MS) newLast30d++;
    }

    if (lastLoginMs > 0) {
      const sinceLogin = nowMs - lastLoginMs;
      if (lastLoginDateKey === todayKey || sinceLogin <= DAY_MS) dauSet.add(uid);
      if (sinceLogin <= 7 * DAY_MS) wauSet.add(uid);
      if (sinceLogin <= 30 * DAY_MS) mauSet.add(uid);
    }

    // Tổng hợp từ dữ liệu trên shard tốt nhất của user này
    const best = userBestShard.get(uid);
    const docs = best ? best.docs : null;
    const prof = (docs && docs.Profile) || {};
    const progress = (docs && docs.Progress) || {};
    const stats = (docs && docs.Stats) || {};
    const gachaState = (docs && docs.GachaState) || {};

    let totalActions = Number(stats.TotalActions) || 0;
    let totalRolls = Number(stats.TotalGachaRolls) || 0;
    if (totalRolls <= 0 && gachaState && typeof gachaState === "object") {
      for (const gVal of Object.values(gachaState)) {
        if (gVal && typeof gVal === "object" && Number(gVal.TotalRolls) > 0) {
          totalRolls += Number(gVal.TotalRolls);
        }
      }
    }

    let lastStatMs = parseTimeMs(stats.LastActiveAt);
    const allUserShards = shardUsersByUid.get(uid) || [];
    let anyRenamed = (Number(prof.RenameCount) || 0) >= 1;
    let anyArena = (Number(stats.ArenaJoins) || 0) > 0 || (Number(stats.ArenaMatches) || 0) > 0;
    let anyShop = (Number(stats.ShopPurchases) || 0) > 0;
    let userPlaytimeSec = 0;
    let userSessions = 0;
    let userLongestSessionSec = 0;
    let userFpsSum = 0;
    let userFpsWeight = 0;
    let userLastFps = 0;
    let userPrimaryPlatform = normalizePlatformKey(stats.LastPlatform);
    const userPlatformsSet = new Set();
    const userFpsByPlatformAcc = {};
    const tutSet = new Set();
    const clearedSet = new Set();

    for (let sIdx = 0; sIdx < allUserShards.length; sIdx++) {
      const d = allUserShards[sIdx].docs;
      const p = d.Profile || {};
      const pr = d.Progress || {};
      const st = d.Stats || {};
      const gs = d.GachaState || {};

      userPlaytimeSec += Math.max(0, Math.trunc(Number(st.TotalPlaytimeSeconds) || 0));
      userSessions += Math.max(0, Math.trunc(Number(st.TotalSessions) || 0));
      const shardLongest = Math.max(0, Math.trunc(Number(st.LongestSessionSeconds) || 0));
      if (shardLongest > userLongestSessionSec) {
        userLongestSessionSec = shardLongest;
      }

      const shardPlatform = normalizePlatformKey(st.LastPlatform);
      if (shardPlatform) {
        if (!userPrimaryPlatform) userPrimaryPlatform = shardPlatform;
        userPlatformsSet.add(shardPlatform);
      }
      if (Array.isArray(st.PlatformsUsed)) {
        for (let pi = 0; pi < st.PlatformsUsed.length; pi++) {
          const pk = normalizePlatformKey(st.PlatformsUsed[pi]);
          if (pk) userPlatformsSet.add(pk);
        }
      }

      const shardPlayByPlat = (st.PlaytimeByPlatform && typeof st.PlaytimeByPlatform === "object") ?
        st.PlaytimeByPlatform :
        {};
      for (const [rawP, rawPTime] of Object.entries(shardPlayByPlat)) {
        const pk = normalizePlatformKey(rawP);
        if (pk && globalPlatformFpsAcc[pk]) {
          globalPlatformFpsAcc[pk].playtimeSec += Math.max(0, Math.trunc(Number(rawPTime) || 0));
        }
      }

      const shardFpsSum = Number(st.FpsWeightedSum) || 0;
      const shardFpsWeight = Number(st.FpsWeightSeconds) || 0;
      if (shardFpsSum > 0 && shardFpsWeight > 0) {
        userFpsSum += shardFpsSum;
        userFpsWeight += shardFpsWeight;
      }
      if (Number(st.LastFps) > 0 && userLastFps <= 0) {
        userLastFps = Math.round(Number(st.LastFps) * 10) / 10;
      }

      const shardFpsByPlat = (st.FpsByPlatform && typeof st.FpsByPlatform === "object") ?
        st.FpsByPlatform :
        {};
      for (const [rawP, pFpsObj] of Object.entries(shardFpsByPlat)) {
        const pk = normalizePlatformKey(rawP);
        if (!pk || !pFpsObj || typeof pFpsObj !== "object") continue;
        const wSum = Number(pFpsObj.WeightedSum) || 0;
        const wSec = Number(pFpsObj.WeightSeconds) || 0;
        if (wSum > 0 && wSec > 0) {
          if (!userFpsByPlatformAcc[pk]) {
            userFpsByPlatformAcc[pk] = {sum: 0, weight: 0};
          }
          userFpsByPlatformAcc[pk].sum += wSum;
          userFpsByPlatformAcc[pk].weight += wSec;
        }
      }

      if ((Number(p.RenameCount) || 0) >= 1) anyRenamed = true;
      if ((Number(st.ArenaJoins) || 0) > 0 || (Number(st.ArenaMatches) || 0) > 0) {
        anyArena = true;
      }
      if ((Number(st.ShopPurchases) || 0) > 0) anyShop = true;

      const sLast = parseTimeMs(st.LastActiveAt);
      if (sLast > lastStatMs) lastStatMs = sLast;
      if (sIdx > 0) {
        totalActions += Number(st.TotalActions) || 0;
        let shardRolls = Number(st.TotalGachaRolls) || 0;
        if (shardRolls <= 0 && gs && typeof gs === "object") {
          for (const gVal of Object.values(gs)) {
            if (gVal && typeof gVal === "object" && Number(gVal.TotalRolls) > 0) {
              shardRolls += Number(gVal.TotalRolls);
            }
          }
        }
        totalRolls += shardRolls;
      }

      const tArr = Array.isArray(pr.CompletedTutorials) ? pr.CompletedTutorials : [];
      for (let ti = 0; ti < tArr.length; ti++) {
        tutSet.add(String(tArr[ti] || "").trim().toLowerCase());
      }
      const stMap = pr.StarsWon || {};
      for (const [k, v] of Object.entries(stMap)) {
        if (Number(v) > 0) clearedSet.add(String(k || "").trim().toLowerCase());
      }
    }

    if (best) {
      funnelEnteredServer++;
      if (anyRenamed) funnelRenamed++;
      if (tutSet.has("tut_01_intro_sample")) funnelTut01++;
      if (tutSet.has("tut_02_battle_combat")) funnelTut02++;
      if (clearedSet.has("1-1")) funnelStage11++;
      if (tutSet.has("tut_05_irina_craft_deploy_levelup")) funnelTut05++;
      if (clearedSet.has("1-3")) funnelStage13++;
      if (clearedSet.has("1-4")) funnelStage14++;
      if (clearedSet.has("1-5")) funnelStage15++;
      if (tutSet.has("tut_08_gacha_x10_yuki_finale")) funnelTut08++;
      if (totalRolls > 0) funnelGachaRolled++;
      if (anyArena) funnelArenaJoined++;
      if (anyShop) funnelShopUsed++;
    }

    const effectiveLastActiveMs = Math.max(lastLoginMs, lastStatMs, createdMs);
    if (isBanned) {
      lifecycleCounts.Banned++;
    } else if (createdMs > 0 && nowMs - createdMs <= 7 * DAY_MS) {
      lifecycleCounts.New7d++;
    } else if (effectiveLastActiveMs > 0 && nowMs - effectiveLastActiveMs <= 7 * DAY_MS) {
      if (totalActions >= 10 || clearedSet.has("1-3")) {
        lifecycleCounts.ActiveCore++;
      } else {
        lifecycleCounts.Casual++;
      }
    } else if (effectiveLastActiveMs > 0 && nowMs - effectiveLastActiveMs <= 14 * DAY_MS) {
      lifecycleCounts.AtRisk7to14d++;
    } else {
      lifecycleCounts.Churned14dPlus++;
    }

    // Cohort retention bucketing theo ngày đăng ký
    if (createdDateKey) {
      if (!cohortBuckets.has(createdDateKey)) {
        cohortBuckets.set(createdDateKey, []);
      }
      cohortBuckets.get(createdDateKey).push({
        uid,
        createdDateKey,
        lastLoginMs,
        lastStatMs,
      });
    }

    globalPlaytimeSec += userPlaytimeSec;
    globalSessions += userSessions;
    if (userPlaytimeSec > 0) playtimeTrackedUsers++;
    incMap(globalPlaytimeDist, getPlaytimeBucket(userPlaytimeSec), 1);

    if (userPrimaryPlatform && globalPlatformUsers[userPrimaryPlatform] !== undefined) {
      globalPlatformUsers[userPrimaryPlatform] += 1;
    }

    const userAvgFps = userFpsWeight > 0 ?
      Math.round((userFpsSum / userFpsWeight) * 10) / 10 :
      0;
    if (userFpsSum > 0 && userFpsWeight > 0) {
      globalFpsSum += userFpsSum;
      globalFpsWeight += userFpsWeight;
      globalFpsTrackedUsers++;
      incMap(globalFpsDist, getFpsBucket(userAvgFps), 1);
    }

    const userAvgFpsByPlatform = {};
    for (const [pk, pAcc] of Object.entries(userFpsByPlatformAcc)) {
      if (pAcc.weight > 0) {
        userAvgFpsByPlatform[pk] = Math.round((pAcc.sum / pAcc.weight) * 10) / 10;
        if (globalPlatformFpsAcc[pk]) {
          globalPlatformFpsAcc[pk].sum += pAcc.sum;
          globalPlatformFpsAcc[pk].weight += pAcc.weight;
          globalPlatformFpsAcc[pk].users += 1;
        }
      }
    }

    if (best) {
      playerRankRows.push({
        Uid: uid,
        Username: u.Username || "",
        InGameName: prof.InGameName || u.Username || "Valkyrie",
        ServerId: best.serverId,
        Provider: rawProvider,
        Platform: userPrimaryPlatform || "",
        PlatformsUsed: Array.from(userPlatformsSet),
        Level: best.lv,
        TotalCombatPower: best.cp,
        MaxStage: String(progress.MaxStage || "1-1"),
        TotalGachaRolls: totalRolls,
        TotalActions: totalActions,
        TotalPlaytimeSeconds: userPlaytimeSec,
        TotalPlaytimeMinutes: Math.round((userPlaytimeSec / 60) * 10) / 10,
        TotalSessions: userSessions,
        AvgSessionMinutes: userSessions > 0 ?
          Math.round((userPlaytimeSec / userSessions / 60) * 10) / 10 :
          0,
        LongestSessionMinutes: Math.round((userLongestSessionSec / 60) * 10) / 10,
        AvgFps: userAvgFps,
        LastFps: userLastFps,
        AvgFpsByPlatform: userAvgFpsByPlatform,
        LastActiveAt: effectiveLastActiveMs > 0 ?
          new Date(effectiveLastActiveMs).toISOString() :
          "",
      });
    }
  });

  // Top-20 danh sách phục vụ Web Admin
  const topCombatPower = playerRankRows.slice()
      .sort((a, b) => b.TotalCombatPower - a.TotalCombatPower || b.Level - a.Level)
      .slice(0, 20);
  const topLevel = playerRankRows.slice()
      .sort((a, b) => b.Level - a.Level || b.TotalCombatPower - a.TotalCombatPower)
      .slice(0, 20);
  const topGachaRollers = playerRankRows.slice()
      .sort((a, b) => b.TotalGachaRolls - a.TotalGachaRolls || b.TotalCombatPower - a.TotalCombatPower)
      .slice(0, 20);
  const topActivePlayers = playerRankRows.slice()
      .sort((a, b) => b.TotalActions - a.TotalActions || b.TotalCombatPower - a.TotalCombatPower)
      .slice(0, 20);
  const topPlaytimePlayers = playerRankRows.slice()
      .sort((a, b) => b.TotalPlaytimeSeconds - a.TotalPlaytimeSeconds || b.TotalSessions - a.TotalSessions)
      .slice(0, 20);

  // Tính Cohort Retention cho 30 ngày gần nhất (offset <= 30 để tính được cả mốc D30)
  const retentionOffsets = [1, 3, 7, 14, 30];
  const cohortDocs = [];
  const cohortTotals = {
    d1Num: 0, d1Den: 0,
    d3Num: 0, d3Den: 0,
    d7Num: 0, d7Den: 0,
    d14Num: 0, d14Den: 0,
    d30Num: 0, d30Den: 0,
  };

  for (let offset = 0; offset <= 30; offset++) {
    const signupDate = shiftDateKey(todayKey, -offset);
    const members = cohortBuckets.get(signupDate) || [];
    const cohortSize = members.length;
    if (cohortSize === 0) continue;

    const cohortDoc = {
      SignupDate: signupDate,
      CohortSize: cohortSize,
      EligibleDaysAge: offset,
      UpdatedAt: nowIso,
    };

    for (let ri = 0; ri < retentionOffsets.length; ri++) {
      const nDay = retentionOffsets[ri];
      const countKey = `D${nDay}Count`;
      const rateKey = `D${nDay}Rate`;

      if (offset < nDay) {
        cohortDoc[countKey] = null;
        cohortDoc[rateKey] = null;
        continue;
      }

      const targetDateKey = shiftDateKey(signupDate, nDay);
      const targetDayMs = Date.parse(`${targetDateKey}T00:00:00.000Z`) - 7 * 60 * 60 * 1000;
      const activeSet = dailyActiveUsersByDate.get(targetDateKey);
      let retained = 0;

      for (let mi = 0; mi < members.length; mi++) {
        const mem = members[mi];
        if ((activeSet && activeSet.has(mem.uid)) ||
            mem.lastLoginMs >= targetDayMs ||
            mem.lastStatMs >= targetDayMs) {
          retained++;
        }
      }

      cohortDoc[countKey] = retained;
      cohortDoc[rateKey] = toPercent(retained, cohortSize);

      if (nDay === 1) {
        cohortTotals.d1Num += retained;
        cohortTotals.d1Den += cohortSize;
      } else if (nDay === 3) {
        cohortTotals.d3Num += retained;
        cohortTotals.d3Den += cohortSize;
      } else if (nDay === 7) {
        cohortTotals.d7Num += retained;
        cohortTotals.d7Den += cohortSize;
      } else if (nDay === 14) {
        cohortTotals.d14Num += retained;
        cohortTotals.d14Den += cohortSize;
      } else if (nDay === 30) {
        cohortTotals.d30Num += retained;
        cohortTotals.d30Den += cohortSize;
      }
    }

    cohortDocs.push(cohortDoc);
  }

  const retentionSummary = {
    AvgD1: toPercent(cohortTotals.d1Num, cohortTotals.d1Den),
    AvgD3: toPercent(cohortTotals.d3Num, cohortTotals.d3Den),
    AvgD7: toPercent(cohortTotals.d7Num, cohortTotals.d7Den),
    AvgD14: toPercent(cohortTotals.d14Num, cohortTotals.d14Den),
    AvgD30: toPercent(cohortTotals.d30Num, cohortTotals.d30Den),
  };

  // Tổng hợp vận hành (Tickets & Giftcodes)
  let totalTickets = 0;
  let openTickets = 0;
  if (ticketsSnap) {
    totalTickets = ticketsSnap.size;
    ticketsSnap.forEach((tSnap) => {
      const t = tSnap.data() || {};
      const st = String(t.Status || "OPEN").toUpperCase();
      if (st === "OPEN" || st === "IN_PROGRESS" || st === "PENDING") {
        openTickets++;
      }
    });
  }

  let activeGiftcodes = 0;
  let totalGiftcodeRedemptionsFromCodes = 0;
  if (giftcodesSnap) {
    giftcodesSnap.forEach((gSnap) => {
      const g = gSnap.data() || {};
      if (g.IsActive) activeGiftcodes++;
      totalGiftcodeRedemptionsFromCodes += Math.max(
          0,
          Math.trunc(Number(g.CurrentRedemptions) || 0),
      );
    });
  }

  const dauCount = dauSet.size;
  const wauCount = wauSet.size;
  const mauCount = mauSet.size;
  const guestLinkedEstimate = Math.max(0, providerBreakdown.Email + providerBreakdown.Google);
  const existingTodayDoc = dailyDocsByDate.get(todayKey) || {};
  const todayPlaytimeSec = Math.max(0, Math.trunc(Number(existingTodayDoc.TotalPlaytimeSeconds) || 0));
  const todaySessions = Math.max(0, Math.trunc(Number(existingTodayDoc.TotalSessions) || 0));
  const overallAvgFps = globalFpsWeight > 0 ?
    Math.round((globalFpsSum / globalFpsWeight) * 10) / 10 :
    0;
  const platformSummary = finalizePlatformFpsSummary(
      globalPlatformFpsAcc,
      globalPlatformUsers,
  );
  const platformPlaytimeHours = {
    pc: platformSummary.pc.PlaytimeHours,
    web: platformSummary.web.PlaytimeHours,
    android: platformSummary.android.PlaytimeHours,
    ios: platformSummary.ios.PlaytimeHours,
    other: platformSummary.other.PlaytimeHours,
  };

  const overviewDoc = {
    TotalUsers: totalUsers,
    ProviderBreakdown: providerBreakdown,
    PlatformBreakdown: globalPlatformUsers,
    PlatformPlaytimeHours: platformPlaytimeHours,
    GuestConversionRate: toPercent(guestLinkedEstimate, totalUsers),
    RoleBreakdown: roleBreakdown,
    ActiveCount: activeCount,
    BannedCount: bannedCount,
    BanRate: toPercent(bannedCount, totalUsers),
    NewUsers: {
      Today: newToday,
      Last7d: newLast7d,
      Last30d: newLast30d,
    },
    Engagement: {
      DAU: dauCount,
      WAU: wauCount,
      MAU: mauCount,
      StickinessDauMau: toPercent(dauCount, mauCount),
      StickinessDauWau: toPercent(dauCount, wauCount),
    },
    Playtime: {
      TotalPlaytimeSeconds: globalPlaytimeSec,
      TotalPlaytimeHours: Math.round((globalPlaytimeSec / 3600) * 100) / 100,
      TotalSessions: globalSessions,
      TrackedUsersCount: playtimeTrackedUsers,
      AvgPlaytimeMinutesPerUser: playtimeTrackedUsers > 0 ?
        Math.round((globalPlaytimeSec / playtimeTrackedUsers / 60) * 10) / 10 :
        0,
      AvgSessionMinutes: globalSessions > 0 ?
        Math.round((globalPlaytimeSec / globalSessions / 60) * 10) / 10 :
        0,
      TodayPlaytimeSeconds: todayPlaytimeSec,
      TodayPlaytimeMinutes: Math.round((todayPlaytimeSec / 60) * 10) / 10,
      TodaySessions: todaySessions,
      TodayAvgPlaytimeMinutesPerDau: dauCount > 0 ?
        Math.round((todayPlaytimeSec / dauCount / 60) * 10) / 10 :
        0,
    },
    Performance: {
      OverallAvgFps: overallAvgFps,
      FpsTrackedUsersCount: globalFpsTrackedUsers,
      ByPlatform: platformSummary,
    },
    Operations: {
      TotalTickets: totalTickets,
      OpenTickets: openTickets,
      ActiveGiftcodes: activeGiftcodes,
      TotalGiftcodeRedemptions: totalGiftcodeRedemptionsFromCodes,
      ServerCount: allServerIds.length,
    },
    LastRebuildAt: nowIso,
    UpdatedAt: nowIso,
  };

  const userSegmentsDoc = {
    Lifecycle: lifecycleCounts,
    ProviderCounts: providerBreakdown,
    PlatformCounts: globalPlatformUsers,
    PlatformFpsSummary: platformSummary,
    FpsDistribution: globalFpsDist,
    RetentionSummary: retentionSummary,
    PlaytimeDistribution: globalPlaytimeDist,
    TopCombatPower: topCombatPower,
    TopLevel: topLevel,
    TopGachaRollers: topGachaRollers,
    TopActivePlayers: topActivePlayers,
    TopPlaytimePlayers: topPlaytimePlayers,
    UpdatedAt: nowIso,
  };

  // Xây dựng Funnel bước nối tiếp
  const rawSteps = [
    {Key: "account_created", Label: "Tạo tài khoản", Count: totalUsers},
    {Key: "entered_server", Label: "Vào máy chủ game", Count: funnelEnteredServer},
    {Key: "renamed_commander", Label: "Đặt tên Chỉ huy", Count: funnelRenamed},
    {Key: "tut_01_completed", Label: "Hoàn thành Tut 01", Count: funnelTut01},
    {Key: "tut_02_completed", Label: "Hoàn thành Tut 02 (1-1)", Count: funnelTut02},
    {Key: "stage_1_1_cleared", Label: "Vượt ải 1-1", Count: funnelStage11},
    {Key: "tut_05_completed", Label: "Hoàn thành Tut 05 (Irina)", Count: funnelTut05},
    {Key: "stage_1_3_cleared", Label: "Vượt ải 1-3", Count: funnelStage13},
    {Key: "stage_1_4_cleared", Label: "Vượt ải 1-4", Count: funnelStage14},
    {Key: "stage_1_5_cleared", Label: "Vượt ải 1-5", Count: funnelStage15},
    {Key: "tut_08_completed", Label: "Hoàn thành Tân thủ (Tut 08)", Count: funnelTut08},
    {Key: "gacha_rolled", Label: "Đã quay Gacha", Count: funnelGachaRolled},
    {Key: "arena_joined", Label: "Tham gia Đấu trường", Count: funnelArenaJoined},
    {Key: "shop_purchased", Label: "Mua hàng tại Shop", Count: funnelShopUsed},
    {Key: "account_linked", Label: "Liên kết Email / Google", Count: funnelLinkedAccount},
  ];

  const funnelSteps = rawSteps.map((st, idx) => {
    const prevCount = idx > 0 ? rawSteps[idx - 1].Count : totalUsers;
    return {
      Key: st.Key,
      Label: st.Label,
      Count: st.Count,
      ConversionFromStart: toPercent(st.Count, totalUsers),
      ConversionFromPrev: idx === 0 ? 100 : toPercent(st.Count, prevCount),
    };
  });

  const funnelDoc = {
    TotalAccounts: totalUsers,
    Steps: funnelSteps,
    UpdatedAt: nowIso,
  };

  // Ghi toàn bộ lên Master DB (Analytics/*) bằng WriteBatch
  const batch = db.batch();
  batch.set(db.collection("Analytics").doc("Overview"), overviewDoc, {merge: true});
  batch.set(db.collection("Analytics").doc("UserSegments"), userSegmentsDoc);
  batch.set(db.collection("Analytics").doc("Funnels").collection("Items").doc("Global"), funnelDoc);
  // Đồng thời giữ đường dẫn Analytics/Funnels (doc) để Web đọc thuận tiện theo cả 2 kiểu
  batch.set(db.collection("Analytics").doc("Funnels"), funnelDoc);

  for (const [sId, sSummary] of Object.entries(serverSummaries)) {
    batch.set(
        db.collection("Analytics").doc("Servers").collection("Items").doc(sId),
        sSummary,
    );
  }

  for (let i = 0; i < cohortDocs.length; i++) {
    const c = cohortDocs[i];
    batch.set(
        db.collection("Analytics").doc("Retention").collection("Cohorts").doc(c.SignupDate),
        c,
    );
  }

  // Đảm bảo Analytics/Daily/Days/{todayKey} có ActiveUsersCount khớp ít nhất DAU từ LastLogin
  const existingTodayActive = Number(existingTodayDoc.ActiveUsersCount) || 0;
  if (dauCount > existingTodayActive) {
    batch.set(
        db.collection("Analytics").doc("Daily").collection("Days").doc(todayKey),
        {
          Date: todayKey,
          ActiveUsersCount: dauCount,
          UpdatedAt: nowIso,
        },
        {merge: true},
    );
  }

  await batch.commit();

  logger.info(
      `[computeAndPersistAnalytics] Hoàn tất tổng hợp: Users=${totalUsers}, ` +
      `DAU=${dauCount}, WAU=${wauCount}, MAU=${mauCount}, ` +
      `Servers=${Object.keys(serverSummaries).length}, Cohorts=${cohortDocs.length}`,
  );

  return {
    overview: overviewDoc,
    userSegments: userSegmentsDoc,
    funnel: funnelDoc,
    servers: serverSummaries,
    retentionCohorts: cohortDocs,
  };
}

/**
 * 1. Callable: Tổng hợp lại toàn bộ dữ liệu thống kê ngay lập tức theo yêu cầu Admin/Manager.
 */
exports.rebuildGameAnalytics = onCallSecure("rebuildGameAnalytics", async (request) => {
  const {uid} = await requireStaffCaller(request);
  const data = request.data || {};
  const targetServerId = data.serverId ? String(data.serverId).trim() : "";

  try {
    const result = await computeAndPersistAnalytics({targetServerId});
    logger.info(`[rebuildGameAnalytics] Staff=${uid} kích hoạt tổng hợp thành công.`);
    return {
      success: true,
      message: "Đã tổng hợp báo cáo thống kê lên Firestore thành công.",
      ...result,
    };
  } catch (err) {
    logger.error(`[rebuildGameAnalytics] Lỗi: ${err.message}`);
    if (err instanceof HttpsError) throw err;
    throw new HttpsError(
        "internal",
        err.message || "Lỗi tổng hợp dữ liệu thống kê.",
    );
  }
});

/**
 * 2. Scheduled Job: Tự động tổng hợp lại toàn bộ Analytics mỗi 6 giờ (giờ Việt Nam).
 */
exports.scheduledAnalyticsRollup = onSchedule(
    {
      schedule: "every 6 hours",
      timeZone: "Asia/Ho_Chi_Minh",
    },
    async () => {
      try {
        await computeAndPersistAnalytics({});
        logger.info("[scheduledAnalyticsRollup] Chạy rollup định kỳ thành công.");
      } catch (err) {
        logger.error(`[scheduledAnalyticsRollup] Lỗi: ${err.message}`);
      }
    },
);

/**
 * 3. Callable: Lấy toàn bộ Dashboard Analytics cho Web Admin chỉ trong 1 lần gọi.
 * Payload: { days?: 30, serverId?: string, autoRebuildIfMissing?: true }
 */
exports.getAnalyticsDashboard = onCallSecure("getAnalyticsDashboard", async (request) => {
  await requireStaffCaller(request);
  const data = request.data || {};
  const days = Math.min(60, Math.max(7, Math.trunc(Number(data.days) || 30)));
  const serverFilter = data.serverId ? String(data.serverId).trim() : "";
  const autoRebuild = data.autoRebuildIfMissing !== false;

  const db = admin.firestore();
  const [overviewSnap, segmentsSnap, funnelSnap, serversSnap, cohortsSnap] = await Promise.all([
    db.collection("Analytics").doc("Overview").get(),
    db.collection("Analytics").doc("UserSegments").get(),
    db.collection("Analytics").doc("Funnels").get(),
    db.collection("Analytics").doc("Servers").collection("Items").get(),
    db.collection("Analytics")
        .doc("Retention")
        .collection("Cohorts")
        .orderBy("SignupDate", "desc")
        .limit(30)
        .get()
        .catch(() => null),
  ]);

  let overview = overviewSnap.exists ? (overviewSnap.data() || null) : null;
  let userSegments = segmentsSnap.exists ? (segmentsSnap.data() || null) : null;
  let funnel = funnelSnap.exists ? (funnelSnap.data() || null) : null;

  const servers = {};
  if (serversSnap) {
    serversSnap.forEach((s) => {
      if (!serverFilter || s.id === serverFilter) {
        servers[s.id] = s.data() || {};
      }
    });
  }

  let retentionCohorts = [];
  if (cohortsSnap) {
    cohortsSnap.forEach((c) => retentionCohorts.push(c.data() || {}));
  }

  if (autoRebuild && (!overview || !userSegments || !funnel || Object.keys(servers).length === 0)) {
    const rebuilt = await computeAndPersistAnalytics({targetServerId: serverFilter});
    overview = rebuilt.overview;
    userSegments = rebuilt.userSegments;
    funnel = rebuilt.funnel;
    Object.assign(servers, rebuilt.servers);
    retentionCohorts = rebuilt.retentionCohorts;
  }

  const todayKey = getVietnamDateKey(Date.now());
  const dayKeys = [];
  for (let i = days - 1; i >= 0; i--) {
    dayKeys.push(shiftDateKey(todayKey, -i));
  }

  const dailySnaps = await Promise.all(
      dayKeys.map((k) =>
        db.collection("Analytics").doc("Daily").collection("Days").doc(k).get(),
      ),
  );

  const dailySeries = dayKeys.map((k, idx) => {
    const snap = dailySnaps[idx];
    const d = (snap && snap.exists) ? (snap.data() || {}) : {};
    const pSec = Math.max(0, Math.trunc(Number(d.TotalPlaytimeSeconds) || 0));
    const pSess = Math.max(0, Math.trunc(Number(d.TotalSessions) || 0));
    const dau = Math.max(0, Math.trunc(Number(d.ActiveUsersCount) || 0));
    const dFpsSum = Number(d.FpsWeightedSum) || 0;
    const dFpsWeight = Number(d.FpsWeightSeconds) || 0;
    const rawPlatFps = (d.PlatformFps && typeof d.PlatformFps === "object") ?
      d.PlatformFps :
      {};
    const platformAvgFps = {};
    for (let pi = 0; pi < PLATFORM_KEYS.length; pi++) {
      const pk = PLATFORM_KEYS[pi];
      const pf = rawPlatFps[pk];
      const pfSum = pf ? (Number(pf.WeightedSum) || 0) : 0;
      const pfWeight = pf ? (Number(pf.WeightSeconds) || 0) : 0;
      platformAvgFps[pk] = pfWeight > 0 ? Math.round((pfSum / pfWeight) * 10) / 10 : 0;
    }
    return {
      Date: k,
      ActiveUsersCount: dau,
      LoginCount: Number(d.LoginCount) || 0,
      NewUsersCount: Number(d.NewUsersCount) || 0,
      GuestLinkedCount: Number(d.GuestLinkedCount) || 0,
      TotalEvents: Number(d.TotalEvents) || 0,
      TotalPlaytimeSeconds: pSec,
      TotalPlaytimeMinutes: Math.round((pSec / 60) * 10) / 10,
      TotalSessions: pSess,
      AvgPlaytimeMinutesPerUser: dau > 0 ? Math.round((pSec / dau / 60) * 10) / 10 : 0,
      AvgSessionMinutes: pSess > 0 ? Math.round((pSec / pSess / 60) * 10) / 10 : 0,
      AvgFps: dFpsWeight > 0 ? Math.round((dFpsSum / dFpsWeight) * 10) / 10 : 0,
      PlatformPlaytimeSeconds: d.PlatformPlaytimeSeconds || {},
      PlatformAvgFps: platformAvgFps,
      BattleStarts: Number(d.BattleStarts) || 0,
      BattleWins: Number(d.BattleWins) || 0,
      ChapterChestClaims: Number(d.ChapterChestClaims) || 0,
      ArenaMatches: Number(d.ArenaMatches) || 0,
      ArenaWins: Number(d.ArenaWins) || 0,
      GachaRolls: Number(d.GachaRolls) || 0,
      GachaTenPulls: Number(d.GachaTenPulls) || 0,
      HeroUpgrades: Number(d.HeroUpgrades) || 0,
      EquipEnhances: Number(d.EquipEnhances) || 0,
      ShopPurchases: Number(d.ShopPurchases) || 0,
      GiftcodeRedemptions: Number(d.GiftcodeRedemptions) || 0,
      MailClaims: Number(d.MailClaims) || 0,
      Economy: d.Economy || {
        GoldEarned: 0,
        GoldSpent: 0,
        GemsEarned: 0,
        GemsSpent: 0,
        EnergySpent: 0,
      },
      ByServer: d.ByServer || {},
    };
  });

  return {
    success: true,
    days,
    overview,
    userSegments,
    funnel,
    servers,
    dailySeries,
    retentionCohorts,
  };
});

/**
 * 4. Callable: Lấy thống kê chi tiết của 1 người chơi cụ thể cho Web Admin.
 * Payload: { targetUid: string, serverId?: string }
 */
exports.getUserAnalyticsDetail = onCallSecure("getUserAnalyticsDetail", async (request) => {
  await requireStaffCaller(request);
  const data = request.data || {};
  const targetUid = String(data.targetUid || data.userId || "").trim();
  if (!targetUid) {
    throw new HttpsError("invalid-argument", "Thiếu targetUid người chơi.");
  }

  const db = admin.firestore();
  const userSnap = await db.collection("Users").doc(targetUid).get();
  if (!userSnap.exists) {
    throw new HttpsError("not-found", `Không tìm thấy người dùng ${targetUid}.`);
  }

  const masterUser = userSnap.data() || {};
  const requestedServerId = String(
      data.serverId || masterUser.LastServerId || "server-1",
  ).trim();
  const {serverId, shardDb} = await resolveShard(requestedServerId);

  const userDataCol = shardDb.collection("Users").doc(targetUid).collection("UserData");
  const [profSnap, walletSnap, progressSnap, statsSnap, heroesSnap, equipsSnap, logsSnap] =
    await Promise.all([
      userDataCol.doc("Profile").get(),
      userDataCol.doc("Wallet").get(),
      userDataCol.doc("Progress").get(),
      userDataCol.doc("Stats").get(),
      userDataCol.doc("Heroes").get(),
      userDataCol.doc("Equipments").get(),
      shardDb.collection("Users").doc(targetUid)
          .collection("ActivityLogs")
          .orderBy("CreatedAt", "desc")
          .limit(20)
          .get(),
    ]);

  const profile = profSnap.exists ? (profSnap.data() || {}) : {};
  const wallet = walletSnap.exists ? (walletSnap.data() || {}) : {};
  const progress = progressSnap.exists ? (progressSnap.data() || {}) : {};
  const stats = statsSnap.exists ? (statsSnap.data() || {}) : {};
  const heroes = heroesSnap.exists ? (heroesSnap.data() || {}) : {};
  const equips = equipsSnap.exists ? (equipsSnap.data() || {}) : {};

  let totalStars = 0;
  let clearedStagesCount = 0;
  const starsMap = progress.StarsWon || {};
  for (const v of Object.values(starsMap)) {
    const n = Number(v) || 0;
    if (n > 0) {
      clearedStagesCount++;
      totalStars += n;
    }
  }

  const heroCount = Object.values(heroes).filter((h) => h && typeof h === "object").length;
  const equipCount = Object.values(equips).filter((e) => e && typeof e === "object").length;

  const nowMs = Date.now();
  const createdMs = parseTimeMs(masterUser.CreatedAt);
  const lastActiveMs = Math.max(
      parseTimeMs(masterUser.LastLogin),
      parseTimeMs(stats.LastActiveAt),
      createdMs,
  );
  const accountAgeDays = createdMs > 0 ?
    Math.max(0, Math.floor((nowMs - createdMs) / DAY_MS)) :
    0;
  const daysSinceLastActive = lastActiveMs > 0 ?
    Math.max(0, Math.floor((nowMs - lastActiveMs) / DAY_MS)) :
    0;

  let lifecycleSegment = "Casual";
  if (masterUser.IsBanned || String(masterUser.Status || "").toLowerCase() === "banned") {
    lifecycleSegment = "Banned";
  } else if (createdMs > 0 && nowMs - createdMs <= 7 * DAY_MS) {
    lifecycleSegment = "New7d";
  } else if (lastActiveMs > 0 && nowMs - lastActiveMs <= 7 * DAY_MS) {
    lifecycleSegment = (Number(stats.TotalActions) || 0) >= 10 ? "ActiveCore" : "Casual";
  } else if (lastActiveMs > 0 && nowMs - lastActiveMs <= 14 * DAY_MS) {
    lifecycleSegment = "AtRisk7to14d";
  } else {
    lifecycleSegment = "Churned14dPlus";
  }

  const recentLogs = [];
  logsSnap.forEach((docSnap) => recentLogs.push(docSnap.data() || {}));

  const todayKey = getVietnamDateKey(nowMs);
  const totalPlaytimeSeconds = Math.max(
      0,
      Math.trunc(Number(stats.TotalPlaytimeSeconds) || 0),
  );
  const totalSessions = Math.max(
      0,
      Math.trunc(Number(stats.TotalSessions) || 0),
  );
  const longestSessionSec = Math.max(
      0,
      Math.trunc(Number(stats.LongestSessionSeconds) || 0),
  );
  const todayPlaytimeSec = stats.TodayPlaytimeDate === todayKey ?
    Math.max(0, Math.trunc(Number(stats.TodayPlaytimeSeconds) || 0)) :
    0;
  const userFpsSum = Number(stats.FpsWeightedSum) || 0;
  const userFpsWeight = Number(stats.FpsWeightSeconds) || 0;
  const userAvgFps = userFpsWeight > 0 ?
    Math.round((userFpsSum / userFpsWeight) * 10) / 10 :
    0;
  const userLastFps = Number(stats.LastFps) > 0 ?
    Math.round(Number(stats.LastFps) * 10) / 10 :
    0;
  const userAvgFpsByPlatform = {};
  const rawFpsByPlat = (stats.FpsByPlatform && typeof stats.FpsByPlatform === "object") ?
    stats.FpsByPlatform :
    {};
  for (const [rawP, pObj] of Object.entries(rawFpsByPlat)) {
    const pk = normalizePlatformKey(rawP);
    if (!pk || !pObj || typeof pObj !== "object") continue;
    const wSec = Number(pObj.WeightSeconds) || 0;
    const wSum = Number(pObj.WeightedSum) || 0;
    if (wSec > 0 && wSum > 0) {
      userAvgFpsByPlatform[pk] = Math.round((wSum / wSec) * 10) / 10;
    }
  }

  return {
    success: true,
    targetUid,
    serverId,
    masterUser: {
      UserId: masterUser.UserId || targetUid,
      Username: masterUser.Username || "",
      Email: masterUser.Email || "",
      Provider: masterUser.Provider || "Email",
      Role: masterUser.Role || "player",
      Status: masterUser.Status || "active",
      IsBanned: Boolean(masterUser.IsBanned),
      CreatedAt: masterUser.CreatedAt || "",
      LastLogin: masterUser.LastLogin || "",
      LinkedAt: masterUser.LinkedAt || "",
      LastServerId: masterUser.LastServerId || serverId,
    },
    analyticsMeta: {
      accountAgeDays,
      daysSinceLastActive,
      lifecycleSegment,
      heroCount,
      equipCount,
      clearedStagesCount,
      totalStars,
      completedTutorialsCount: Array.isArray(progress.CompletedTutorials) ?
        progress.CompletedTutorials.length :
        0,
      totalPlaytimeSeconds,
      totalPlaytimeMinutes: Math.round((totalPlaytimeSeconds / 60) * 10) / 10,
      totalSessions,
      avgSessionMinutes: totalSessions > 0 ?
        Math.round((totalPlaytimeSeconds / totalSessions / 60) * 10) / 10 :
        0,
      longestSessionMinutes: Math.round((longestSessionSec / 60) * 10) / 10,
      todayPlaytimeMinutes: Math.round((todayPlaytimeSec / 60) * 10) / 10,
      lastPlatform: normalizePlatformKey(stats.LastPlatform) || "",
      platformsUsed: Array.isArray(stats.PlatformsUsed) ? stats.PlatformsUsed : [],
      avgFps: userAvgFps,
      lastFps: userLastFps,
      avgFpsByPlatform: userAvgFpsByPlatform,
    },
    profile,
    wallet,
    progress,
    stats,
    recentLogs,
  };
});

/**
 * 5. Callable: Ghi nhận nhịp thời gian chơi (Heartbeat) từ Unity Client.
 * Payload: { serverId?: string, sessionId: string, deltaSeconds: number, platform?: string }
 */
exports.recordPlaytimeHeartbeat = onCallSecure("recordPlaytimeHeartbeat", async (request) => {
  if (!request.auth || !request.auth.uid) {
    throw new HttpsError(
        "unauthenticated",
        "Yêu cầu đăng nhập trước khi ghi nhận thời gian chơi.",
    );
  }

  const uid = request.auth.uid;
  const data = request.data || {};
  const nowMs = Date.now();
  const nowIso = new Date(nowMs).toISOString();
  const dateKey = getVietnamDateKey(nowMs);

  const rawDelta = Math.max(
      0,
      Math.min(600, Math.trunc(Number(data.deltaSeconds) || 0)),
  );
  if (rawDelta <= 0) {
    return {
      success: true,
      acceptedSeconds: 0,
      skipped: true,
    };
  }

  const sessionId = String(data.sessionId || "").trim().slice(0, 64) ||
    `sess_${nowMs}`;
  const rawPlatform = String(data.platform || data.rawPlatform || "").trim().slice(0, 32);
  const platformKey = normalizePlatformKey(rawPlatform) ||
    (rawPlatform ? "other" : "");
  const rawFps = Number(data.avgFps);
  const hasValidFps = Number.isFinite(rawFps) && rawFps > 0 && rawFps <= 300;
  const cleanFps = hasValidFps ? Math.round(rawFps * 10) / 10 : 0;
  const rawFpsSampleSec = Math.max(0, Math.min(600, Math.trunc(Number(data.fpsSampleSeconds) || 0)));
  const {serverId, shardDb} = await resolveShard(data.serverId);

  const statsRef = shardDb
      .collection("Users")
      .doc(uid)
      .collection("UserData")
      .doc("Stats");

  const txResult = await shardDb.runTransaction(async (tx) => {
    const statsSnap = await tx.get(statsRef);
    const prev = statsSnap.exists ? (statsSnap.data() || {}) : {};
    const prevSessionId = String(prev.LastPlaytimeSessionId || "");
    const lastHbMs = parseTimeMs(prev.LastPlaytimeHeartbeatAt);

    let acceptedDelta = rawDelta;
    if (prevSessionId === sessionId && lastHbMs > 0) {
      const maxWallDelta = Math.max(0, Math.ceil((nowMs - lastHbMs) / 1000) + 5);
      acceptedDelta = Math.min(acceptedDelta, maxWallDelta);
    }

    if (acceptedDelta <= 0) {
      return {
        acceptedDelta: 0,
        fpsWeightSeconds: 0,
        isNewSession: false,
        totalPlaytimeSeconds: Math.max(0, Math.trunc(Number(prev.TotalPlaytimeSeconds) || 0)),
        totalSessions: Math.max(0, Math.trunc(Number(prev.TotalSessions) || 0)),
        currentSessionSeconds: Math.max(0, Math.trunc(Number(prev.CurrentSessionSeconds) || 0)),
        todayPlaytimeSeconds: prev.TodayPlaytimeDate === dateKey ?
          Math.max(0, Math.trunc(Number(prev.TodayPlaytimeSeconds) || 0)) :
          0,
        avgFps: Number(prev.AvgFps) || 0,
      };
    }

    const isNewSession = sessionId !== prevSessionId;
    const newTotalPlaytime = Math.max(
        0,
        Math.trunc(Number(prev.TotalPlaytimeSeconds) || 0),
    ) + acceptedDelta;
    const newTotalSessions = Math.max(
        0,
        Math.trunc(Number(prev.TotalSessions) || 0),
    ) + (isNewSession ? 1 : 0);
    const prevCurSess = Math.max(
        0,
        Math.trunc(Number(prev.CurrentSessionSeconds) || 0),
    );
    const newCurrentSessionSec = isNewSession ?
      acceptedDelta :
      (prevCurSess + acceptedDelta);
    const newLongestSessionSec = Math.max(
        Math.max(0, Math.trunc(Number(prev.LongestSessionSeconds) || 0)),
        newCurrentSessionSec,
    );
    const newAvgSessionSec = newTotalSessions > 0 ?
      Math.round(newTotalPlaytime / newTotalSessions) :
      0;
    const prevTodaySec = prev.TodayPlaytimeDate === dateKey ?
      Math.max(0, Math.trunc(Number(prev.TodayPlaytimeSeconds) || 0)) :
      0;
    const newTodayPlaytimeSec = prevTodaySec + acceptedDelta;

    const fpsWeightSeconds = hasValidFps ?
      Math.max(1, Math.min(acceptedDelta, rawFpsSampleSec > 0 ? rawFpsSampleSec : acceptedDelta)) :
      0;
    const prevFpsSum = Number(prev.FpsWeightedSum) || 0;
    const prevFpsWeight = Number(prev.FpsWeightSeconds) || 0;
    const newFpsSum = hasValidFps ?
      Math.round((prevFpsSum + cleanFps * fpsWeightSeconds) * 10) / 10 :
      prevFpsSum;
    const newFpsWeight = hasValidFps ? (prevFpsWeight + fpsWeightSeconds) : prevFpsWeight;
    const newAvgFps = newFpsWeight > 0 ?
      Math.round((newFpsSum / newFpsWeight) * 10) / 10 :
      0;

    const statsPatch = {
      TotalPlaytimeSeconds: newTotalPlaytime,
      TotalSessions: newTotalSessions,
      CurrentSessionSeconds: newCurrentSessionSec,
      LongestSessionSeconds: newLongestSessionSec,
      AvgSessionSeconds: newAvgSessionSec,
      TodayPlaytimeSeconds: newTodayPlaytimeSec,
      TodayPlaytimeDate: dateKey,
      LastPlaytimeSessionId: sessionId,
      LastPlaytimeHeartbeatAt: nowIso,
      LastActiveAt: nowIso,
      LastActiveDate: dateKey,
    };
    if (platformKey) {
      statsPatch.LastPlatform = platformKey;
      statsPatch.PlatformsUsed = FieldValue.arrayUnion(platformKey);
      const prevPlatPlayMap = (prev.PlaytimeByPlatform && typeof prev.PlaytimeByPlatform === "object") ?
        prev.PlaytimeByPlatform :
        {};
      const prevPlatSec = Math.max(0, Math.trunc(Number(prevPlatPlayMap[platformKey]) || 0));
      statsPatch.PlaytimeByPlatform = {
        [platformKey]: prevPlatSec + acceptedDelta,
      };
    }
    if (hasValidFps && fpsWeightSeconds > 0) {
      statsPatch.FpsWeightedSum = newFpsSum;
      statsPatch.FpsWeightSeconds = newFpsWeight;
      statsPatch.AvgFps = newAvgFps;
      statsPatch.LastFps = cleanFps;

      if (platformKey) {
        const prevFpsByPlat = (prev.FpsByPlatform && typeof prev.FpsByPlatform === "object") ?
          prev.FpsByPlatform :
          {};
        const prevPlatFps = (prevFpsByPlat[platformKey] && typeof prevFpsByPlat[platformKey] === "object") ?
          prevFpsByPlat[platformKey] :
          {};
        const newPlatSum = Math.round(
            ((Number(prevPlatFps.WeightedSum) || 0) + cleanFps * fpsWeightSeconds) * 10,
        ) / 10;
        const newPlatWeight = (Number(prevPlatFps.WeightSeconds) || 0) + fpsWeightSeconds;
        statsPatch.FpsByPlatform = {
          [platformKey]: {
            WeightedSum: newPlatSum,
            WeightSeconds: newPlatWeight,
            AvgFps: newPlatWeight > 0 ? Math.round((newPlatSum / newPlatWeight) * 10) / 10 : 0,
            LastFps: cleanFps,
          },
        };
      }
    }

    tx.set(statsRef, statsPatch, {merge: true});

    return {
      acceptedDelta,
      fpsWeightSeconds,
      isNewSession,
      totalPlaytimeSeconds: newTotalPlaytime,
      totalSessions: newTotalSessions,
      currentSessionSeconds: newCurrentSessionSec,
      todayPlaytimeSeconds: newTodayPlaytimeSec,
      avgFps: newAvgFps,
    };
  });

  if (txResult.acceptedDelta > 0) {
    await recordPlaytimeAnalytics({
      uid,
      serverId,
      deltaSeconds: txResult.acceptedDelta,
      isNewSession: txResult.isNewSession,
      platform: platformKey,
      avgFps: cleanFps,
      fpsWeightSeconds: txResult.fpsWeightSeconds,
    });
  }

  return {
    success: true,
    serverId,
    sessionId,
    platform: platformKey,
    acceptedSeconds: txResult.acceptedDelta,
    isNewSession: txResult.isNewSession,
    totalPlaytimeSeconds: txResult.totalPlaytimeSeconds,
    totalSessions: txResult.totalSessions,
    currentSessionSeconds: txResult.currentSessionSeconds,
    todayPlaytimeSeconds: txResult.todayPlaytimeSeconds,
    avgFps: txResult.avgFps,
  };
});
