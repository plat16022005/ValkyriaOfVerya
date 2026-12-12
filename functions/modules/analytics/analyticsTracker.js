const admin = require("firebase-admin");
const logger = require("firebase-functions/logger");
const {FieldValue} = require("firebase-admin/firestore");
const {getVietnamDateKey, buildWalletDelta} = require("../shared/playerLogger");

/**
 * Chuyển giá trị sang số nguyên an toàn.
 * @param {*} raw Giá trị thô
 * @param {number} fallback Mặc định
 * @return {number} Số nguyên an toàn
 */
function toSafeInt(raw, fallback = 0) {
  const n = Number(raw);
  if (!Number.isFinite(n)) return fallback;
  return Math.trunc(n);
}

/**
 * Ghi nhận người dùng hoạt động trong ngày (DAU chống trùng lặp theo ngày UTC+7)
 * lên Master DB:
 * - Analytics/Daily/Days/{YYYY-MM-DD}/ActiveUsers/{uid}
 * - Analytics/Daily/Days/{YYYY-MM-DD}
 * - Analytics/Overview
 * Hàm nuốt lỗi an toàn để không bao giờ làm hỏng luồng gameplay chính.
 *
 * @param {object} params Tham số ghi nhận DAU
 * @return {Promise<void>}
 */
async function recordDailyActiveUser(params = {}) {
  const uid = String(params.uid || "").trim();
  if (!uid) return;

  const serverId = String(params.serverId || "").trim();
  const provider = String(params.provider || "").trim();
  const isLogin = Boolean(params.isLogin);
  const isNewUser = Boolean(params.isNewUser);
  const isGuestLinked = Boolean(params.isGuestLinked);

  const nowMs = Date.now();
  const nowIso = new Date(nowMs).toISOString();
  const dateKey = getVietnamDateKey(nowMs);

  try {
    const db = admin.firestore();
    const dayRef = db
        .collection("Analytics")
        .doc("Daily")
        .collection("Days")
        .doc(dateKey);
    const activeUserRef = dayRef.collection("ActiveUsers").doc(uid);
    const overviewRef = db.collection("Analytics").doc("Overview");

    await db.runTransaction(async (tx) => {
      const markerSnap = await tx.get(activeUserRef);
      const markerData = markerSnap.exists ? (markerSnap.data() || {}) : null;

      if (!markerSnap.exists) {
        tx.set(activeUserRef, {
          Uid: uid,
          ServerId: serverId || "",
          ServerIds: serverId ? [serverId] : [],
          Provider: provider || "",
          FirstSeenAt: nowIso,
          LastSeenAt: nowIso,
          EventCount: 1,
        });
      } else {
        const markerPatch = {
          LastSeenAt: nowIso,
          EventCount: FieldValue.increment(1),
        };
        if (serverId) {
          markerPatch.ServerId = serverId;
          markerPatch.ServerIds = FieldValue.arrayUnion(serverId);
        }
        if (provider) {
          markerPatch.Provider = provider;
        }
        tx.set(activeUserRef, markerPatch, {merge: true});
      }

      const inc = (v) => FieldValue.increment(v);
      const dayPatch = {
        Date: dateKey,
        UpdatedAt: nowIso,
      };
      const existingServers = (markerData && Array.isArray(markerData.ServerIds)) ?
        markerData.ServerIds :
        [];
      const isNewServerToday = Boolean(
          serverId && !existingServers.includes(serverId),
      );

      if (!markerSnap.exists) {
        dayPatch.ActiveUsersCount = inc(1);
      }
      if (isNewServerToday) {
        dayPatch.ByServer = {
          [serverId]: {
            ActiveUsersCount: inc(1),
          },
        };
      }
      if (isLogin) dayPatch.LoginCount = inc(1);
      if (isNewUser) dayPatch.NewUsersCount = inc(1);
      if (isGuestLinked) dayPatch.GuestLinkedCount = inc(1);

      tx.set(dayRef, dayPatch, {merge: true});

      const overviewLifetime = {};
      if (isLogin) overviewLifetime.TotalLogins = inc(1);
      if (isGuestLinked) overviewLifetime.GuestLinkedCount = inc(1);

      if (Object.keys(overviewLifetime).length > 0 || isGuestLinked) {
        const overviewPatch = {
          UpdatedAt: nowIso,
        };
        if (Object.keys(overviewLifetime).length > 0) {
          overviewPatch.Lifetime = overviewLifetime;
        }
        if (isGuestLinked) {
          overviewPatch.GuestLinkedCount = inc(1);
        }
        tx.set(overviewRef, overviewPatch, {merge: true});
      }
    });
  } catch (err) {
    logger.warn(
        `[analyticsTracker] recordDailyActiveUser warning (${uid}): ` +
        `${err.message}`,
    );
  }
}

