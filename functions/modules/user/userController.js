const {HttpsError} = require("firebase-functions/v2/https");
const {onCallSecure} = require("../shared/secureCall");
const {
  consumePersistent,
  getClientIp,
  buildRateLimitError,
} = require("../shared/rateLimiter");
const {onDocumentWritten} = require("firebase-functions/v2/firestore");
const logger = require("firebase-functions/logger");
const admin = require("firebase-admin");
const {resolveShard} = require("../shared/serverGuard");
const {computeTeamCombatPower} = require("../shared/combatPower");
const {recordPlayerActivityInBatch} = require("../shared/playerLogger");
const {
  syncPlayerLeaderboardSummary,
} = require("../leaderboard/leaderboardSync");
const {
  recordDailyActiveUser,
} = require("../analytics/analyticsTracker");
const {
  sanitizeSessionId,
  resolveSessionId,
  shouldClaimActiveSession,
} = require("./sessionGuardHelper");

const VALID_ROLES = [
  "player", "tester", "whitelist", "developer", "manager", "admin",
];
const MAINTENANCE_BYPASS_ROLES = [
  "admin", "manager", "tester", "whitelist", "developer",
];
const MAX_TEAM_SIZE = 5;
const FULL_PROFILE_RAM_TTL_MS = 30 * 1000;
const FULL_PROFILE_RAM_MAX_ENTRIES = 200;
const fullProfileRamCache = new Map();

/**
 * Bắt buộc người gọi phải đăng nhập (Firebase Auth) và trả về UID thật.
 * KHÔNG BAO GIỜ tin userId do client gửi lên.
 * @param {object} request Yêu cầu Callable
 * @param {string} actionLabel Mô tả hành động (dùng cho thông báo lỗi)
 * @return {string} UID của người gọi
 */
function requireCallerUid(request, actionLabel) {
  if (!request.auth || !request.auth.uid) {
    throw new HttpsError(
        "unauthenticated",
        `Yêu cầu đăng nhập trước khi ${actionLabel}.`,
    );
  }
  return request.auth.uid;
}

/**
 * Xác định UID đích. Người chơi chỉ thao tác trên chính mình; chỉ Admin
 * (token role === "admin") mới được chỉ định userId khác.
 * @param {object} request Yêu cầu Callable
 * @param {string} actionLabel Mô tả hành động
 * @return {string} UID đích
 */
function resolveTargetUid(request, actionLabel) {
  const callerUid = requireCallerUid(request, actionLabel);
  const requested = request.data && request.data.userId;
  if (!requested || requested === callerUid) return callerUid;

  const role = request.auth.token && request.auth.token.role;
  if (role === "admin") return String(requested);

  throw new HttpsError(
      "permission-denied",
      "Bạn không có quyền thao tác trên dữ liệu người dùng khác.",
  );
}

/**
 * Suy ra loại tài khoản từ Auth token (không tin dữ liệu client gửi).
 * @param {object} request Yêu cầu Callable
 * @return {{provider: string, counterField: string}} Loại tài khoản
 */
function getAccountKind(request) {
  const firebase = request.auth && request.auth.token &&
    request.auth.token.firebase;
  const identities = firebase && firebase.identities;
  if (identities) {
    if (Array.isArray(identities["google.com"]) &&
        identities["google.com"].length > 0) {
      return {provider: "Google", counterField: "GoogleCount"};
    }
    if (Array.isArray(identities.password) &&
        identities.password.length > 0) {
      return {provider: "Email", counterField: "EmailCount"};
    }
  }

  const signIn = firebase && firebase.sign_in_provider;

  if (signIn === "google.com") {
    return {provider: "Google", counterField: "GoogleCount"};
  }
  if (signIn === "anonymous") {
    return {provider: "Guest", counterField: "GuestCount"};
  }
  return {provider: "Email", counterField: "EmailCount"};
}

/**
 * 1. Hàm lưu hoặc cập nhật thông tin UserProfile (Callable onCall)
 * Ghi dữ liệu vào document Users/{userId} trên Firestore qua Admin SDK
 */
exports.saveUserProfile = onCallSecure("saveUserProfile", async (request) => {
  // Bắt buộc đăng nhập; chỉ ghi hồ sơ của chính người gọi
  const targetUid = requireCallerUid(request, "lưu hồ sơ");

  // Username chỉ là tên hiển thị -> làm sạch; Email/Provider lấy từ Auth token
  const rawUsername = request.data && request.data.username;
  const username = String(rawUsername || "").trim().slice(0, 32);
  const email = String(
      (request.auth.token && request.auth.token.email) || "",
  );
  const provider = getAccountKind(request).provider;
  const now = new Date().toISOString();

  const db = admin.firestore();
  const userRef = db.collection("Users").doc(targetUid);
  const snap = await userRef.get();

  // Chống spam tạo hàng loạt tài khoản mới từ cùng 1 IP (20 tài khoản/giờ)
  if (!snap.exists) {
    const signupCheck = await consumePersistent(
        `signup|ip|${getClientIp(request)}`, 20, 3600);
    if (!signupCheck.allowed) {
      throw buildRateLimitError(signupCheck.retryAfterSec);
    }
  }

  const userDict = {
    UserId: targetUid,
    Email: email,
    LastLogin: now,
  };
  if (username || !snap.exists) {
    userDict.Username = username;
  }

  const snapData = (snap.exists && snap.data()) || {};

  if (!snap.exists) {
    userDict.CreatedAt = now;
    userDict.Role = "player";
    userDict.Status = "active";
    userDict.IsBanned = false;
    userDict.Provider = provider;
    try {
      await admin.auth().setCustomUserClaims(targetUid, {role: "player"});
    } catch (claimErr) {
      logger.warn(`[saveUserProfile] Set claim failed: ${claimErr.message}`);
    }
  } else if ((!snapData.Provider || snapData.Provider === "Guest") &&
             provider !== "Guest") {
    userDict.Provider = provider;
    userDict.LinkedAt = now;
  }

  await userRef.set(userDict, {merge: true});

  const currentRole = (snap.exists && snap.data() && snap.data().Role) ?
    snap.data().Role : "player";

  const status = snapData.Status || "active";
  const isBanned = Boolean(snapData.IsBanned);
  const resolvedProvider = userDict.Provider || snapData.Provider || provider;
  const isNewUser = !snap.exists;
  const wasGuestLinked = Boolean(
      snap.exists &&
      (!snapData.Provider || snapData.Provider === "Guest") &&
      provider !== "Guest",
  );

  await recordDailyActiveUser({
    uid: targetUid,
    provider: resolvedProvider,
    isLogin: true,
    isNewUser,
    isGuestLinked: wasGuestLinked,
  });

  logger.info(
      `[saveUserProfile] UID: ${targetUid} ` +
      `(${username}, ${currentRole}, Provider: ${resolvedProvider})`,
  );

  return {
    success: true,
    message: "Lưu hồ sơ người dùng thành công.",
    profile: {
      userId: targetUid,
      username: userDict.Username !== undefined ?
        userDict.Username : (snapData.Username || ""),
      email: email,
      role: currentRole,
      status: status,
      isBanned: isBanned,
      provider: resolvedProvider,
      lastLogin: now,
    },
  };
});

