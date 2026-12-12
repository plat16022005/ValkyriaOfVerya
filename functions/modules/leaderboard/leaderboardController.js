const {HttpsError} = require("firebase-functions/v2/https");
const {onCallSecure} = require("../shared/secureCall");
const logger = require("firebase-functions/logger");
const {resolveShard} = require("../shared/serverGuard");
const {
  DEFAULT_HERO_ID,
  formatNumber,
  resolveHeroDisplayName,
  syncPlayerLeaderboardSummary,
  backfillServerLeaderboardSummary,
} = require("./leaderboardSync");

const SUMMARY_RAM_TTL_MS = 30 * 1000;
const SNAPSHOT_TTL_MS = 120 * 1000;
const ARENA_RAM_TTL_MS = 15 * 1000;
const TOP_CACHE_LIMIT = 50;

const VALID_CATEGORIES = new Set([
  "level",
  "combat_power",
  "story",
  "arena",
  "strongest_valkyria",
]);

const SUMMARY_CATEGORIES = [
  "level",
  "combat_power",
  "story",
  "strongest_valkyria",
];

const SORT_FIELD_BY_CATEGORY = {
  level: "LevelSortKey",
  combat_power: "CombatPowerSortKey",
  story: "StorySortKey",
  strongest_valkyria: "BestHeroSortKey",
};

const summaryRamCache = new Map();
const arenaRamCache = new Map();
const backfilledShards = new Set();

/**
 * Bắt buộc người gọi phải đăng nhập Firebase Auth và trả về UID thật.
 * @param {object} request Yêu cầu Callable
 * @return {string} UID người chơi
 */
function requireUid(request) {
  if (!request.auth || !request.auth.uid) {
    throw new HttpsError(
        "unauthenticated",
        "Yêu cầu đăng nhập trước khi xem Bảng Xếp Hạng.",
    );
  }
  return request.auth.uid;
}

/**
 * Chuyển đổi 1 bản ghi trong Leaderboards/Summary/Rankings thành Entry cho client.
 * @param {object} docData Dữ liệu document summary
 * @param {number} rank Thứ hạng hiển thị
 * @param {string} category Danh mục BXH
 * @param {boolean} isCurrentUser Có phải người gọi hay không
 * @return {object} Entry chuẩn hóa trả về client
 */