/**
 * Cộng dồn các chỉ số hành động & kinh tế theo ngày và trọn đời (Analytics/Daily & Analytics/Overview)
 * sau khi giao dịch gameplay trên Shard DB đã commit thành công.
 *
 * @param {object} params Thông tin sự kiện gameplay
 * @return {Promise<void>}
 */
async function trackGameplayEvent(params = {}) {
  const uid = String(params.uid || "").trim();
  const serverId = String(params.serverId || "server-1").trim() || "server-1";
  const action = String(params.action || "").trim().toUpperCase();
  if (!uid || !action) return;

  const meta = (params.metadata && typeof params.metadata === "object") ?
    params.metadata :
    {};

  let walletDelta = null;
  if (params.walletDelta && typeof params.walletDelta === "object") {
    if (params.walletDelta.GoldBefore !== undefined ||
        params.walletDelta.GemsBefore !== undefined ||
        params.walletDelta.EnergyBefore !== undefined) {
      walletDelta = buildWalletDelta(
          {
            Gold: params.walletDelta.GoldBefore,
            Gems: params.walletDelta.GemsBefore,
            Energy: params.walletDelta.EnergyBefore,
          },
          {
            Gold: params.walletDelta.GoldAfter,
            Gems: params.walletDelta.GemsAfter,
            Energy: params.walletDelta.EnergyAfter,
          },
      );
    } else {
      walletDelta = buildWalletDelta(
          params.walletDelta.before,
          params.walletDelta.after,
      );
    }
  } else if (params.walletBefore || params.walletAfter) {
    walletDelta = buildWalletDelta(params.walletBefore, params.walletAfter);
  }

  const nowMs = Date.now();
  const nowIso = new Date(nowMs).toISOString();
  const dateKey = getVietnamDateKey(nowMs);
  const inc = (v) => FieldValue.increment(v);

  try {
    await recordDailyActiveUser({
      uid,
      serverId,
      isLogin: false,
      isNewUser: false,
      isGuestLinked: false,
    });

    const dayPatch = {
      Date: dateKey,
      TotalEvents: inc(1),
      UpdatedAt: nowIso,
    };
    const serverPatch = {
      Events: inc(1),
    };
    const lifetimePatch = {};
    const econPatch = {};

    const addGoldEarned = (amt) => {
      const val = toSafeInt(amt, 0);
      if (val > 0) econPatch.GoldEarned = inc(val);
    };
    const addGoldSpent = (amt) => {
      const val = toSafeInt(amt, 0);
      if (val > 0) econPatch.GoldSpent = inc(val);
    };
    const addGemsEarned = (amt) => {
      const val = toSafeInt(amt, 0);
      if (val > 0) econPatch.GemsEarned = inc(val);
    };
    const addGemsSpent = (amt) => {
      const val = toSafeInt(amt, 0);
      if (val > 0) econPatch.GemsSpent = inc(val);
    };
    const addEnergySpent = (amt) => {
      const val = toSafeInt(amt, 0);
      if (val > 0) econPatch.EnergySpent = inc(val);
    };

    if (walletDelta) {
      addGoldEarned(walletDelta.GoldChange);
      if (walletDelta.GoldChange < 0) addGoldSpent(-walletDelta.GoldChange);
      addGemsEarned(walletDelta.GemsChange);
      if (walletDelta.GemsChange < 0) addGemsSpent(-walletDelta.GemsChange);
      if (walletDelta.EnergyChange < 0) {
        addEnergySpent(-walletDelta.EnergyChange);
      }
    }

    switch (action) {
      case "START_STAGE":
        dayPatch.BattleStarts = inc(1);
        lifetimePatch.TotalBattleStarts = inc(1);
        if (!walletDelta && toSafeInt(meta.energyDeducted, 0) > 0) {
          addEnergySpent(meta.energyDeducted);
        }
        break;
      case "CLAIM_STAGE_REWARD":
        dayPatch.BattleWins = inc(1);
        serverPatch.BattleWins = inc(1);
        lifetimePatch.TotalBattleWins = inc(1);
        break;
      case "CLAIM_CHAPTER_CHEST":
        dayPatch.ChapterChestClaims = inc(1);
        break;
      case "ARENA_BATTLE_RESULT":
        dayPatch.ArenaMatches = inc(1);
        serverPatch.ArenaMatches = inc(1);
        lifetimePatch.TotalArenaMatches = inc(1);
        if (meta.isVictory) {
          dayPatch.ArenaWins = inc(1);
        }
        if (!walletDelta && toSafeInt(meta.goldReward, 0) > 0) {
          addGoldEarned(meta.goldReward);
        }
        break;
      case "ROLL_HERO_GACHA": {
        const rolls = Math.max(1, toSafeInt(meta.rollCount, 1));
        dayPatch.GachaRolls = inc(rolls);
        serverPatch.GachaRolls = inc(rolls);
        lifetimePatch.TotalGachaRolls = inc(rolls);
        if (rolls >= 10) {
          dayPatch.GachaTenPulls = inc(1);
        }
        if (!walletDelta && meta.costType === "gems") {
          addGemsSpent(meta.costAmount);
        }
        break;
      }
      case "LEVEL_UP_HERO_BATCH":
      case "PROMOTE_HERO_QUALITY":
      case "PROMOTE_HERO_STAR":
      case "SUMMON_HERO_FROM_SHARD":
        dayPatch.HeroUpgrades = inc(1);
        break;
      case "ENHANCE_EQUIPMENT":
      case "SALVAGE_EQUIPMENTS":
        dayPatch.EquipEnhances = inc(1);
        break;
      case "SHOP_PURCHASE": {
        dayPatch.ShopPurchases = inc(1);
        serverPatch.ShopPurchases = inc(1);
        lifetimePatch.TotalShopPurchases = inc(1);
        const cost = Math.max(0, toSafeInt(meta.totalCost, 0));
        if (!walletDelta && cost > 0) {
          if (meta.currencyType === "gold") addGoldSpent(cost);
          else addGemsSpent(cost);
        }
        break;
      }
      case "REDEEM_GIFTCODE":
        dayPatch.GiftcodeRedemptions = inc(1);
        lifetimePatch.TotalGiftcodeRedemptions = inc(1);
        break;
      case "CLAIM_MAIL_REWARD":
      case "CLAIM_ALL_MAIL_REWARDS":
        dayPatch.MailClaims = inc(1);
        lifetimePatch.TotalMailClaims = inc(1);
        break;
      default:
        break;
    }

    dayPatch.ByServer = {[serverId]: serverPatch};
    if (Object.keys(econPatch).length > 0) {
      dayPatch.Economy = econPatch;
      Object.assign(lifetimePatch, econPatch);
    }

    const db = admin.firestore();
    const dayRef = db
        .collection("Analytics")
        .doc("Daily")
        .collection("Days")
        .doc(dateKey);
    const overviewRef = db.collection("Analytics").doc("Overview");

    const batch = db.batch();
    batch.set(dayRef, dayPatch, {merge: true});
    if (Object.keys(lifetimePatch).length > 0) {
      batch.set(
          overviewRef,
          {
            Lifetime: lifetimePatch,
            UpdatedAt: nowIso,
          },
          {merge: true},
      );
    }
    await batch.commit();
  } catch (err) {
    logger.warn(
        `[analyticsTracker] trackGameplayEvent warning ` +
        `(${uid}/${action}): ${err.message}`,
    );
  }
}

