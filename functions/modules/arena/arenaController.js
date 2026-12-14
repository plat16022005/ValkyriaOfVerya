const {HttpsError} = require("firebase-functions/v2/https");
const {onCallSecure} = require("../shared/secureCall");
const logger = require("firebase-functions/logger");
const {resolveShard} = require("../shared/serverGuard");
const {computeTeamCombatPower} = require("../shared/combatPower");
const {
  recordPlayerActivityInTx,
  recordPlayerActivityInBatch,
} = require("../shared/playerLogger");
const {trackGameplayEvent} = require("../analytics/analyticsTracker");

const MAX_DAILY_ATTEMPTS = 10;
const MAX_TEAM_SIZE = 5;
const DEFAULT_HERO_ID = "hero_hitomi";
const DEFAULT_SLOT_INDEX = 4;
const ARENA_VICTORY_GOLD_REWARD = 20000;
const ARENA_TOP_LIMIT = 50;
const ARENA_NEARBY_ABOVE = 10;
const ARENA_NEARBY_BELOW = 5;
const ARENA_TOP_RAM_TTL_MS = 15 * 1000;
const arenaTopRamCache = new Map();

/**
 * Bắt buộc người gọi phải đăng nhập Firebase Auth và trả về UID thật.
 * @param {object} request Yêu cầu Callable
 * @param {string} label Mô tả hành động
 * @return {string} UID người chơi
 */
function requireUid(request, label) {
  if (!request.auth || !request.auth.uid) {
    throw new HttpsError(
        "unauthenticated",
        `Yêu cầu đăng nhập trước khi ${label}.`,
    );
  }
  return request.auth.uid;
}

/**
 * Trả về khóa ngày UTC hiện tại (YYYY-MM-DD) để reset lượt đấu trường hàng ngày.
 * @return {string} Chuỗi ngày UTC
 */
function getTodayUtcKey() {
  return new Date().toISOString().slice(0, 10);
}

/**
 * So sánh 2 đội hình ArenaTeam theo danh sách HeroId và SlotIndex.
 * @param {Array} a Đội hình thứ nhất
 * @param {Array} b Đội hình thứ hai
 * @return {boolean} True nếu giống nhau hoàn toàn
 */
function isSameArenaTeam(a, b) {
  const arrA = Array.isArray(a) ? a : [];
  const arrB = Array.isArray(b) ? b : [];
  if (arrA.length !== arrB.length) return false;
  for (let i = 0; i < arrA.length; i++) {
    const itemA = arrA[i] || {};
    const itemB = arrB[i] || {};
    const heroA = String(itemA.HeroId || itemA.heroId || "").trim();
    const heroB = String(itemB.HeroId || itemB.heroId || "").trim();
    const slotA = Math.trunc(
        Number(itemA.SlotIndex !== undefined ? itemA.SlotIndex : itemA.slotIndex) || 0,
    );
    const slotB = Math.trunc(
        Number(itemB.SlotIndex !== undefined ? itemB.SlotIndex : itemB.slotIndex) || 0,
    );
    if (heroA !== heroB || slotA !== slotB) return false;
  }
  return true;
}

/**
 * Nạp Top 50 Đấu Trường với RAM cache 15 giây theo từng shard máy chủ.
 * @param {string} serverId Mã shard máy chủ
 * @param {object} rankingsCol Collection Leaderboards/Arena/Rankings
 * @return {Promise<Array<object>>} Danh sách Top 50 đã chuẩn hóa
 */
async function loadArenaTopEntries(serverId, rankingsCol) {
  const now = Date.now();
  const cached = arenaTopRamCache.get(serverId);
  if (cached && now - cached.updatedAtMs < ARENA_TOP_RAM_TTL_MS) {
    return cached.entries;
  }

  const topSnap = await rankingsCol
      .orderBy("Rank", "asc")
      .limit(ARENA_TOP_LIMIT)
      .get();
  const entries = [];
  topSnap.forEach((doc) => {
    entries.push(formatRankingEntry(doc.id, doc.data()));
  });

  arenaTopRamCache.set(serverId, {
    updatedAtMs: now,
    entries,
  });
  return entries;
}

/**
 * Chuẩn hóa danh sách vị trí đội hình 3x3 (tối đa 5 tướng, SlotIndex 0..8, không trùng).
 * @param {Array} arr Mảng thô từ client hoặc Firestore
 * @return {Array<{HeroId: string, SlotIndex: number}>} Đội hình đã chuẩn hóa
 */
function sanitizeTeam(arr) {
  if (!Array.isArray(arr)) return [];
  const seenHeroes = new Set();
  const seenSlots = new Set();
  const result = [];

  for (let i = 0; i < arr.length; i++) {
    const item = arr[i];
    if (!item || typeof item !== "object") continue;
    const heroId = String(item.HeroId || item.heroId || "").trim();
    const rawSlot = item.SlotIndex !== undefined ? item.SlotIndex : item.slotIndex;
    const slotIndex = Number(rawSlot);

    if (!heroId || !Number.isFinite(slotIndex)) continue;
    const clampedSlot = Math.trunc(slotIndex);
    if (clampedSlot < 0 || clampedSlot > 8) continue;
    if (seenHeroes.has(heroId.toLowerCase())) continue;
    if (seenSlots.has(clampedSlot)) continue;

    seenHeroes.add(heroId.toLowerCase());
    seenSlots.add(clampedSlot);
    result.push({
      HeroId: heroId,
      SlotIndex: clampedSlot,
    });

    if (result.length >= MAX_TEAM_SIZE) break;
  }

  return result;
}

/**
 * Tìm khóa heroId khớp trong UserData/Heroes (hỗ trợ không phân biệt hoa thường).
 * @param {object} heroesData Nội dung UserData/Heroes
 * @param {string} heroId Mã tướng cần tìm
 * @return {string|null} Khóa heroId thực tế hoặc null nếu chưa sở hữu
 */