/**
 * 2. Hàm tăng bộ đếm thống kê tài khoản (Callable onCall)
 * Tăng trường trong Counters/AccountStats & DailyStats/{todayStr}
 */
exports.incrementAccountCount = onCallSecure("incrementAccountCount", async (request) => {
  // Bắt buộc đăng nhập; loại tài khoản suy ra từ Auth token (không tin client)
  const callerUid = requireCallerUid(request, "ghi nhận tài khoản");
  const accountType = getAccountKind(request).counterField;

  const db = admin.firestore();
  const statsRef = db.collection("Counters").doc("AccountStats");
  const markerRef = db.collection("CounterMarkers").doc(callerUid);

  const now = new Date();
  const pad = (n) => String(n).padStart(2, "0");
  const todayStr =
    `${now.getFullYear()}-${pad(now.getMonth() + 1)}-${pad(now.getDate())}`;
  const dailyDocRef = statsRef.collection("DailyStats").doc(todayStr);

  // Mỗi tài khoản chỉ được tính vào bộ đếm đúng 1 lần (chống spam tăng số)
  const counted = await db.runTransaction(async (transaction) => {
    const markerSnap = await transaction.get(markerRef);
    if (markerSnap.exists) return false;

    transaction.set(markerRef, {
      AccountType: accountType,
      CountedAt: now.toISOString(),
    });
    transaction.set(
        statsRef,
        {[accountType]: admin.firestore.FieldValue.increment(1)},
        {merge: true},
    );
    transaction.set(
        dailyDocRef,
        {
          Date: todayStr,
          PlayerCount: admin.firestore.FieldValue.increment(1),
          [accountType]: admin.firestore.FieldValue.increment(1),
          LastUpdated: now.toLocaleString("vi-VN"),
        },
        {merge: true},
    );
    return true;
  });

  logger.info(
      `[incrementAccountCount] UID ${callerUid}: ${accountType} ` +
      `(${counted ? "+1" : "đã tính trước đó"}, Daily: ${todayStr})`,
  );

  return {
    success: true,
    accountType: accountType,
    date: todayStr,
    counted: counted,
  };
});

/**
 * 3. Cấp phát tên "GuestX" kế tiếp (Callable onCall)
 * Sử dụng Transaction server-side đảm bảo atomic và chống trùng lặp
 */
exports.allocateGuestUsername = onCallSecure("allocateGuestUsername", async (request) => {
  requireCallerUid(request, "xin cấp tên khách");
  const db = admin.firestore();
  const statsRef = db.collection("Counters").doc("AccountStats");

  const guestUsername = await db.runTransaction(async (transaction) => {
    const snap = await transaction.get(statsRef);
    let currentSequence = 0;
    if (snap.exists && snap.data()) {
      if (snap.data().GuestSequence) {
        currentSequence = snap.data().GuestSequence;
      } else if (snap.data().GuestCount) {
        currentSequence = snap.data().GuestCount;
      }
    }

    const newSequence = currentSequence + 1;
    transaction.set(
        statsRef,
        {GuestSequence: newSequence},
        {merge: true},
    );

    return `Guest${newSequence}`;
  });

  logger.info(`[allocateGuestUsername] Cấp phát: ${guestUsername}`);

  return {
    success: true,
    username: guestUsername,
  };
});

/**
 * 4. Cập nhật thời gian đăng nhập mới nhất (LastLogin) (Callable onCall)
 */
exports.updateLastLogin = onCallSecure("updateLastLogin", async (request) => {
  const targetUid = requireCallerUid(request, "cập nhật LastLogin");

  const now = new Date().toISOString();
  const db = admin.firestore();
  const rawSessionId = request.data && request.data.sessionId;
  const claimSession = Boolean(request.data && request.data.claimSession);
  const userUpdates = {LastLogin: now};

  if (sanitizeSessionId(rawSessionId) || claimSession) {
    const activeSessionId = resolveSessionId(rawSessionId);
    userUpdates.ActiveSessionId = activeSessionId;
    userUpdates.ActiveSessionUpdatedAt = now;
  }

  await db.collection("Users").doc(targetUid).set(
      userUpdates,
      {merge: true},
  );

  await recordDailyActiveUser({
    uid: targetUid,
    isLogin: true,
  });

  logger.info(`[updateLastLogin] Cập nhật LastLogin cho UID: ${targetUid}`);

  return {
    success: true,
    userId: targetUid,
    lastLogin: now,
    activeSessionId: userUpdates.ActiveSessionId || "",
  };
});

/**
 * 5. Lấy thông tin UserProfile (Callable onCall)
 */
exports.getUserProfile = onCallSecure("getUserProfile", async (request) => {
  const targetUid = resolveTargetUid(request, "xem hồ sơ");

  const db = admin.firestore();
  const snap = await db.collection("Users").doc(targetUid).get();

  if (!snap.exists) {
    throw new HttpsError(
        "not-found",
        `Không tìm thấy UserProfile cho UID: ${targetUid}`,
    );
  }

  return {
    success: true,
    profile: snap.data(),
  };
});

/**
 * 6. Đổi vai trò (Role) cho người dùng (Callable onCall)
 * Chỉ tài khoản có Token role === 'admin' mới được phép thực thi
 */