/**
 * Chuẩn hóa chuỗi nền tảng từ Client về nhóm khảo sát:
 * "pc" | "web" | "android" | "ios" | "other" (hoặc "" nếu rỗng).
 *
 * @param {*} raw Tên nền tảng thô
 * @return {string} Mã nền tảng chuẩn hóa
 */
function normalizePlatformKey(raw) {
  const s = String(raw || "").trim().toLowerCase();
  if (!s) return "";
  if (s.includes("android")) return "android";
  if (s.includes("web")) return "web";
  if (s.includes("ios") || s.includes("iphone") || s.includes("ipad")) return "ios";
  if (s === "pc" || s.includes("windows") || s.includes("osx") ||
      s.includes("mac") || s.includes("linux") || s.includes("standalone")) {
    return "pc";
  }
  return "other";
}

/**
 * Cộng dồn thời gian chơi, nền tảng và FPS trung bình thực tế theo ngày (UTC+7) lên Master DB:
 * - Analytics/Daily/Days/{YYYY-MM-DD}/ActiveUsers/{uid}
 * - Analytics/Daily/Days/{YYYY-MM-DD}
 * - Analytics/Overview (Lifetime.TotalPlaytimeSeconds, PlatformPlaytimeSeconds, FpsWeightedSum...)
 * Hàm nuốt lỗi an toàn để không làm ảnh hưởng phiên chơi chính.
 *
 * @param {object} params Tham số thời gian chơi & FPS
 * @return {Promise<void>}
 */