function findOwnedHeroKey(heroesData, heroId) {
  if (!heroesData || typeof heroesData !== "object" || !heroId) return null;
  if (heroesData[heroId]) return heroId;
  const targetLower = String(heroId).trim().toLowerCase();
  const keys = Object.keys(heroesData);
  for (let i = 0; i < keys.length; i++) {
    const k = keys[i];
    if (k.toLowerCase() === targetLower && heroesData[k]) {
      return k;
    }
  }
  return null;
}

/**
 * Xác định đội hình Đấu trường mặc định (ưu tiên ArenaTeam hiện có, nếu rỗng thì setup Hitomi).
 * @param {object} heroesData Dữ liệu UserData/Heroes
 * @param {object} existingFormation Dữ liệu UserData/Formation hoặc Ranking
 * @return {Array<{HeroId: string, SlotIndex: number}>} Đội hình hợp lệ
 */
function resolveDefaultArenaTeam(heroesData, existingFormation) {
  const heroes = heroesData && typeof heroesData === "object" ? heroesData : {};
  const ownedKeys = Object.keys(heroes);
  const rawTeam = existingFormation &&
    (existingFormation.ArenaTeam || existingFormation.arenaTeam);

  const sanitized = sanitizeTeam(rawTeam);
  const validExisting = [];
  for (let i = 0; i < sanitized.length; i++) {
    const slot = sanitized[i];
    if (ownedKeys.length === 0) {
      validExisting.push(slot);
    } else {
      const ownedKey = findOwnedHeroKey(heroes, slot.HeroId);
      if (ownedKey) {
        validExisting.push({HeroId: ownedKey, SlotIndex: slot.SlotIndex});
      }
    }
  }

  if (validExisting.length > 0) {
    return validExisting;
  }

  const hitomiKey = findOwnedHeroKey(heroes, DEFAULT_HERO_ID);
  if (hitomiKey) {
    return [{HeroId: hitomiKey, SlotIndex: DEFAULT_SLOT_INDEX}];
  }

  if (ownedKeys.length === 0) {
    return [{HeroId: DEFAULT_HERO_ID, SlotIndex: DEFAULT_SLOT_INDEX}];
  }

  return [{HeroId: ownedKeys[0], SlotIndex: DEFAULT_SLOT_INDEX}];
}

/**
 * Chuẩn hóa đối tượng xếp hạng trả về cho Unity Client.
 * @param {string} docId UID của người chơi
 * @param {object} d Dữ liệu document Ranking
 * @return {object} Đối tượng Ranking đã chuẩn hóa
 */
function formatRankingEntry(docId, d) {
  const data = d || {};
  const team = sanitizeTeam(data.ArenaTeam);
  const avatarHeroId = String(
      data.AvatarHeroId ||
      (team.length > 0 ? team[0].HeroId : DEFAULT_HERO_ID),
  );
  return {
    userId: String(data.UserId || docId),
    inGameName: String(data.InGameName || "Valkyrie"),
    level: Math.max(1, Math.trunc(Number(data.Level) || 1)),
    avatarHeroId,
    rank: Math.max(1, Math.trunc(Number(data.Rank) || 1)),
    arenaCombatPower: Math.max(
        0,
        Math.round(Number(data.ArenaCombatPower) || 0),
    ),
    arenaTeam: team,
    wins: Math.max(0, Math.trunc(Number(data.Wins) || 0)),
    losses: Math.max(0, Math.trunc(Number(data.Losses) || 0)),
  };
}

/**
 * Tính số lượt còn lại trong ngày (tự động reset nếu sang ngày UTC mới).
 * @param {object} rankData Dữ liệu Ranking của người chơi
 * @param {string} todayKey Ngày UTC hiện tại (YYYY-MM-DD)
 * @return {{used: number, remaining: number, max: number, needsReset: boolean}}
 */
function computeDailyAttempts(rankData, todayKey) {
  const data = rankData || {};
  const max = Math.max(
      1,
      Math.trunc(Number(data.MaxDailyAttempts) || MAX_DAILY_ATTEMPTS),
  );
  const resetDate = String(data.DailyAttemptsResetDate || "");
  const needsReset = resetDate !== todayKey;
  const used = needsReset ?
    0 :
    Math.max(0, Math.min(max, Math.trunc(Number(data.DailyAttemptsUsed) || 0)));

  return {
    used,
    remaining: Math.max(0, max - used),
    max,
    needsReset,
  };
}

/**
 * 1. Vào Đấu trường & tải toàn bộ bảng xếp hạng người chơi.
 * - Lần đầu vào: cấp hạng thấp nhất hiện tại (maxRank + 1) và setup đội hình mặc định là Hitomi.
 * - Các lần sau: đồng bộ lại CP/tên/level/đội hình & tự reset lượt hàng ngày nếu cần.
 */