exports.setUserRole = onCallSecure("setUserRole", async (request) => {
  const isCallerAdmin = request.auth && request.auth.token &&
    request.auth.token.role === "admin";

  if (!isCallerAdmin) {
    throw new HttpsError(
        "permission-denied",
        "Chỉ Admin mới có quyền thay đổi vai trò người dùng.",
    );
  }

  const targetUid = request.data && request.data.targetUid;
  const newRole = request.data && request.data.role;
  const validRoles = ["player", "manager", "admin"];

  if (!targetUid || !newRole || !validRoles.includes(newRole)) {
    throw new HttpsError(
        "invalid-argument",
        `Dữ liệu không hợp lệ. Role: ${validRoles.join(", ")}`,
    );
  }

  // 1. Cập nhật Firebase Custom Claims trong Token Auth
  await admin.auth().setCustomUserClaims(targetUid, {role: newRole});

  // 2. Cập nhật trường Role trong Firestore Users/{targetUid}
  const db = admin.firestore();
  await db.collection("Users").doc(targetUid).set(
      {Role: newRole},
      {merge: true},
  );

  logger.info(`[setUserRole] Cập nhật UID: ${targetUid} -> Role: ${newRole}`);

  return {
    success: true,
    message: `Đã cập nhật role thành '${newRole}' cho user ${targetUid}`,
    targetUid: targetUid,
    role: newRole,
  };
});

/**
 * 7. Firestore Trigger: Tự động đồng bộ Custom Claim khi Role thay đổi
 * Kích hoạt khi có bất kỳ ai sửa trường Role trong document Users/{userId}
 * (Kể cả khi bạn dùng chuột sửa trực tiếp trên Firebase Console Web)
 */
exports.onUserRoleChanged = onDocumentWritten(
    "Users/{userId}",
    async (event) => {
      const dataAfter = event.data && event.data.after &&
        event.data.after.data();
      const dataBefore = event.data && event.data.before &&
        event.data.before.data();

      // Nếu document bị xóa thì không cần xử lý
      if (!dataAfter) {
        return null;
      }

      const rawRoleAfter = String(dataAfter.Role || "player").trim();
      const roleAfter = rawRoleAfter.toLowerCase();
      const roleBefore = dataBefore && dataBefore.Role ?
        String(dataBefore.Role).trim().toLowerCase() : null;

      // Chỉ cập nhật khi trường Role có sự thay đổi
      if (roleAfter !== roleBefore) {
        const userId = event.params.userId;

        // Chặn role lạ: khôi phục về role trước đó (hoặc "player")
        if (!VALID_ROLES.includes(roleAfter)) {
          const safeRole = (roleBefore && VALID_ROLES.includes(roleBefore)) ?
            roleBefore : "player";
          logger.warn(
              `[onUserRoleChanged] UID: ${userId} - Role '${rawRoleAfter}' ` +
              `không hợp lệ, khôi phục '${safeRole}'.`,
          );
          try {
            await admin.firestore().collection("Users").doc(userId)
                .set({Role: safeRole}, {merge: true});
          } catch (err) {
            logger.error(
                `[onUserRoleChanged] Lỗi khôi phục Role UID: ${userId} ` +
                `- ${err.message}`,
            );
          }
          return null;
        }

        try {
          await admin.auth().setCustomUserClaims(userId, {role: roleAfter});
          logger.info(
              `[onUserRoleChanged] UID: ${userId} -> Role: ${roleAfter}`,
          );
        } catch (err) {
          logger.error(
              `[onUserRoleChanged] Lỗi UID: ${userId} - ${err.message}`,
          );
        }
      }

      return null;
    },
);

/**
 * Kiểm tra trạng thái bảo trì của server ngay tại Backend (không tin client).
 * Người dùng chỉ được vào khi server mở, hoặc server bảo trì nhưng bật
 * AllowTesterWhitelist và Role (lấy từ Firestore, không phải từ client)
 * thuộc nhóm được phép.
 * @param {object} shardDb Firestore shard của server
 * @param {object} defaultDb Firestore default (Master)
 * @param {string} uid UID người chơi
 * @param {object} request Yêu cầu Callable
 * @return {Promise<void>}
 */
async function assertServerAccessible(shardDb, defaultDb, uid, request) {
  const isTrue = (v) => v === true || String(v).toLowerCase() === "true";

  // 1. Kiểm tra bảo trì toàn hệ thống (GameInfo/Information trên Master DB)
  try {
    const globalSnap = await defaultDb.collection("GameInfo").doc("Information").get();
    if (globalSnap.exists && globalSnap.data() && isTrue(globalSnap.data().Maintenance)) {
      const globalCfg = globalSnap.data();
      throw new HttpsError(
          "failed-precondition",
          globalCfg.MaintenanceMessage || "Hệ thống hiện tại đang bảo trì. Vui lòng quay lại game sau.",
      );
    }
  } catch (e) {
    if (e instanceof HttpsError) throw e;
    logger.warn(`[assertServerAccessible] Lỗi đọc GameInfo/Information: ${e.message}`);
  }

  let cfg = null;
  try {
    const snap = await shardDb.collection("ServerConfig").doc("Config").get();
    if (snap.exists) cfg = snap.data();
  } catch (e) {
    logger.warn(`[assertServerAccessible] Lỗi đọc ServerConfig: ${e.message}`);
  }
  if (!cfg) {
    try {
      const snap = await defaultDb.collection("ServerConfig")
          .doc("Config").get();
      if (snap.exists) cfg = snap.data();
    } catch (e) {
      // Không có cấu hình => coi như server đang mở
    }
  }

  let role = String(
      (request.auth.token && request.auth.token.role) || "player",
  ).toLowerCase();
  let isBanned = false;
  try {
    const uSnap = await defaultDb.collection("Users").doc(uid).get();
    if (uSnap.exists && uSnap.data()) {
      const uData = uSnap.data();
      if (uData.Role) {
        role = String(uData.Role).toLowerCase();
      }
      isBanned = uData.IsBanned === true ||
        String(uData.Status || "").toLowerCase() === "banned";
    }
  } catch (e) {
    // Giữ role từ token
  }

  if (cfg && isTrue(cfg.Maintenance)) {
    const allowed = !isBanned &&
      isTrue(cfg.AllowTesterWhitelist) &&
      MAINTENANCE_BYPASS_ROLES.includes(role);
    if (!allowed) {
      throw new HttpsError(
          "failed-precondition",
          cfg.MaintenanceMessage || "Máy chủ đang bảo trì. Vui lòng quay lại sau.",
      );
    }
  }

  return {
    role: role || "player",
    isBanned: isBanned,
  };
}