function formatSummaryDoc(docData, rank, category, isCurrentUser) {
  const p = docData || {};
  const userId = String(p.UserId || "");
  const playerName = String(p.PlayerName || "Valkyrie");
  const level = Math.max(1, Math.trunc(Number(p.Level) || 1));
  const exp = Math.max(0, Math.trunc(Number(p.Exp) || 0));
  const avatarHeroId = String(p.AvatarHeroId || DEFAULT_HERO_ID);
  const avatarId = String(p.AvatarId || "avatar_hitomi_01");
  const combatPower = Math.max(0, Math.round(Number(p.CombatPower) || 0));
  const stageLabel = String(p.StageLabel || "1-1");
  const stageOrder = Math.max(1001, Math.trunc(Number(p.StageOrder) || 1001));
  const totalStars = Math.max(0, Math.trunc(Number(p.TotalStars) || 0));
  const clearedCount = Math.max(0, Math.trunc(Number(p.ClearedCount) || 0));

  if (category === "level") {
    return {
      rank,
      userId,
      playerName,
      level,
      avatarHeroId,
      avatarId,
      primaryScore: level,
      secondaryScore: combatPower,
      metricDisplay: `Lv.${level}`,
      subtitleText:
        `EXP ${formatNumber(exp)} · Lực chiến ${formatNumber(combatPower)}`,
      heroId: "",
      heroName: "",
      heroLevel: 0,
      heroStar: 0,
      heroQuality: 0,
      stageLabel,
      totalStars,
      wins: 0,
      losses: 0,
      isCurrentUser: Boolean(isCurrentUser),
    };
  }

  if (category === "story") {
    return {
      rank,
      userId,
      playerName,
      level,
      avatarHeroId,
      avatarId,
      primaryScore: stageOrder,
      secondaryScore: totalStars,
      metricDisplay: `Ải ${stageLabel}`,
      subtitleText:
        `Lv.${level} · ★ ${totalStars} Sao · ${clearedCount} ải đã vượt`,
      heroId: "",
      heroName: "",
      heroLevel: 0,
      heroStar: 0,
      heroQuality: 0,
      stageLabel,
      totalStars,
      wins: 0,
      losses: 0,
      isCurrentUser: Boolean(isCurrentUser),
    };
  }

  if (category === "strongest_valkyria") {
    const heroId = String(p.BestHeroId || avatarHeroId || DEFAULT_HERO_ID);
    const heroName = String(
        p.BestHeroName || resolveHeroDisplayName(heroId, null),
    );
    const heroCp = Math.max(0, Math.round(Number(p.BestHeroCp) || 0));
    const heroLevel = Math.max(1, Math.trunc(Number(p.BestHeroLevel) || 1));
    const heroStar = Math.max(1, Math.trunc(Number(p.BestHeroStar) || 1));
    const heroQuality = Math.max(0, Math.trunc(Number(p.BestHeroQuality) || 0));

    return {
      rank,
      userId,
      playerName,
      level,
      avatarHeroId: heroId,
      avatarId,
      primaryScore: heroCp,
      secondaryScore: heroStar,
      metricDisplay: formatNumber(heroCp),
      subtitleText:
        `Chủ sở hữu: ${playerName} (Lv.${level}) · ★${heroStar} · Lv.${heroLevel}`,
      heroId,
      heroName,
      heroLevel,
      heroStar,
      heroQuality,
      stageLabel: "",
      totalStars: 0,
      wins: 0,
      losses: 0,
      isCurrentUser: Boolean(isCurrentUser),
    };
  }

  // Mặc định: combat_power
  return {
    rank,
    userId,
    playerName,
    level,
    avatarHeroId,
    avatarId,
    primaryScore: combatPower,
    secondaryScore: level,
    metricDisplay: formatNumber(combatPower),
    subtitleText: `Cấp ${level} · Ải ${stageLabel} · ★ ${totalStars} Sao`,
    heroId: "",
    heroName: "",
    heroLevel: 0,
    heroStar: 0,
    heroQuality: 0,
    stageLabel,
    totalStars,
    wins: 0,
    losses: 0,
    isCurrentUser: Boolean(isCurrentUser),
  };
}

/**
 * Ánh xạ 1 document từ Leaderboards/Arena/Rankings thành Entry cho client.
 * @param {string} docId ID document
 * @param {object} d Dữ liệu document
 * @param {boolean} isCurrentUser Có phải người gọi hay không
 * @return {object} Entry đấu trường chuẩn hóa
 */
function mapArenaDoc(docId, d, isCurrentUser) {
  const data = d || {};
  const uid = String(data.UserId || docId);
  const rank = Math.max(1, Math.trunc(Number(data.Rank) || 1));
  const cp = Math.max(0, Math.round(Number(data.ArenaCombatPower) || 0));
  const wins = Math.max(0, Math.trunc(Number(data.Wins) || 0));
  const losses = Math.max(0, Math.trunc(Number(data.Losses) || 0));
  const level = Math.max(1, Math.trunc(Number(data.Level) || 1));
  const team = Array.isArray(data.ArenaTeam) ? data.ArenaTeam : [];
  let avatarHeroId = String(data.AvatarHeroId || "");
  if (!avatarHeroId && team.length > 0 && team[0]) {
    avatarHeroId = String(team[0].HeroId || team[0].heroId || "");
  }
  if (!avatarHeroId) avatarHeroId = DEFAULT_HERO_ID;

  return {
    rank,
    userId: uid,
    playerName: String(data.InGameName || "Valkyrie"),
    level,
    avatarHeroId,
    avatarId: "",
    primaryScore: cp,
    secondaryScore: rank,
    metricDisplay: `Hạng #${rank}`,
    subtitleText:
      `Lv.${level} · LC ${formatNumber(cp)} · Thắng ${wins} / Bại ${losses}`,
    heroId: "",
    heroName: "",
    heroLevel: 0,
    heroStar: 0,
    heroQuality: 0,
    stageLabel: "",
    totalStars: 0,
    wins,
    losses,
    isCurrentUser: Boolean(isCurrentUser),
  };
}