exports.enterArenaAndGetRankings = onCallSecure("enterArenaAndGetRankings", async (request) => {
  const callerUid = requireUid(request, "vào Đấu trường");
  const data = request.data || {};
  const {serverId, shardDb} = await resolveShard(data.serverId);

  const userDataCol = shardDb
      .collection("Users")
      .doc(callerUid)
      .collection("UserData");
  const arenaDocRef = shardDb.collection("Leaderboards").doc("Arena");
  const rankingsCol = arenaDocRef.collection("Rankings");
  const myRankRef = rankingsCol.doc(callerUid);

  const todayKey = getTodayUtcKey();
  const nowIso = new Date().toISOString();

  try {
    const [
      profileSnap,
      heroesSnap,
      equipSnap,
      formationSnap,
      existingRankSnap,
    ] = await Promise.all([
      userDataCol.doc("Profile").get(),
      userDataCol.doc("Heroes").get(),
      userDataCol.doc("Equipments").get(),
      userDataCol.doc("Formation").get(),
      myRankRef.get(),
    ]);

    const profileData = (profileSnap.exists && profileSnap.data()) || {};
    const heroesData = (heroesSnap.exists && heroesSnap.data()) || {};
    const equipmentsData = (equipSnap.exists && equipSnap.data()) || {};
    const formationData = (formationSnap.exists && formationSnap.data()) || {};
    const existingRankData = existingRankSnap.exists ?
      existingRankSnap.data() :
      null;

    const inGameName = String(
        profileData.InGameName || "Valkyrie",
    ).trim() || "Valkyrie";
    const level = Math.max(1, Math.trunc(Number(profileData.Level) || 1));

    const preferredSource =
      existingRankData &&
      Array.isArray(existingRankData.ArenaTeam) &&
      existingRankData.ArenaTeam.length > 0 ?
        existingRankData :
        formationData;

    const resolvedTeam = resolveDefaultArenaTeam(heroesData, preferredSource);
    const resolvedHeroIds = resolvedTeam.map((s) => s.HeroId);
    const arenaCombatPower = await computeTeamCombatPower(
        resolvedHeroIds,
        heroesData,
        equipmentsData,
    );
    const avatarHeroId =
      resolvedTeam.length > 0 ? resolvedTeam[0].HeroId : DEFAULT_HERO_ID;

    let myEntry;
    let remainingAttempts = MAX_DAILY_ATTEMPTS;

    if (!existingRankSnap.exists) {
      myEntry = await shardDb.runTransaction(async (tx) => {
        const [metaSnap, myTxSnap, topMaxSnap] = await Promise.all([
          tx.get(arenaDocRef),
          tx.get(myRankRef),
          tx.get(rankingsCol.orderBy("Rank", "desc").limit(1)),
        ]);

        if (myTxSnap.exists) {
          const existing = myTxSnap.data();
          const attempts = computeDailyAttempts(existing, todayKey);
          remainingAttempts = attempts.remaining;
          return formatRankingEntry(callerUid, existing);
        }

        const metaData = (metaSnap.exists && metaSnap.data()) || {};
        const metaMax = Math.max(0, Math.trunc(Number(metaData.MaxRank) || 0));
        let queriedMax = 0;
        if (!topMaxSnap.empty) {
          const topDoc = topMaxSnap.docs[0].data() || {};
          queriedMax = Math.max(0, Math.trunc(Number(topDoc.Rank) || 0));
        }

        const assignedRank = Math.max(metaMax, queriedMax) + 1;
        const prevTotal = Math.max(
            0,
            Math.trunc(Number(metaData.TotalPlayers) || 0),
        );

        const newRankDoc = {
          UserId: callerUid,
          InGameName: inGameName,
          Level: level,
          AvatarHeroId: avatarHeroId,
          Rank: assignedRank,
          ArenaCombatPower: arenaCombatPower,
          ArenaTeam: resolvedTeam,
          DailyAttemptsUsed: 0,
          DailyAttemptsResetDate: todayKey,
          MaxDailyAttempts: MAX_DAILY_ATTEMPTS,
          Wins: 0,
          Losses: 0,
          CreatedAt: nowIso,
          UpdatedAt: nowIso,
        };

        tx.set(myRankRef, newRankDoc);
        tx.set(
            arenaDocRef,
            {
              BoardId: "Arena",
              MaxRank: assignedRank,
              TotalPlayers: Math.max(prevTotal + 1, assignedRank),
              UpdatedAt: nowIso,
            },
            {merge: true},
        );
        tx.set(
            userDataCol.doc("Formation"),
            {ArenaTeam: resolvedTeam},
            {merge: true},
        );

        recordPlayerActivityInTx(tx, shardDb, callerUid, {
          serverId,
          category: "BATTLE",
          action: "ARENA_JOIN",
          summary:
            `Gia nhập Đấu trường ở Hạng ${assignedRank} ` +
            `(Đội mặc định: ${resolvedHeroIds.join(", ")})`,
          metadata: {
            rank: assignedRank,
            arenaCombatPower,
            arenaTeam: resolvedTeam,
          },
        });

        remainingAttempts = MAX_DAILY_ATTEMPTS;
        return formatRankingEntry(callerUid, newRankDoc);
      });
      arenaTopRamCache.delete(serverId);
    } else {
      const attempts = computeDailyAttempts(existingRankData, todayKey);
      remainingAttempts = attempts.remaining;

      const prevCp = Math.round(Number(existingRankData.ArenaCombatPower) || 0);
      const nextCp = Math.round(arenaCombatPower);
      const prevLv = Math.max(1, Math.trunc(Number(existingRankData.Level) || 1));
      const rankNeedsUpdate =
        String(existingRankData.InGameName || "") !== inGameName ||
        prevLv !== level ||
        String(existingRankData.AvatarHeroId || "") !== avatarHeroId ||
        prevCp !== nextCp ||
        !isSameArenaTeam(existingRankData.ArenaTeam, resolvedTeam) ||
        attempts.needsReset;
      const formationNeedsUpdate =
        !isSameArenaTeam(formationData.ArenaTeam, resolvedTeam);

      const updateFields = {
        InGameName: inGameName,
        Level: level,
        AvatarHeroId: avatarHeroId,
        ArenaCombatPower: arenaCombatPower,
        ArenaTeam: resolvedTeam,
      };
      if (attempts.needsReset) {
        updateFields.DailyAttemptsUsed = 0;
        updateFields.DailyAttemptsResetDate = todayKey;
      }

      if (rankNeedsUpdate || formationNeedsUpdate) {
        updateFields.UpdatedAt = nowIso;
        const batch = shardDb.batch();
        if (rankNeedsUpdate) {
          batch.set(myRankRef, updateFields, {merge: true});
        }
        if (formationNeedsUpdate) {
          batch.set(
              userDataCol.doc("Formation"),
              {ArenaTeam: resolvedTeam},
              {merge: true},
          );
        }
        await batch.commit();
        if (rankNeedsUpdate) {
          arenaTopRamCache.delete(serverId);
        }
      }

      myEntry = formatRankingEntry(callerUid, {
        ...existingRankData,
        ...updateFields,
      });
    }

    const topEntries = await loadArenaTopEntries(serverId, rankingsCol);
    const byUserId = new Map();
    for (let i = 0; i < topEntries.length; i++) {
      byUserId.set(topEntries[i].userId, topEntries[i]);
    }

    if (myEntry && myEntry.rank > ARENA_TOP_LIMIT) {
      const minRank = Math.max(
          ARENA_TOP_LIMIT + 1,
          myEntry.rank - ARENA_NEARBY_ABOVE,
      );
      const maxRank = myEntry.rank + ARENA_NEARBY_BELOW;
      const nearbySnap = await rankingsCol
          .where("Rank", ">=", minRank)
          .where("Rank", "<=", maxRank)
          .orderBy("Rank", "asc")
          .limit(ARENA_NEARBY_ABOVE + ARENA_NEARBY_BELOW + 1)
          .get();
      nearbySnap.forEach((doc) => {
        const entry = formatRankingEntry(doc.id, doc.data());
        byUserId.set(entry.userId, entry);
      });
    }

    if (myEntry && myEntry.userId) {
      byUserId.set(myEntry.userId, myEntry);
    }

    const players = Array.from(byUserId.values());
    players.sort((a, b) => a.rank - b.rank);

    logger.info(
        `[enterArenaAndGetRankings] UID: ${callerUid} (${serverId}) - ` +
        `Rank: ${myEntry.rank}, TotalPlayers: ${players.length}, ` +
        `Attempts: ${remainingAttempts}/${MAX_DAILY_ATTEMPTS}`,
    );

    return {
      success: true,
      myEntry,
      players,
      remainingAttempts,
      maxDailyAttempts: MAX_DAILY_ATTEMPTS,
    };
  } catch (error) {
    logger.error(`[enterArenaAndGetRankings] Lỗi: ${error.message}`);
    if (error instanceof HttpsError) throw error;
    throw new HttpsError("internal", error.message || "Lỗi tải Đấu trường.");
  }
});