/**
 * 8. Lấy toàn bộ 6 Document trong UserData của người chơi tại Server Shard.
 * Nếu là TÂN THỦ: Server tự khởi tạo dữ liệu mặc định (Vàng, Gems, Hero)
 * bằng Firebase Admin SDK trên Server để đảm bảo chống hack 100%.
 */
exports.getInitialUserData = onCallSecure("getInitialUserData", async (request) => {
  const targetUid = resolveTargetUid(request, "tải dữ liệu người chơi");

  const {FieldValue} = require("firebase-admin/firestore");

  const defaultDb = admin.firestore();
  const {serverId, shardDb} = await resolveShard(
      request.data && request.data.serverId,
  );

  // Kiểm tra bảo trì / whitelist tại Backend
  const accessInfo = await assertServerAccessible(shardDb, defaultDb, targetUid, request);

  try {
    const now = new Date().toISOString();
    const callerUid = request.auth && request.auth.uid;
    const claimActiveSession = shouldClaimActiveSession(callerUid, targetUid);
    const masterUserUpdate = {
      LastServerId: serverId,
      LastLogin: now,
    };
    let activeSessionId = "";
    if (claimActiveSession) {
      activeSessionId = resolveSessionId(request.data && request.data.sessionId);
      masterUserUpdate.ActiveSessionId = activeSessionId;
      masterUserUpdate.ActiveSessionUpdatedAt = now;
      masterUserUpdate.ActiveSessionServerId = serverId;
    }

    // 1. Ghi nhận LastServerId và ActiveSessionId mới vào Database default (Master)
    await defaultDb.collection("Users").doc(targetUid).set(
        masterUserUpdate,
        {merge: true},
    );

    const userDocRef = shardDb.collection("Users").doc(targetUid);
    const userDataCol = userDocRef.collection("UserData");

    // 2. Đọc 7 Document trong UserData (bao gồm GachaState)
    const [
      profileSnap,
      walletSnap,
      heroesSnap,
      formationSnap,
      inventorySnap,
      progressSnap,
      gachaStateSnap,
      equipmentsSnap,
    ] = await Promise.all([
      userDataCol.doc("Profile").get(),
      userDataCol.doc("Wallet").get(),
      userDataCol.doc("Heroes").get(),
      userDataCol.doc("Formation").get(),
      userDataCol.doc("Inventory").get(),
      userDataCol.doc("Progress").get(),
      userDataCol.doc("GachaState").get(),
      userDataCol.doc("Equipments").get(),
    ]);

    // 3. Nếu chưa có Profile => TÂN THỦ lần đầu vào Server Shard này
    if (!profileSnap.exists) {
      const inGameName = "";

      // Khởi tạo bộ dữ liệu tân thủ chuẩn mực từ Server (tên trống, chưa đặt tên)
      const defaultProfile = {
        InGameName: inGameName,
        Level: 1,
        Exp: 0,
        AvatarId: "avatar_hitomi_01",
        FrameId: "frame_default",
        RenameCount: 0,
        TotalCombatPower: 1200,
      };

      const defaultWallet = {
        Gold: 50000,
        Gems: 1200,
        Energy: 120,
        MaxEnergy: 120,
        LastEnergyRecover: Math.floor(Date.now() / 1000),
      };

      const defaultHeroes = {
        hero_hitomi: {
          HeroId: "hero_hitomi",
          Level: 1,
          Star: 1,
          Quality: 0,
          Exp: 0,
          SkillLvs: [1, 1, 1],
          EquippedItemIds: [],
        },
      };

      const defaultFormation = {
        ActiveTeamIndex: 1,
        Team1: [{HeroId: "hero_hitomi", SlotIndex: 4}],
        Team2: [],
        Team3: [],
      };

      const defaultInventory = {
        item_01: 50, // Chip cải tiến sơ cấp (+200 XP)
        item_02: 20, // Chip cải tiến trung cấp (+2,000 XP)
        item_03: 5, // Chip cải tiến cao cấp (+20,000 XP)
        item_04: 10, // Lỗi cộng hưởng sơ cấp (Triệu hồi sơ cấp)
        item_05: 5, // Lỗi cộng hưởng cao cấp (Triệu hồi giới hạn)
        item_06: 10, // Lõi thăng hoa (Tăng phẩm chất tướng)
        item_07: 30, // Đá cường hóa (Cường hóa trang bị)
      };

      // Kho trang bị (thực thể riêng): tân thủ bắt đầu với kho rỗng
      const defaultEquipments = {};

      const defaultProgress = {
        MaxStage: "1-1",
        StarsWon: {},
        CompletedTutorials: [],
      };

      // Ghi nguyên tử (Atomic Batch Write) trên Server bằng Admin SDK
      const batch = shardDb.batch();
      batch.set(userDataCol.doc("Profile"), defaultProfile);
      batch.set(userDataCol.doc("Wallet"), defaultWallet);
      batch.set(userDataCol.doc("Heroes"), defaultHeroes);
      batch.set(userDataCol.doc("Formation"), defaultFormation);
      batch.set(userDataCol.doc("Inventory"), defaultInventory);
      batch.set(userDataCol.doc("Progress"), defaultProgress);
      batch.set(userDataCol.doc("Equipments"), defaultEquipments);

      recordPlayerActivityInBatch(batch, shardDb, targetUid, {
        serverId,
        category: "AUTH",
        action: "INIT_NEWBIE_DATA",
        summary:
          `Khởi tạo nhân vật tân thủ '${inGameName || "(chưa đặt tên)"}' ` +
          `tại ${serverId} ` +
          `(+${defaultWallet.Gold} Vàng, +${defaultWallet.Gems} Ngọc, ` +
          `Tướng hero_hitomi)`,
        walletBefore: {Gold: 0, Gems: 0, Energy: 0},
        walletAfter: defaultWallet,
        itemsDelta: {
          Consumed: [],
          Rewarded: defaultInventory,
        },
        metadata: {
          inGameName,
          starterHeroId: "hero_hitomi",
          totalCombatPower: defaultProfile.TotalCombatPower,
        },
        createdAt: now,
      });

      await batch.commit();
      await syncPlayerLeaderboardSummary(
          shardDb,
          targetUid,
          {
            profile: defaultProfile,
            heroes: defaultHeroes,
            equipments: defaultEquipments,
            formation: defaultFormation,
            progress: defaultProgress,
          },
          {force: true, serverId},
      );

      // Cập nhật ServerCharacters ở database (default) để hiển thị tóm tắt
      await defaultDb.collection("Users").doc(targetUid).set(
          {
            ServerCharacters: {
              [serverId]: {
                Name: defaultProfile.InGameName,
                Level: 1,
                AvatarId: defaultProfile.AvatarId,
              },
            },
          },
          {merge: true},
      );

      logger.info(
          `[getInitialUserData] Khởi tạo tân thủ: ${targetUid} (${serverId})`,
      );

      return {
        success: true,
        isNewPlayer: true,
        activeSessionId: activeSessionId,
        userRole: (accessInfo && accessInfo.role) || "player",
        profile: defaultProfile,
        wallet: defaultWallet,
        heroes: defaultHeroes,
        formation: defaultFormation,
        inventory: defaultInventory,
        progress: defaultProgress,
        equipments: defaultEquipments,
        gachaState: {
          PityByGroup: {},
          TotalRollsByBanner: {},
          LastUpdated: "",
        },
      };
    }

    // 4. Nếu người chơi đã có dữ liệu => Trả về toàn bộ dữ liệu 6 Document
    logger.info(
        `[getInitialUserData] Tải dữ liệu: ${targetUid} (${serverId})`,
    );

    const inventoryData = inventorySnap.data() || {};

    // Tự động chuyển đổi các mã ID vật phẩm cũ (legacy) sang ID mới nếu có
    const legacyKeys = ["ticket_gacha_standard", "item_exp_book_small", "ticket_gacha_limited"];
    const hasLegacy = legacyKeys.some((k) => inventoryData[k] !== undefined);

    if (hasLegacy) {
      const invUpdates = {};
      if (inventoryData.ticket_gacha_standard !== undefined) {
        const qty = Number(inventoryData.ticket_gacha_standard) || 0;
        invUpdates.item_04 = (Number(inventoryData.item_04) || 0) + qty;
        invUpdates.ticket_gacha_standard = FieldValue.delete();
        inventoryData.item_04 = invUpdates.item_04;
        delete inventoryData.ticket_gacha_standard;
      }
      if (inventoryData.ticket_gacha_limited !== undefined) {
        const qty = Number(inventoryData.ticket_gacha_limited) || 0;
        invUpdates.item_05 = (Number(inventoryData.item_05) || 0) + qty;
        invUpdates.ticket_gacha_limited = FieldValue.delete();
        inventoryData.item_05 = invUpdates.item_05;
        delete inventoryData.ticket_gacha_limited;
      }
      if (inventoryData.item_exp_book_small !== undefined) {
        const qty = Number(inventoryData.item_exp_book_small) || 0;
        invUpdates.item_01 = (Number(inventoryData.item_01) || 0) + qty;
        invUpdates.item_exp_book_small = FieldValue.delete();
        inventoryData.item_01 = invUpdates.item_01;
        delete inventoryData.item_exp_book_small;
      }
      if (inventoryData.item_02 === undefined) {
        invUpdates.item_02 = 20;
        inventoryData.item_02 = 20;
      }
      if (inventoryData.item_03 === undefined) {
        invUpdates.item_03 = 5;
        inventoryData.item_03 = 5;
      }

      try {
        await userDataCol.doc("Inventory").set(invUpdates, {merge: true});
        logger.info(
            `[getInitialUserData] Đã tự động chuyển đổi vật phẩm cũ cho UID ${targetUid}`,
            invUpdates,
        );
      } catch (migErr) {
        logger.warn(`[getInitialUserData] Lỗi chuyển đổi vật phẩm cũ: ${migErr.message}`);
      }
    }

    const rawGacha = (gachaStateSnap.exists && gachaStateSnap.data()) || {};
    let gachaLastUpdated = "";
    if (typeof rawGacha.LastUpdated === "string") {
      gachaLastUpdated = rawGacha.LastUpdated;
    } else if (
      rawGacha.LastUpdated &&
      typeof rawGacha.LastUpdated.toDate === "function"
    ) {
      gachaLastUpdated = rawGacha.LastUpdated.toDate().toISOString();
    }

    return {
      success: true,
      isNewPlayer: false,
      activeSessionId: activeSessionId,
      userRole: (accessInfo && accessInfo.role) || "player",
      profile: profileSnap.data() || {},
      wallet: walletSnap.data() || {},
      heroes: heroesSnap.data() || {},
      formation: formationSnap.data() || {},
      inventory: inventoryData,
      progress: progressSnap.data() || {},
      equipments: equipmentsSnap.data() || {},
      gachaState: {
        PityByGroup: rawGacha.PityByGroup || {},
        TotalRollsByBanner: rawGacha.TotalRollsByBanner || {},
        LastUpdated: gachaLastUpdated,
      },
    };
  } catch (error) {
    logger.error(`[getInitialUserData] Lỗi: ${error.message}`);
    const msg = error.message || "Lỗi xử lý nạp dữ liệu tại máy chủ.";
    throw new HttpsError("internal", msg);
  }
});