/**
 * Xây dựng dữ liệu Bảng Xếp Hạng Đấu Trường (kèm RAM cache 15 giây cho Top 50).
 * @param {string} serverId Mã shard máy chủ
 * @param {object} shardDb Firestore shard instance
 * @param {string} callerUid UID người gọi
 * @param {number} limit Giới hạn số dòng trả về
 * @return {Promise<{totalPlayers: number, entries: Array, myEntry: object|null}>} Kết quả
 */
async function buildArenaLeaderboard(serverId, shardDb, callerUid, limit) {
  const rankingsCol = shardDb
      .collection("Leaderboards")
      .doc("Arena")
      .collection("Rankings");

  const now = Date.now();
  let cached = arenaRamCache.get(serverId);
  if (!cached || now - cached.updatedAtMs >= ARENA_RAM_TTL_MS) {
    const snap = await rankingsCol
        .orderBy("Rank", "asc")
        .limit(TOP_CACHE_LIMIT)
        .get();
    const rawEntries = [];
    snap.forEach((doc) => {
      rawEntries.push(mapArenaDoc(doc.id, doc.data(), false));
    });
    cached = {
      updatedAtMs: now,
      rawEntries,
    };
    arenaRamCache.set(serverId, cached);
  }

  let myEntry = null;
  const entries = [];
  for (let i = 0; i < cached.rawEntries.length; i++) {
    const raw = cached.rawEntries[i];
    const isMe = raw.userId === callerUid;
    const item = Object.assign({}, raw, {isCurrentUser: isMe});
    if (i < limit) {
      entries.push(item);
    }
    if (isMe) {
      myEntry = item;
    }
  }

  if (!myEntry) {
    const mySnap = await rankingsCol.doc(callerUid).get();
    if (mySnap.exists) {
      myEntry = mapArenaDoc(mySnap.id, mySnap.data(), true);
    }
  }

  return {
    totalPlayers: Math.max(entries.length, myEntry ? myEntry.rank : 0),
    entries,
    myEntry,
  };
}

/**
 * Bảo đảm shard đã chạy backfill bảng Summary ít nhất 1 lần sau khi deploy.
 * @param {string} serverId Mã shard máy chủ
 * @param {object} shardDb Firestore shard instance
 * @return {Promise<void>}
 */
async function ensureShardBackfilled(serverId, shardDb) {
  if (backfilledShards.has(serverId)) return;

  const metaRef = shardDb.collection("Leaderboards").doc("Summary");
  const metaSnap = await metaRef.get();
  const metaData = (metaSnap.exists && metaSnap.data()) || {};
  if (!metaSnap.exists || !metaData.backfilledV1) {
    const res = await backfillServerLeaderboardSummary(shardDb);
    logger.info(
        `[getLeaderboard] Đã tự động backfill Summary cho ${serverId}: ${res.totalSynced} người chơi`,
    );
  }
  backfilledShards.add(serverId);
}

/**
 * Lấy Top 50 đã cache cho danh mục tổng hợp qua 3 lớp: RAM (30s) -> Snapshot doc (120s) -> Query Top 50 + count().
 * @param {string} serverId Mã shard máy chủ
 * @param {object} shardDb Firestore shard instance
 * @param {string} category Danh mục BXH tổng hợp
 * @return {Promise<{rawEntries: Array, totalPlayers: number, updatedAtUtc: string}>} Dữ liệu Top 50
 */