/**
 * 2. Lưu đội hình riêng cho Đấu trường (ArenaTeam) và cập nhật CP Đấu trường.
 */
exports.saveArenaFormation = onCallSecure("saveArenaFormation", async (request) => {
  const callerUid = requireUid(request, "lưu đội hình Đấu trường");
  const data = request.data || {};
  const {serverId, shardDb} = await resolveShard(data.serverId);

  const sanitizedTeam = sanitizeTeam(data.arenaTeam || data.ArenaTeam);
  if (sanitizedTeam.length < 1) {
    throw new HttpsError(
        "invalid-argument",
        "Đội hình Đấu trường phải có ít nhất 1 nhân vật.",
    );
  }

  const userDataCol = shardDb
      .collection("Users")
      .doc(callerUid)
      .collection("UserData");
  const arenaDocRef = shardDb.collection("Leaderboards").doc("Arena");
  const rankingsCol = arenaDocRef.collection("Rankings");
  const myRankRef = rankingsCol.doc(callerUid);
  const nowIso = new Date().toISOString();
  const todayKey = getTodayUtcKey();

  try {
    const [profileSnap, heroesSnap, equipSnap, myRankSnap] = await Promise.all([
      userDataCol.doc("Profile").get(),
      userDataCol.doc("Heroes").get(),
      userDataCol.doc("Equipments").get(),
      myRankRef.get(),
    ]);

    const profileData = (profileSnap.exists && profileSnap.data()) || {};
    const heroesData = (heroesSnap.exists && heroesSnap.data()) || {};
    const equipmentsData = (equipSnap.exists && equipSnap.data()) || {};

    const normalizedTeam = [];
    for (let i = 0; i < sanitizedTeam.length; i++) {
      const slot = sanitizedTeam[i];
      const ownedKey = findOwnedHeroKey(heroesData, slot.HeroId);
      if (!ownedKey) {
        throw new HttpsError(
            "permission-denied",
            `Người chơi chưa sở hữu tướng ${slot.HeroId}.`,
        );
      }
      normalizedTeam.push({
        HeroId: ownedKey,
        SlotIndex: slot.SlotIndex,
      });
    }

    const heroIds = normalizedTeam.map((s) => s.HeroId);
    const arenaCombatPower = await computeTeamCombatPower(
        heroIds,
        heroesData,
        equipmentsData,
    );
    const avatarHeroId = normalizedTeam[0].HeroId;
    const inGameName = String(
        profileData.InGameName || "Valkyrie",
    ).trim() || "Valkyrie";
    const level = Math.max(1, Math.trunc(Number(profileData.Level) || 1));

    if (!myRankSnap.exists) {
      await shardDb.runTransaction(async (tx) => {
        const [metaSnap, myTxSnap, topMaxSnap] = await Promise.all([
          tx.get(arenaDocRef),
          tx.get(myRankRef),
          tx.get(rankingsCol.orderBy("Rank", "desc").limit(1)),
        ]);

        const metaData = (metaSnap.exists && metaSnap.data()) || {};
        const metaMax = Math.max(0, Math.trunc(Number(metaData.MaxRank) || 0));
        let queriedMax = 0;
        if (!topMaxSnap.empty) {
          const topDoc = topMaxSnap.docs[0].data() || {};
          queriedMax = Math.max(0, Math.trunc(Number(topDoc.Rank) || 0));
        }
        const assignedRank = myTxSnap.exists ?
          Math.max(1, Math.trunc(Number(myTxSnap.data().Rank) || 1)) :
          Math.max(metaMax, queriedMax) + 1;

        tx.set(
            myRankRef,
            {
              UserId: callerUid,
              InGameName: inGameName,
              Level: level,
              AvatarHeroId: avatarHeroId,
              Rank: assignedRank,
              ArenaCombatPower: arenaCombatPower,
              ArenaTeam: normalizedTeam,
              DailyAttemptsUsed: 0,
              DailyAttemptsResetDate: todayKey,
              MaxDailyAttempts: MAX_DAILY_ATTEMPTS,
              Wins: 0,
              Losses: 0,
              CreatedAt: nowIso,
              UpdatedAt: nowIso,
            },
            {merge: true},
        );
        if (!myTxSnap.exists) {
          const prevTotal = Math.max(
              0,
              Math.trunc(Number(metaData.TotalPlayers) || 0),
          );
          tx.set(
              arenaDocRef,
              {
                BoardId: "Arena",
                MaxRank: assignedRank,
                TotalPlayers: Math.max(prevTotal + 1, assignedRank),
                UpdatedAt: nowIso,
              },
              {merge: true},
          );
        }
        tx.set(
            userDataCol.doc("Formation"),
            {ArenaTeam: normalizedTeam},
            {merge: true},
        );
        recordPlayerActivityInTx(tx, shardDb, callerUid, {
          serverId,
          category: "HERO",
          action: "SAVE_ARENA_FORMATION",
          summary:
            `Lưu đội hình Đấu trường (${heroIds.join(", ")}) - ` +
            `CP: ${arenaCombatPower}`,
          metadata: {
            arenaTeam: normalizedTeam,
            arenaCombatPower,
          },
        });
      });
    } else {
      const batch = shardDb.batch();
      batch.set(
          userDataCol.doc("Formation"),
          {ArenaTeam: normalizedTeam},
          {merge: true},
      );
      batch.set(
          myRankRef,
          {
            InGameName: inGameName,
            Level: level,
            AvatarHeroId: avatarHeroId,
            ArenaCombatPower: arenaCombatPower,
            ArenaTeam: normalizedTeam,
            UpdatedAt: nowIso,
          },
          {merge: true},
      );
      recordPlayerActivityInBatch(batch, shardDb, callerUid, {
        serverId,
        category: "HERO",
        action: "SAVE_ARENA_FORMATION",
        summary:
          `Lưu đội hình Đấu trường (${heroIds.join(", ")}) - ` +
          `CP: ${arenaCombatPower}`,
        metadata: {
          arenaTeam: normalizedTeam,
          arenaCombatPower,
        },
      });
      await batch.commit();
    }

    arenaTopRamCache.delete(serverId);

    logger.info(
        `[saveArenaFormation] UID: ${callerUid} (${serverId}) - ` +
        `${heroIds.length} tướng, CP: ${arenaCombatPower}`,
    );

    return {
      success: true,
      arenaTeam: normalizedTeam,
      arenaCombatPower,
      avatarHeroId,
    };
  } catch (error) {
    logger.error(`[saveArenaFormation] Lỗi: ${error.message}`);
    if (error instanceof HttpsError) throw error;
    throw new HttpsError(
        "internal",
        error.message || "Lỗi lưu đội hình Đấu trường.",
    );
  }
});