async function recordPlaytimeAnalytics(params = {}) {
  const uid = String(params.uid || "").trim();
  const serverId = String(params.serverId || "server-1").trim() || "server-1";
  const safeDelta = Math.max(0, Math.min(600, toSafeInt(params.deltaSeconds, 0)));
  if (!uid || safeDelta <= 0) return;

  const sessionInc = params.isNewSession ? 1 : 0;
  const platformKey = normalizePlatformKey(params.platform) ||
    (String(params.platform || "").trim() ? "other" : "");

  const rawFps = Number(params.avgFps);
  const hasValidFps = Number.isFinite(rawFps) && rawFps > 0 && rawFps <= 300;
  const cleanFps = hasValidFps ? Math.round(rawFps * 10) / 10 : 0;
  const fpsWeight = hasValidFps ?
    Math.max(1, Math.min(600, toSafeInt(params.fpsWeightSeconds, safeDelta))) :
    0;
  const fpsWeightedAdd = hasValidFps ?
    Math.round(cleanFps * fpsWeight * 10) / 10 :
    0;

  const nowMs = Date.now();
  const nowIso = new Date(nowMs).toISOString();
  const dateKey = getVietnamDateKey(nowMs);
  const inc = (v) => FieldValue.increment(v);

  try {
    const db = admin.firestore();
    const dayRef = db
        .collection("Analytics")
        .doc("Daily")
        .collection("Days")
        .doc(dateKey);
    const activeUserRef = dayRef.collection("ActiveUsers").doc(uid);
    const overviewRef = db.collection("Analytics").doc("Overview");

    await db.runTransaction(async (tx) => {
      const markerSnap = await tx.get(activeUserRef);
      const markerData = markerSnap.exists ? (markerSnap.data() || {}) : null;

      if (!markerSnap.exists) {
        const newMarker = {
          Uid: uid,
          ServerId: serverId,
          ServerIds: serverId ? [serverId] : [],
          Provider: "",
          FirstSeenAt: nowIso,
          LastSeenAt: nowIso,
          EventCount: 0,
          PlaytimeSeconds: safeDelta,
          SessionsCount: sessionInc,
        };
        if (platformKey) {
          newMarker.Platform = platformKey;
          newMarker.Platforms = [platformKey];
        }
        if (hasValidFps) {
          newMarker.FpsWeightedSum = fpsWeightedAdd;
          newMarker.FpsWeightSeconds = fpsWeight;
          newMarker.LastFps = cleanFps;
        }
        tx.set(activeUserRef, newMarker);
      } else {
        const markerPatch = {
          LastSeenAt: nowIso,
          PlaytimeSeconds: inc(safeDelta),
        };
        if (sessionInc > 0) {
          markerPatch.SessionsCount = inc(sessionInc);
        }
        if (serverId) {
          markerPatch.ServerId = serverId;
          markerPatch.ServerIds = FieldValue.arrayUnion(serverId);
        }
        if (platformKey) {
          markerPatch.Platform = platformKey;
          markerPatch.Platforms = FieldValue.arrayUnion(platformKey);
        }
        if (hasValidFps) {
          markerPatch.FpsWeightedSum = inc(fpsWeightedAdd);
          markerPatch.FpsWeightSeconds = inc(fpsWeight);
          markerPatch.LastFps = cleanFps;
        }
        tx.set(activeUserRef, markerPatch, {merge: true});
      }

      const existingServers = (markerData && Array.isArray(markerData.ServerIds)) ?
        markerData.ServerIds :
        [];
      const isNewServerToday = Boolean(
          serverId && !existingServers.includes(serverId),
      );

      const serverPatch = {
        PlaytimeSeconds: inc(safeDelta),
      };
      if (isNewServerToday) {
        serverPatch.ActiveUsersCount = inc(1);
      }
      if (sessionInc > 0) {
        serverPatch.Sessions = inc(sessionInc);
      }

      const dayPatch = {
        Date: dateKey,
        UpdatedAt: nowIso,
        TotalPlaytimeSeconds: inc(safeDelta),
        ByServer: {
          [serverId]: serverPatch,
        },
      };
      if (!markerSnap.exists) {
        dayPatch.ActiveUsersCount = inc(1);
      }
      if (sessionInc > 0) {
        dayPatch.TotalSessions = inc(sessionInc);
      }
      if (platformKey) {
        dayPatch.PlatformPlaytimeSeconds = {
          [platformKey]: inc(safeDelta),
        };
      }
      if (hasValidFps) {
        dayPatch.FpsWeightedSum = inc(fpsWeightedAdd);
        dayPatch.FpsWeightSeconds = inc(fpsWeight);
        if (platformKey) {
          dayPatch.PlatformFps = {
            [platformKey]: {
              WeightedSum: inc(fpsWeightedAdd),
              WeightSeconds: inc(fpsWeight),
            },
          };
        }
      }
      tx.set(dayRef, dayPatch, {merge: true});

      const lifetimePatch = {
        TotalPlaytimeSeconds: inc(safeDelta),
      };
      if (sessionInc > 0) {
        lifetimePatch.TotalSessions = inc(sessionInc);
      }
      if (platformKey) {
        lifetimePatch.PlatformPlaytimeSeconds = {
          [platformKey]: inc(safeDelta),
        };
      }
      if (hasValidFps) {
        lifetimePatch.FpsWeightedSum = inc(fpsWeightedAdd);
        lifetimePatch.FpsWeightSeconds = inc(fpsWeight);
      }
      tx.set(
          overviewRef,
          {
            UpdatedAt: nowIso,
            Lifetime: lifetimePatch,
          },
          {merge: true},
      );
    });
  } catch (err) {
    logger.warn(
        `[analyticsTracker] recordPlaytimeAnalytics warning ` +
        `(${uid}): ${err.message}`,
    );
  }
}

module.exports = {
  getVietnamDateKey,
  normalizePlatformKey,
  recordDailyActiveUser,
  trackGameplayEvent,
  recordPlaytimeAnalytics,
};