async function loadTopSummaryEntries(serverId, shardDb, category) {
  const ramKey = `${serverId}:${category}`;
  const now = Date.now();

  // Lớp 1: RAM cache 30s
  const ramHit = summaryRamCache.get(ramKey);
  if (ramHit && now - ramHit.updatedAtMs < SUMMARY_RAM_TTL_MS) {
    return ramHit;
  }

  // Lớp 2: Firestore Cache doc 120s (1 read)
  const cacheDocRef = shardDb
      .collection("Leaderboards")
      .doc(`Cache_${category}`);
  const cacheSnap = await cacheDocRef.get();
  if (cacheSnap.exists) {
    const cacheData = cacheSnap.data() || {};
    const ageMs = now - Number(cacheData.updatedAtMs || 0);
    if (ageMs >= 0 &&
        ageMs < SNAPSHOT_TTL_MS &&
        Array.isArray(cacheData.rawEntries)) {
      const fromDoc = {
        updatedAtMs: Number(cacheData.updatedAtMs),
        updatedAtUtc: String(
            cacheData.updatedAtUtc || new Date().toISOString(),
        ),
        totalPlayers: Math.max(
            cacheData.rawEntries.length,
            Math.trunc(Number(cacheData.totalPlayers) || 0),
        ),
        rawEntries: cacheData.rawEntries,
      };
      summaryRamCache.set(ramKey, fromDoc);
      return fromDoc;
    }
  }

  // Lớp 3: Query Top 50 single-field + count() khi cache hết hạn
  const sortField = SORT_FIELD_BY_CATEGORY[category];
  const summaryCol = shardDb
      .collection("Leaderboards")
      .doc("Summary")
      .collection("Rankings");

  const [topSnap, countSnap] = await Promise.all([
    summaryCol.orderBy(sortField, "desc").limit(TOP_CACHE_LIMIT).get(),
    summaryCol.count().get(),
  ]);

  const rawEntries = [];
  let rankCounter = 0;
  topSnap.forEach((doc) => {
    const d = doc.data() || {};
    if (category === "strongest_valkyria" &&
        (!d.HasBestHero || !(Number(d.BestHeroCp) > 0))) {
      return;
    }
    rankCounter += 1;
    rawEntries.push(formatSummaryDoc(d, rankCounter, category, false));
  });

  const totalCount = countSnap && countSnap.data ?
    Math.trunc(Number(countSnap.data().count) || 0) :
    rawEntries.length;
  const totalPlayers = Math.max(rawEntries.length, totalCount);
  const updatedAtUtc = new Date(now).toISOString();

  const payload = {
    updatedAtMs: now,
    updatedAtUtc,
    totalPlayers,
    rawEntries,
  };

  summaryRamCache.set(ramKey, payload);
  await cacheDocRef.set({
    category,
    updatedAtMs: now,
    updatedAtUtc,
    totalPlayers,
    rawEntries,
  });

  return payload;
}

/**
 * Lấy BXH cho 4 danh mục tổng hợp bằng Summary + Snapshot + Aggregate count().
 * @param {string} serverId Mã shard máy chủ
 * @param {object} shardDb Firestore shard instance
 * @param {string} callerUid UID người gọi
 * @param {string} category Danh mục BXH
 * @param {number} limit Số dòng tối đa trả về
 * @return {Promise<{totalPlayers: number, entries: Array, myEntry: object|null, updatedAtUtc: string}>} Kết quả
 */
async function buildSummaryLeaderboard(
    serverId, shardDb, callerUid, category, limit) {
  await ensureShardBackfilled(serverId, shardDb);

  const cachedTop = await loadTopSummaryEntries(serverId, shardDb, category);
  const entries = [];
  let myEntry = null;

  for (let i = 0; i < cachedTop.rawEntries.length; i++) {
    const raw = cachedTop.rawEntries[i];
    const isMe = raw.userId === callerUid;
    const cloned = Object.assign({}, raw, {isCurrentUser: isMe});
    if (i < limit) {
      entries.push(cloned);
    }
    if (isMe) {
      myEntry = cloned;
    }
  }

  let totalPlayers = cachedTop.totalPlayers;

  if (!myEntry) {
    const summaryCol = shardDb
        .collection("Leaderboards")
        .doc("Summary")
        .collection("Rankings");
    const mySnap = await summaryCol.doc(callerUid).get();
    let callerSummary = mySnap.exists ? mySnap.data() : null;
    if (!callerSummary) {
      callerSummary = await syncPlayerLeaderboardSummary(
          shardDb, callerUid, null, {force: true, serverId});
    }

    if (callerSummary) {
      const sortField = SORT_FIELD_BY_CATEGORY[category];
      const mySortKey = Number(callerSummary[sortField]) || 0;
      const higherSnap = await summaryCol
          .where(sortField, ">", mySortKey)
          .count()
          .get();
      const higherCount = higherSnap && higherSnap.data ?
        Math.trunc(Number(higherSnap.data().count) || 0) :
        0;
      const myRank = Math.max(1, higherCount + 1);
      myEntry = formatSummaryDoc(callerSummary, myRank, category, true);
      totalPlayers = Math.max(totalPlayers, myRank);
    }
  }

  return {
    totalPlayers,
    entries,
    myEntry,
    updatedAtUtc: cachedTop.updatedAtUtc,
  };
}