/**
 * 3. Bắt đầu khiêu chiến đối thủ: trừ 1 lượt Đấu trường & trả về đội hình + chỉ số thực của đối thủ.
 */
exports.startArenaChallenge = onCallSecure("startArenaChallenge", async (request) => {
  const callerUid = requireUid(request, "khiêu chiến Đấu trường");
  const data = request.data || {};
  const targetUserId = String(data.targetUserId || "").trim();

  if (!targetUserId) {
    throw new HttpsError("invalid-argument", "Thiếu ID đối thủ.");
  }
  if (targetUserId === callerUid) {
    throw new HttpsError(
        "invalid-argument",
        "Không thể tự khiêu chiến chính mình.",
    );
  }

  const {serverId, shardDb} = await resolveShard(data.serverId);
  const rankingsCol = shardDb
      .collection("Leaderboards")
      .doc("Arena")
      .collection("Rankings");
  const callerRankRef = rankingsCol.doc(callerUid);
  const targetRankRef = rankingsCol.doc(targetUserId);

  const callerUserDataCol = shardDb
      .collection("Users")
      .doc(callerUid)
      .collection("UserData");
  const targetUserDataCol = shardDb
      .collection("Users")
      .doc(targetUserId)
      .collection("UserData");

  const todayKey = getTodayUtcKey();
  const nowIso = new Date().toISOString();

  try {
    const [
      targetRankSnap,
      targetProfileSnap,
      targetHeroesSnap,
      targetEquipSnap,
      targetFormationSnap,
      callerHeroesSnap,
      callerFormationSnap,
    ] = await Promise.all([
      targetRankRef.get(),
      targetUserDataCol.doc("Profile").get(),
      targetUserDataCol.doc("Heroes").get(),
      targetUserDataCol.doc("Equipments").get(),
      targetUserDataCol.doc("Formation").get(),
      callerUserDataCol.doc("Heroes").get(),
      callerUserDataCol.doc("Formation").get(),
    ]);

    if (!targetRankSnap.exists) {
      throw new HttpsError(
          "not-found",
          "Đối thủ không tồn tại trong Đấu trường.",
      );
    }

    const targetRankData = targetRankSnap.data() || {};
    const targetProfile =
      (targetProfileSnap.exists && targetProfileSnap.data()) || {};
    const targetHeroes =
      (targetHeroesSnap.exists && targetHeroesSnap.data()) || {};
    const targetEquips =
      (targetEquipSnap.exists && targetEquipSnap.data()) || {};
    const targetFormation =
      (targetFormationSnap.exists && targetFormationSnap.data()) || {};
    const callerHeroes =
      (callerHeroesSnap.exists && callerHeroesSnap.data()) || {};
    const callerFormation =
      (callerFormationSnap.exists && callerFormationSnap.data()) || {};

    const oppSource =
      Array.isArray(targetRankData.ArenaTeam) &&
      targetRankData.ArenaTeam.length > 0 ?
        targetRankData :
        targetFormation;
    const oppTeam = resolveDefaultArenaTeam(targetHeroes, oppSource);

    // Lọc chỉ lấy Hero & Equipment mà đội hình Đấu trường đối thủ đang dùng
    const filteredOppHeroes = {};
    const neededEquipUids = new Set();
    for (let i = 0; i < oppTeam.length; i++) {
      const slot = oppTeam[i];
      const ownedKey = findOwnedHeroKey(targetHeroes, slot.HeroId);
      if (ownedKey && targetHeroes[ownedKey]) {
        const heroEntry = targetHeroes[ownedKey];
        filteredOppHeroes[ownedKey] = heroEntry;
        if (heroEntry.EquippedSlots &&
            typeof heroEntry.EquippedSlots === "object") {
          const eqVals = Object.values(heroEntry.EquippedSlots);
          for (let j = 0; j < eqVals.length; j++) {
            const uid = eqVals[j];
            if (uid && typeof uid === "string") {
              neededEquipUids.add(uid);
            }
          }
        }
      }
    }

    const filteredOppEquips = {};
    neededEquipUids.forEach((uid) => {
      if (targetEquips[uid]) {
        filteredOppEquips[uid] = targetEquips[uid];
      }
    });

    const oppRank = Math.max(1, Math.trunc(Number(targetRankData.Rank) || 1));
    const oppName = String(
        targetRankData.InGameName || targetProfile.InGameName || "Đối thủ",
    );
    const oppLevel = Math.max(
        1,
        Math.trunc(Number(targetRankData.Level || targetProfile.Level) || 1),
    );
    const oppCp = Math.max(
        0,
        Math.round(Number(targetRankData.ArenaCombatPower) || 0),
    );
    const oppAvatarHeroId = String(
        targetRankData.AvatarHeroId ||
        (oppTeam.length > 0 ? oppTeam[0].HeroId : DEFAULT_HERO_ID),
    );

    const txResult = await shardDb.runTransaction(async (tx) => {
      const callerSnap = await tx.get(callerRankRef);
      if (!callerSnap.exists) {
        throw new HttpsError(
            "failed-precondition",
            "Bạn chưa đăng ký vào Đấu trường.",
        );
      }

      const callerData = callerSnap.data() || {};
      const attempts = computeDailyAttempts(callerData, todayKey);
      if (attempts.remaining <= 0) {
        throw new HttpsError(
            "failed-precondition",
            "Bạn đã hết lượt khiêu chiến Đấu trường hôm nay.",
        );
      }

      const newUsed = attempts.used + 1;
      const newRemaining = Math.max(0, attempts.max - newUsed);
      const callerSource =
        Array.isArray(callerData.ArenaTeam) &&
        callerData.ArenaTeam.length > 0 ?
          callerData :
          callerFormation;
      const myArenaTeam = resolveDefaultArenaTeam(callerHeroes, callerSource);
      const myRank = Math.max(1, Math.trunc(Number(callerData.Rank) || 1));

      tx.set(
          callerRankRef,
          {
            DailyAttemptsUsed: newUsed,
            DailyAttemptsResetDate: todayKey,
            ArenaTeam: myArenaTeam,
            UpdatedAt: nowIso,
          },
          {merge: true},
      );

      recordPlayerActivityInTx(tx, shardDb, callerUid, {
        serverId,
        category: "BATTLE",
        action: "ARENA_CHALLENGE_START",
        summary:
          `Khiêu chiến ${oppName} (Hạng ${oppRank}) ` +
          `[Lượt còn: ${newRemaining}/${attempts.max}]`,
        metadata: {
          targetUserId,
          targetRank: oppRank,
          myRank,
          remainingAttempts: newRemaining,
        },
      });

      return {
        remainingAttempts: newRemaining,
        maxDailyAttempts: attempts.max,
        myRank,
        myArenaTeam,
      };
    });

    logger.info(
        `[startArenaChallenge] ${callerUid} (Rank ${txResult.myRank}) -> ` +
        `${targetUserId} (Rank ${oppRank}) | Lượt còn: ` +
        `${txResult.remainingAttempts}/${txResult.maxDailyAttempts}`,
    );

    return {
      success: true,
      remainingAttempts: txResult.remainingAttempts,
      maxDailyAttempts: txResult.maxDailyAttempts,
      myRank: txResult.myRank,
      myArenaTeam: txResult.myArenaTeam,
      opponent: {
        userId: targetUserId,
        inGameName: oppName,
        level: oppLevel,
        rank: oppRank,
        avatarHeroId: oppAvatarHeroId,
        arenaCombatPower: oppCp,
        arenaTeam: oppTeam,
        heroes: filteredOppHeroes,
        equipments: filteredOppEquips,
      },
    };
  } catch (error) {
    logger.error(`[startArenaChallenge] Lỗi: ${error.message}`);
    if (error instanceof HttpsError) throw error;
    throw new HttpsError(
        "internal",
        error.message || "Lỗi bắt đầu khiêu chiến Đấu trường.",
    );
  }
});