/**
 * 9. Lưu đội hình chiến đấu (Formation) và cập nhật Lực Chiến Tổng (Callable)
 * Ghi dữ liệu vào Users/{userId}/UserData/Formation & Profile trên Server Shard
 */
exports.saveUserFormation = onCallSecure("saveUserFormation", async (request) => {
  const targetUid = resolveTargetUid(request, "lưu đội hình");

  const data = request.data || {};
  const {serverId, shardDb} = await resolveShard(data.serverId);
  const activeTeamIndex = Number(data.ActiveTeamIndex) || 1;

  const sanitizeTeam = (arr) => {
    if (!Array.isArray(arr)) return [];
    const seenHeroes = new Set();
    const seenSlots = new Set();
    const result = [];

    for (let i = 0; i < arr.length; i++) {
      const item = arr[i];
      if (!item) continue;
      const heroId = String(item.HeroId || item.heroId || "").trim();
      const slotIndex = Number(
        item.SlotIndex !== undefined ? item.SlotIndex : item.slotIndex,
      );

      if (!heroId || Number.isNaN(slotIndex)) continue;
      if (slotIndex < 0 || slotIndex > 8) continue;
      if (seenHeroes.has(heroId.toLowerCase())) continue;
      if (seenSlots.has(slotIndex)) continue;

      seenHeroes.add(heroId.toLowerCase());
      seenSlots.add(slotIndex);
      result.push({
        HeroId: heroId,
        SlotIndex: slotIndex,
      });

      if (result.length >= MAX_TEAM_SIZE) break;
    }
    return result;
  };

  const formationDoc = {
    ActiveTeamIndex: Math.min(Math.max(activeTeamIndex, 1), 3),
    Team1: sanitizeTeam(data.Team1),
    Team2: sanitizeTeam(data.Team2),
    Team3: sanitizeTeam(data.Team3),
  };

  const activeTeamKey = `Team${formationDoc.ActiveTeamIndex}`;
  if (!formationDoc[activeTeamKey] || formationDoc[activeTeamKey].length < 1) {
    throw new HttpsError(
        "invalid-argument",
        "Đội hình xuất trận phải có ít nhất 1 nhân vật.",
    );
  }

  try {
    const userDataCol = shardDb
        .collection("Users")
        .doc(targetUid)
        .collection("UserData");

    // Xác minh quyền sở hữu: mọi tướng trong 3 đội phải có trong UserData/Heroes
    const heroesSnap = await userDataCol.doc("Heroes").get();
    const heroesData = (heroesSnap.exists && heroesSnap.data()) || {};

    const allTeams = [
      ...formationDoc.Team1,
      ...formationDoc.Team2,
      ...formationDoc.Team3,
    ];
    for (const slot of allTeams) {
      if (!heroesData[slot.HeroId]) {
        throw new HttpsError(
            "permission-denied",
            `Người chơi chưa sở hữu tướng ${slot.HeroId}.`,
        );
      }
    }

    // Lực chiến do SERVER tính từ Heroes + HeroConfigs (bỏ qua giá trị client)
    const activeHeroIds = formationDoc[activeTeamKey].map((s) => s.HeroId);
    const equipSnap = await userDataCol.doc("Equipments").get();
    const equipmentsData = (equipSnap.exists && equipSnap.data()) || {};
    const totalCombatPower = await computeTeamCombatPower(
        activeHeroIds, heroesData, equipmentsData);

    const batch = shardDb.batch();
    batch.set(userDataCol.doc("Formation"), formationDoc);
    batch.set(
        userDataCol.doc("Profile"),
        {TotalCombatPower: totalCombatPower},
        {merge: true},
    );

    recordPlayerActivityInBatch(batch, shardDb, targetUid, {
      serverId,
      category: "HERO",
      action: "SAVE_FORMATION",
      summary:
        `Lưu đội hình xuất chiến (${activeTeamKey}: ` +
        `${activeHeroIds.join(", ")}) - Lực chiến: ${totalCombatPower}`,
      metadata: {
        activeTeamIndex: formationDoc.ActiveTeamIndex,
        activeHeroIds,
        totalCombatPower,
      },
    });

    await batch.commit();
    await syncPlayerLeaderboardSummary(
        shardDb,
        targetUid,
        {
          heroes: heroesData,
          equipments: equipmentsData,
          formation: formationDoc,
        },
        {force: true, serverId},
    );

    logger.info(
        `[saveUserFormation] UID: ${targetUid} (${serverId}) - ` +
        `${activeTeamKey}: ${activeHeroIds.length} tướng, ` +
        `CP(server): ${totalCombatPower}`,
    );

    return {
      success: true,
      formation: formationDoc,
      totalCombatPower: totalCombatPower,
    };
  } catch (error) {
    logger.error(`[saveUserFormation] Lỗi: ${error.message}`);
    if (error instanceof HttpsError) throw error;
    const msg = error.message || "Lỗi lưu đội hình tại máy chủ.";
    throw new HttpsError("internal", msg);
  }
});