/**
 * Cloud Function lấy Bảng Xếp Hạng tổng hợp trên máy chủ hiện tại.
 * Hỗ trợ 5 mục: level, combat_power, story, arena, strongest_valkyria.
 */
exports.getLeaderboard = onCallSecure("getLeaderboard", async (request) => {
  const callerUid = requireUid(request);
  const data = request.data || {};
  const rawCategory = String(data.category || "combat_power")
      .trim()
      .toLowerCase();
  const category = VALID_CATEGORIES.has(rawCategory) ?
    rawCategory :
    "combat_power";
  const limit = Math.max(1, Math.min(50, Math.trunc(Number(data.limit) || 50)));

  const {serverId, shardDb} = await resolveShard(data.serverId);

  try {
    if (category === "arena") {
      const arenaResult = await buildArenaLeaderboard(
          serverId, shardDb, callerUid, limit);
      logger.info(
          `[getLeaderboard] (${serverId}) category=arena entries=${arenaResult.entries.length}`,
      );
      return {
        success: true,
        category,
        updatedAtUtc: new Date().toISOString(),
        totalPlayers: arenaResult.totalPlayers,
        entries: arenaResult.entries,
        myEntry: arenaResult.myEntry,
      };
    }

    const summaryResult = await buildSummaryLeaderboard(
        serverId, shardDb, callerUid, category, limit);
    logger.info(
        `[getLeaderboard] (${serverId}) category=${category} total=${summaryResult.totalPlayers} returned=${summaryResult.entries.length}`,
    );

    return {
      success: true,
      category,
      updatedAtUtc: summaryResult.updatedAtUtc,
      totalPlayers: summaryResult.totalPlayers,
      entries: summaryResult.entries,
      myEntry: summaryResult.myEntry,
    };
  } catch (error) {
    logger.error(`[getLeaderboard] Lỗi (${category}): ${error.message}`);
    if (error instanceof HttpsError) throw error;
    throw new HttpsError(
        "internal",
        error.message || "Không thể tải Bảng Xếp Hạng.",
    );
  }
});

/**
 * Cloud Function dành cho Admin/Manager để ép đồng bộ lại toàn bộ Summary và xóa cache BXH trên 1 shard.
 */
exports.rebuildLeaderboardSummary = onCallSecure("rebuildLeaderboardSummary", async (request) => {
  requireUid(request);
  const role = String(
      (request.auth && request.auth.token && request.auth.token.role) || "",
  ).trim().toLowerCase();
  if (role !== "admin" && role !== "manager") {
    throw new HttpsError(
        "permission-denied",
        "Chỉ Admin hoặc Manager mới được phép đồng bộ lại Bảng Xếp Hạng.",
    );
  }

  const data = request.data || {};
  const {serverId, shardDb} = await resolveShard(data.serverId);

  try {
    const res = await backfillServerLeaderboardSummary(shardDb, data.maxUsers);

    await Promise.all(
        SUMMARY_CATEGORIES.map((cat) =>
          shardDb.collection("Leaderboards").doc(`Cache_${cat}`).delete(),
        ),
    );

    for (let i = 0; i < SUMMARY_CATEGORIES.length; i++) {
      summaryRamCache.delete(`${serverId}:${SUMMARY_CATEGORIES[i]}`);
    }
    arenaRamCache.delete(serverId);
    backfilledShards.add(serverId);

    logger.info(
        `[rebuildLeaderboardSummary] (${serverId}) đã đồng bộ ${res.totalSynced} người chơi.`,
    );
    return {
      success: true,
      serverId,
      totalSynced: res.totalSynced,
    };
  } catch (error) {
    logger.error(`[rebuildLeaderboardSummary] Lỗi (${serverId}): ${error.message}`);
    if (error instanceof HttpsError) throw error;
    throw new HttpsError(
        "internal",
        error.message || "Không thể đồng bộ lại Bảng Xếp Hạng.",
    );
  }
});