/**
 * 4. Chốt kết quả trận Đấu trường: hoán đổi hạng nếu thắng đối thủ có hạng cao hơn.
 */
exports.completeArenaChallenge = onCallSecure("completeArenaChallenge", async (request) => {
  const callerUid = requireUid(request, "hoàn tất Đấu trường");
  const data = request.data || {};
  const targetUserId = String(data.targetUserId || "").trim();
  const isVictory = data.isVictory === true;

  if (!targetUserId || targetUserId === callerUid) {
    throw new HttpsError("invalid-argument", "Mã đối thủ không hợp lệ.");
  }

  const {serverId, shardDb} = await resolveShard(data.serverId);
  const rankingsCol = shardDb
      .collection("Leaderboards")
      .doc("Arena")
      .collection("Rankings");
  const callerRankRef = rankingsCol.doc(callerUid);
  const targetRankRef = rankingsCol.doc(targetUserId);
  const callerWalletRef = shardDb
      .collection("Users")
      .doc(callerUid)
      .collection("UserData")
      .doc("Wallet");
  const nowIso = new Date().toISOString();

  try {
    const txResult = await shardDb.runTransaction(async (tx) => {
      const [callerSnap, targetSnap, callerWalletSnap] = await Promise.all([
        tx.get(callerRankRef),
        tx.get(targetRankRef),
        tx.get(callerWalletRef),
      ]);

      if (!callerSnap.exists || !targetSnap.exists) {
        throw new HttpsError(
            "not-found",
            "Không tìm thấy dữ liệu xếp hạng Đấu trường.",
        );
      }

      const callerData = callerSnap.data() || {};
      const targetData = targetSnap.data() || {};

      const oldCallerRank = Math.max(
          1,
          Math.trunc(Number(callerData.Rank) || 1),
      );
      const oldTargetRank = Math.max(
          1,
          Math.trunc(Number(targetData.Rank) || 1),
      );

      let newCallerRank = oldCallerRank;
      let newTargetRank = oldTargetRank;
      let rankClimbed = false;

      const callerWins = Math.max(0, Math.trunc(Number(callerData.Wins) || 0));
      const callerLosses = Math.max(
          0,
          Math.trunc(Number(callerData.Losses) || 0),
      );
      const targetWins = Math.max(0, Math.trunc(Number(targetData.Wins) || 0));
      const targetLosses = Math.max(
          0,
          Math.trunc(Number(targetData.Losses) || 0),
      );

      let goldReward = 0;
      let updatedWallet = null;

      if (isVictory) {
        if (oldTargetRank < oldCallerRank) {
          newCallerRank = oldTargetRank;
          newTargetRank = oldCallerRank;
          rankClimbed = true;
        }
        const walletData =
          (callerWalletSnap.exists && callerWalletSnap.data()) || {};
        const curGold = Math.max(0, Math.trunc(Number(walletData.Gold) || 0));
        goldReward = ARENA_VICTORY_GOLD_REWARD;
        const newGold = curGold + goldReward;
        updatedWallet = {
          ...walletData,
          Gold: newGold,
        };
        tx.set(callerWalletRef, {Gold: newGold}, {merge: true});
        tx.set(
            callerRankRef,
            {
              Rank: newCallerRank,
              Wins: callerWins + 1,
              UpdatedAt: nowIso,
            },
            {merge: true},
        );
        tx.set(
            targetRankRef,
            {
              Rank: newTargetRank,
              Losses: targetLosses + 1,
              UpdatedAt: nowIso,
            },
            {merge: true},
        );
      } else {
        tx.set(
            callerRankRef,
            {
              Losses: callerLosses + 1,
              UpdatedAt: nowIso,
            },
            {merge: true},
        );
        tx.set(
            targetRankRef,
            {
              Wins: targetWins + 1,
              UpdatedAt: nowIso,
            },
            {merge: true},
        );
      }

      const oppName = String(targetData.InGameName || targetUserId);
      const winSummary =
        `Thắng Đấu trường trước ${oppName} ` +
        `(Hạng ${oldCallerRank} -> ${newCallerRank}, +${goldReward} Vàng)`;
      recordPlayerActivityInTx(tx, shardDb, callerUid, {
        serverId,
        category: "BATTLE",
        action: "ARENA_BATTLE_RESULT",
        summary: isVictory ?
          winSummary :
          `Thua Đấu trường trước ${oppName} (Giữ hạng ${oldCallerRank})`,
        metadata: {
          targetUserId,
          isVictory,
          oldRank: oldCallerRank,
          newRank: newCallerRank,
          opponentOldRank: oldTargetRank,
          opponentNewRank: newTargetRank,
          rankClimbed,
          goldReward,
        },
      });

      return {
        isVictory,
        oldRank: oldCallerRank,
        newRank: newCallerRank,
        opponentNewRank: newTargetRank,
        rankClimbed,
        goldReward,
        wallet: updatedWallet,
      };
    });

    arenaTopRamCache.delete(serverId);

    await trackGameplayEvent({
      uid: callerUid,
      serverId,
      category: "BATTLE",
      action: "ARENA_BATTLE_RESULT",
      metadata: {
        isVictory,
        goldReward: txResult.goldReward || 0,
        rankClimbed: txResult.newRank - txResult.oldRank,
      },
    });

    logger.info(
        `[completeArenaChallenge] ${callerUid} vs ${targetUserId} | ` +
        `Victory=${isVictory} | Rank: ${txResult.oldRank} -> ${txResult.newRank}`,
    );

    return {
      success: true,
      ...txResult,
    };
  } catch (error) {
    logger.error(`[completeArenaChallenge] Lỗi: ${error.message}`);
    if (error instanceof HttpsError) throw error;
    throw new HttpsError(
        "internal",
        error.message || "Lỗi cập nhật kết quả Đấu trường.",
    );
  }
});