/**
 * 10. Lấy hồ sơ đầy đủ của một người chơi bất kỳ (dùng cho PanelPlayerProfile tổng quát):
 * - Bao gồm Profile, toàn bộ Tướng sở hữu (UserData/Heroes), trang bị đang mặc,
 *   cả 3 đội hình (Team1, Team2, Team3) + chỉ số tiến độ PVE & hạng Đấu trường.
 */
exports.getPlayerFullProfile = onCallSecure("getPlayerFullProfile", async (request) => {
  const callerUid = requireCallerUid(request, "xem hồ sơ người chơi");
  const data = request.data || {};
  const targetUserId = String(data.targetUserId || callerUid).trim();

  if (!targetUserId) {
    throw new HttpsError("invalid-argument", "Thiếu ID người chơi.");
  }

  const {serverId, shardDb} = await resolveShard(data.serverId);
  const cacheKey = `${serverId}:${targetUserId}`;
  const nowMs = Date.now();
  const ramHit = fullProfileRamCache.get(cacheKey);
  if (ramHit && nowMs - ramHit.updatedAtMs < FULL_PROFILE_RAM_TTL_MS) {
    return {
      success: true,
      profile: ramHit.profile,
    };
  }

  const targetUserDataCol = shardDb
      .collection("Users")
      .doc(targetUserId)
      .collection("UserData");
  const rankRef = shardDb
      .collection("Leaderboards")
      .doc("Arena")
      .collection("Rankings")
      .doc(targetUserId);

  const findOwnedHeroKey = (heroesMap, heroId) => {
    if (!heroesMap || typeof heroesMap !== "object" || !heroId) return null;
    if (heroesMap[heroId]) return heroId;
    const lower = String(heroId).trim().toLowerCase();
    const keys = Object.keys(heroesMap);
    for (let i = 0; i < keys.length; i++) {
      const k = keys[i];
      if (k.toLowerCase() === lower && heroesMap[k]) return k;
    }
    return null;
  };

  const sanitizeSlots = (arr, heroesMap) => {
    if (!Array.isArray(arr)) return [];
    const seenHeroes = new Set();
    const seenSlots = new Set();
    const result = [];
    const hasHeroDict = heroesMap && Object.keys(heroesMap).length > 0;

    for (let i = 0; i < arr.length; i++) {
      const item = arr[i];
      if (!item || typeof item !== "object") continue;
      const rawId = String(item.HeroId || item.heroId || "").trim();
      const rawSlot = item.SlotIndex !== undefined ?
        item.SlotIndex :
        item.slotIndex;
      const slotIndex = Number(rawSlot);
      if (!rawId || !Number.isFinite(slotIndex)) continue;
      const clampedSlot = Math.trunc(slotIndex);
      if (clampedSlot < 0 || clampedSlot > 8) continue;

      let resolvedId = rawId;
      if (hasHeroDict) {
        const owned = findOwnedHeroKey(heroesMap, rawId);
        if (!owned) continue;
        resolvedId = owned;
      }

      if (seenHeroes.has(resolvedId.toLowerCase())) continue;
      if (seenSlots.has(clampedSlot)) continue;

      seenHeroes.add(resolvedId.toLowerCase());
      seenSlots.add(clampedSlot);
      result.push({
        HeroId: resolvedId,
        SlotIndex: clampedSlot,
      });

      if (result.length >= MAX_TEAM_SIZE) break;
    }
    return result;
  };

  try {
    const [
      profileSnap,
      heroesSnap,
      equipSnap,
      formationSnap,
      progressSnap,
      rankSnap,
    ] = await Promise.all([
      targetUserDataCol.doc("Profile").get(),
      targetUserDataCol.doc("Heroes").get(),
      targetUserDataCol.doc("Equipments").get(),
      targetUserDataCol.doc("Formation").get(),
      targetUserDataCol.doc("Progress").get(),
      rankRef.get(),
    ]);

    if (!profileSnap.exists && !heroesSnap.exists) {
      throw new HttpsError(
          "not-found",
          "Không tìm thấy hồ sơ người chơi.",
      );
    }

    const profileData = (profileSnap.exists && profileSnap.data()) || {};
    const heroesData = (heroesSnap.exists && heroesSnap.data()) || {};
    const equipmentsData = (equipSnap.exists && equipSnap.data()) || {};
    const formationData = (formationSnap.exists && formationSnap.data()) || {};
    const progressData = (progressSnap.exists && progressSnap.data()) || {};
    const rankData = (rankSnap.exists && rankSnap.data()) || {};

    const activeTeamIndex = Math.min(
        Math.max(
            Math.trunc(
                Number(
                    formationData.ActiveTeamIndex ||
                    formationData.activeTeamIndex,
                ) || 1,
            ),
            1,
        ),
        3,
    );

    const team1 = sanitizeSlots(
        formationData.Team1 || formationData.team1,
        heroesData,
    );
    const team2 = sanitizeSlots(
        formationData.Team2 || formationData.team2,
        heroesData,
    );
    const team3 = sanitizeSlots(
        formationData.Team3 || formationData.team3,
        heroesData,
    );

    // Chỉ lấy trang bị đang mặc trên các tướng sở hữu (không lộ kho trang bị chưa mặc)
    const equippedOnly = {};
    const ownedKeys = Object.keys(heroesData);
    for (let i = 0; i < ownedKeys.length; i++) {
      const heroEntry = heroesData[ownedKeys[i]];
      if (heroEntry &&
          heroEntry.EquippedSlots &&
          typeof heroEntry.EquippedSlots === "object") {
        const uids = Object.values(heroEntry.EquippedSlots);
        for (let j = 0; j < uids.length; j++) {
          const eqUid = uids[j];
          if (eqUid && typeof eqUid === "string" && equipmentsData[eqUid]) {
            equippedOnly[eqUid] = equipmentsData[eqUid];
          }
        }
      }
    }

    const computeTeamCpSafe = async (teamSlots) => {
      if (!teamSlots || teamSlots.length === 0) return 0;
      const ids = teamSlots.map((s) => s.HeroId);
      const cp = await computeTeamCombatPower(ids, heroesData, equipmentsData);
      return Math.max(0, Math.round(Number(cp) || 0));
    };

    const [team1Cp, team2Cp, team3Cp] = await Promise.all([
      computeTeamCpSafe(team1),
      computeTeamCpSafe(team2),
      computeTeamCpSafe(team3),
    ]);

    const teamCps = [team1Cp, team2Cp, team3Cp];
    const activeCp = teamCps[activeTeamIndex - 1] || 0;
    const totalCombatPower = activeCp > 0 ?
      activeCp :
      Math.max(0, Math.round(Number(profileData.TotalCombatPower) || 0));

    let totalCampaignStars = 0;
    const starsMap = progressData.StarsWon || progressData.starsWon;
    if (starsMap && typeof starsMap === "object") {
      const vals = Object.values(starsMap);
      for (let i = 0; i < vals.length; i++) {
        totalCampaignStars += Math.max(0, Math.trunc(Number(vals[i]) || 0));
      }
    }

    const activeTeamSlots = [team1, team2, team3][activeTeamIndex - 1] || [];
    let avatarHeroId = String(rankData.AvatarHeroId || "");
    if (!avatarHeroId && activeTeamSlots.length > 0) {
      avatarHeroId = activeTeamSlots[0].HeroId;
    } else if (!avatarHeroId && team1.length > 0) {
      avatarHeroId = team1[0].HeroId;
    } else if (!avatarHeroId && ownedKeys.length > 0) {
      avatarHeroId = ownedKeys[0];
    } else if (!avatarHeroId) {
      avatarHeroId = "hero_hitomi";
    }

    const profile = {
      userId: targetUserId,
      inGameName: String(
          profileData.InGameName || rankData.InGameName || "Valkyrie",
      ),
      level: Math.max(
          1,
          Math.trunc(Number(profileData.Level || rankData.Level) || 1),
      ),
      avatarId: String(profileData.AvatarId || "avatar_default"),
      frameId: String(profileData.FrameId || "frame_default"),
      avatarHeroId,
      totalCombatPower,
      maxStage: String(progressData.MaxStage || progressData.maxStage || "1-1"),
      totalCampaignStars,
      arenaRank: Math.max(0, Math.trunc(Number(rankData.Rank) || 0)),
      arenaWins: Math.max(0, Math.trunc(Number(rankData.Wins) || 0)),
      arenaLosses: Math.max(0, Math.trunc(Number(rankData.Losses) || 0)),
      ownedHeroCount: ownedKeys.length,
      activeTeamIndex,
      team1,
      team2,
      team3,
      team1Cp,
      team2Cp,
      team3Cp,
      heroes: heroesData,
      equipments: equippedOnly,
    };

    if (fullProfileRamCache.size >= FULL_PROFILE_RAM_MAX_ENTRIES) {
      const oldestKey = fullProfileRamCache.keys().next().value;
      if (oldestKey !== undefined) {
        fullProfileRamCache.delete(oldestKey);
      }
    }
    fullProfileRamCache.set(cacheKey, {
      updatedAtMs: Date.now(),
      profile,
    });

    logger.info(
        `[getPlayerFullProfile] (${serverId}) target=${targetUserId} ` +
        `heroes=${ownedKeys.length} activeTeam=${activeTeamIndex}`,
    );

    return {
      success: true,
      profile,
    };
  } catch (error) {
    logger.error(`[getPlayerFullProfile] Lỗi: ${error.message}`);
    if (error instanceof HttpsError) throw error;
    const msg = error.message || "Lỗi tải hồ sơ người chơi.";
    throw new HttpsError("internal", msg);
  }
});