/**
 * 5. Lấy hồ sơ chi tiết của một người chơi khác để hiển thị trên UI xem thông tin (LobbyScene).
 * - Chỉ trả về thông tin công khai (Profile, Rank, Thắng/Thua, Ải cao nhất, Số tướng sở hữu)
 *   cùng danh sách tướng & trang bị đang dùng trong đội hình Đấu trường.
 */
exports.getArenaPlayerProfile = onCallSecure("getArenaPlayerProfile", async (request) => {
  requireUid(request, "xem thông tin người chơi");
  const data = request.data || {};
  const targetUserId = String(data.targetUserId || "").trim();

  if (!targetUserId) {
    throw new HttpsError("invalid-argument", "Thiếu ID người chơi.");
  }

  const {serverId, shardDb} = await resolveShard(data.serverId);
  const rankingsCol = shardDb
      .collection("Leaderboards")
      .doc("Arena")
      .collection("Rankings");
  const targetRankRef = rankingsCol.doc(targetUserId);
  const targetUserDataCol = shardDb
      .collection("Users")
      .doc(targetUserId)
      .collection("UserData");

  try {
    const [
      targetRankSnap,
      targetProfileSnap,
      targetHeroesSnap,
      targetEquipSnap,
      targetFormationSnap,
      targetProgressSnap,
    ] = await Promise.all([
      targetRankRef.get(),
      targetUserDataCol.doc("Profile").get(),
      targetUserDataCol.doc("Heroes").get(),
      targetUserDataCol.doc("Equipments").get(),
      targetUserDataCol.doc("Formation").get(),
      targetUserDataCol.doc("Progress").get(),
    ]);

    if (!targetRankSnap.exists && !targetProfileSnap.exists) {
      throw new HttpsError(
          "not-found",
          "Không tìm thấy thông tin người chơi.",
      );
    }

    const targetRankData =
      (targetRankSnap.exists && targetRankSnap.data()) || {};
    const targetProfile =
      (targetProfileSnap.exists && targetProfileSnap.data()) || {};
    const targetHeroes =
      (targetHeroesSnap.exists && targetHeroesSnap.data()) || {};
    const targetEquips =
      (targetEquipSnap.exists && targetEquipSnap.data()) || {};
    const targetFormation =
      (targetFormationSnap.exists && targetFormationSnap.data()) || {};
    const targetProgress =
      (targetProgressSnap.exists && targetProgressSnap.data()) || {};

    const oppSource =
      Array.isArray(targetRankData.ArenaTeam) &&
      targetRankData.ArenaTeam.length > 0 ?
        targetRankData :
        targetFormation;
    const arenaTeam = resolveDefaultArenaTeam(targetHeroes, oppSource);

    // Lọc chỉ lấy Hero & Equipment mà đội hình Đấu trường của người chơi đó đang dùng
    const filteredHeroes = {};
    const neededEquipUids = new Set();
    for (let i = 0; i < arenaTeam.length; i++) {
      const slot = arenaTeam[i];
      const ownedKey = findOwnedHeroKey(targetHeroes, slot.HeroId);
      if (ownedKey && targetHeroes[ownedKey]) {
        const heroEntry = targetHeroes[ownedKey];
        filteredHeroes[ownedKey] = heroEntry;
        if (heroEntry.EquippedSlots &&
            typeof heroEntry.EquippedSlots === "object") {
          const eqVals = Object.values(heroEntry.EquippedSlots);
          for (let j = 0; j < eqVals.length; j++) {
            const uid = eqVals[j];
            if (uid && typeof uid === "string") {
              neededEquipUids.add(uid);
            }
          }
        }
      }
    }

    const filteredEquips = {};
    neededEquipUids.forEach((uid) => {
      if (targetEquips[uid]) {
        filteredEquips[uid] = targetEquips[uid];
      }
    });

    const cachedCp = Math.round(Number(targetRankData.ArenaCombatPower) || 0);
    const arenaCombatPower = cachedCp > 0 ?
      cachedCp :
      await computeTeamCombatPower(
          arenaTeam.map((s) => s.HeroId),
          targetHeroes,
          targetEquips,
      );

    const avatarHeroId = String(
        targetRankData.AvatarHeroId ||
        (arenaTeam.length > 0 ? arenaTeam[0].HeroId : DEFAULT_HERO_ID),
    );

    const profile = {
      userId: targetUserId,
      inGameName: String(
          targetRankData.InGameName || targetProfile.InGameName || "Valkyrie",
      ),
      level: Math.max(
          1,
          Math.trunc(Number(targetProfile.Level || targetRankData.Level) || 1),
      ),
      rank: Math.max(0, Math.trunc(Number(targetRankData.Rank) || 0)),
      avatarHeroId,
      arenaCombatPower: Math.max(0, Math.round(Number(arenaCombatPower) || 0)),
      totalCombatPower: Math.max(
          0,
          Math.round(Number(targetProfile.TotalCombatPower) || 0),
      ),
      wins: Math.max(0, Math.trunc(Number(targetRankData.Wins) || 0)),
      losses: Math.max(0, Math.trunc(Number(targetRankData.Losses) || 0)),
      maxStage: String(
          targetProgress.MaxStage || targetProgress.maxStage || "1-1",
      ),
      ownedHeroCount: Object.keys(targetHeroes).length,
      arenaTeam,
      heroes: filteredHeroes,
      equipments: filteredEquips,
    };

    logger.info(
        `[getArenaPlayerProfile] (${serverId}) target=${targetUserId} ` +
        `rank=${profile.rank} team=${arenaTeam.length}`,
    );

    return {
      success: true,
      profile,
    };
  } catch (error) {
    logger.error(`[getArenaPlayerProfile] Lỗi: ${error.message}`);
    if (error instanceof HttpsError) throw error;
    throw new HttpsError(
        "internal",
        error.message || "Lỗi tải thông tin người chơi.",
    );
  }
});

exports._test = {
  isSameArenaTeam,
  sanitizeTeam,
  findOwnedHeroKey,
  resolveDefaultArenaTeam,
  computeDailyAttempts,
};