/**
 * Chuẩn hóa tên nhân vật thành document ID duy nhất (không phân biệt hoa/thường,
 * gom khoảng trắng thừa) để khóa trùng tên trong collection InGameNames.
 * @param {string} rawName Tên nhân vật thô
 * @return {string} Khóa document ID an toàn trên Firestore (hoặc rỗng)
 */
function buildInGameNameKey(rawName) {
  const collapsed = String(rawName || "")
      .trim()
      .replace(/\s+/g, " ")
      .toLowerCase();
  if (!collapsed) return "";
  let encoded = encodeURIComponent(collapsed);
  if (encoded === "." || encoded === "..") {
    encoded = encoded.replace(/\./g, "%2E");
  }
  return encoded;
}

/**
 * Đặt hoặc cập nhật tên hiển thị InGameName của người chơi tại
 * Users/{uid}/UserData/Profile (kiểm tra trùng tên nguyên tử qua InGameNames)
 * và đồng bộ PlayerName lên Summary BXH.
 */
exports.setPlayerInGameName = onCallSecure("setPlayerInGameName", async (request) => {
  const uid = requireCallerUid(request, "đặt tên nhân vật");
  const data = request.data || {};
  const rawName = String(data.inGameName || data.newName || "");
  const cleanName = rawName.trim().replace(/\s+/g, " ");

  if (cleanName.length < 2 || cleanName.length > 16) {
    throw new HttpsError(
        "invalid-argument",
        "Tên nhân vật phải từ 2 đến 16 ký tự.",
    );
  }
  if (/[<>{}\r\n\t]/.test(cleanName)) {
    throw new HttpsError(
        "invalid-argument",
        "Tên nhân vật không được chứa ký tự đặc biệt < > { }.",
    );
  }

  const newNameKey = buildInGameNameKey(cleanName);
  if (!newNameKey) {
    throw new HttpsError(
        "invalid-argument",
        "Tên nhân vật không hợp lệ.",
    );
  }

  const {serverId, shardDb} = await resolveShard(data.serverId);

  try {
    const profileRef = shardDb
        .collection("Users")
        .doc(uid)
        .collection("UserData")
        .doc("Profile");
    const newNameRef = shardDb
        .collection("InGameNames")
        .doc(newNameKey);

    const nextRenameCount = await shardDb.runTransaction(async (tx) => {
      const [profileSnap, newNameSnap] = await Promise.all([
        tx.get(profileRef),
        tx.get(newNameRef),
      ]);

      if (newNameSnap.exists) {
        const ownerData = newNameSnap.data() || {};
        if (ownerData.Uid && ownerData.Uid !== uid) {
          throw new HttpsError(
              "already-exists",
              "Tên nhân vật này đã có người sử dụng. Vui lòng chọn tên khác.",
          );
        }
      }

      const profileData = profileSnap.exists ? (profileSnap.data() || {}) : {};
      const oldNameKey = buildInGameNameKey(profileData.InGameName);

      let oldNameRefToRelease = null;
      if (oldNameKey && oldNameKey !== newNameKey) {
        const candidateOldRef = shardDb
            .collection("InGameNames")
            .doc(oldNameKey);
        const oldNameSnap = await tx.get(candidateOldRef);
        if (oldNameSnap.exists) {
          const oldOwner = oldNameSnap.data() || {};
          if (oldOwner.Uid === uid) {
            oldNameRefToRelease = candidateOldRef;
          }
        }
      }

      const renameCount =
        Math.max(0, Math.trunc(Number(profileData.RenameCount) || 0)) + 1;

      if (oldNameRefToRelease) {
        tx.delete(oldNameRefToRelease);
      }

      tx.set(newNameRef, {
        Uid: uid,
        InGameName: cleanName,
        NormalizedKey: newNameKey,
        UpdatedAt: new Date().toISOString(),
      });

      tx.set(
          profileRef,
          {
            InGameName: cleanName,
            RenameCount: renameCount,
          },
          {merge: true},
      );

      return renameCount;
    });

    fullProfileRamCache.delete(`${serverId}:${uid}`);

    shardDb
        .collection("Leaderboards")
        .doc("Summary")
        .collection("Rankings")
        .doc(uid)
        .update({PlayerName: cleanName})
        .catch(() => {});

    admin.firestore()
        .collection("Users")
        .doc(uid)
        .set(
            {
              ServerCharacters: {
                [serverId]: {
                  Name: cleanName,
                },
              },
            },
            {merge: true},
        )
        .catch(() => {});

    logger.info(
        `[setPlayerInGameName] (${serverId}) uid=${uid} ` +
        `name='${cleanName}' renameCount=${nextRenameCount}`,
    );

    return {
      success: true,
      inGameName: cleanName,
      renameCount: nextRenameCount,
    };
  } catch (error) {
    logger.error(`[setPlayerInGameName] Lỗi: ${error.message}`);
    if (error instanceof HttpsError) throw error;
    const msg = error.message || "Lỗi lưu tên nhân vật.";
    throw new HttpsError("internal", msg);
  }
});
