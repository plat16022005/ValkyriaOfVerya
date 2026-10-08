const {onCall, HttpsError} = require("firebase-functions/v2/https");
const {onDocumentWritten} = require("firebase-functions/v2/firestore");
const logger = require("firebase-functions/logger");
const admin = require("firebase-admin");

/**
 * 1. Hàm lưu hoặc cập nhật thông tin UserProfile (Callable onCall)
 * Ghi dữ liệu vào document Users/{userId} trên Firestore qua Admin SDK
 */
exports.saveUserProfile = onCall(async (request) => {
  const callerUid = request.auth ? request.auth.uid : null;
  const targetUid = (request.data && request.data.userId) || callerUid;

  if (!targetUid) {
    throw new HttpsError(
        "unauthenticated",
        "Yêu cầu đăng nhập hoặc cung cấp userId hợp lệ.",
    );
  }

  // Nếu người dùng đã login bằng token, không cho ghi đè UID của người khác
  if (callerUid && targetUid !== callerUid) {
    throw new HttpsError(
        "permission-denied",
        "Bạn không có quyền chỉnh sửa hồ sơ người dùng khác.",
    );
  }

  const username = (request.data && request.data.username) || "";
  const email = (request.data && request.data.email) || "";
  const now = new Date().toISOString();

  const db = admin.firestore();
  const userRef = db.collection("Users").doc(targetUid);
  const snap = await userRef.get();

  const userDict = {
    UserId: targetUid,
    Username: username,
    Email: email,
    LastLogin: now,
  };

  if (!snap.exists) {
    userDict.CreatedAt = now;
    userDict.Role = "player";
    try {
      await admin.auth().setCustomUserClaims(targetUid, {role: "player"});
    } catch (claimErr) {
      logger.warn(`[saveUserProfile] Set claim failed: ${claimErr.message}`);
    }
  }

  await userRef.set(userDict, {merge: true});

  const currentRole = (snap.exists && snap.data() && snap.data().Role) ?
    snap.data().Role : "player";

  logger.info(
      `[saveUserProfile] UID: ${targetUid} (${username}, ${currentRole})`,
  );

  return {
    success: true,
    message: "Lưu hồ sơ người dùng thành công.",
    profile: {
      userId: targetUid,
      username: username,
      email: email,
      role: currentRole,
      lastLogin: now,
    },
  };
});

/**
 * 2. Hàm tăng bộ đếm thống kê tài khoản (Callable onCall)
 * Tăng trường tương ứng trong Counters/AccountStats
 */
exports.incrementAccountCount = onCall(async (request) => {
  const accountType = request.data && request.data.accountType;
  const allowedFields = ["GuestCount", "EmailCount", "GoogleCount"];

  if (!accountType || !allowedFields.includes(accountType)) {
    throw new HttpsError(
        "invalid-argument",
        `Trường đếm không hợp lệ: ${accountType}`,
    );
  }

  const db = admin.firestore();
  const statsRef = db.collection("Counters").doc("AccountStats");

  await statsRef.set(
      {
        [accountType]: admin.firestore.FieldValue.increment(1),
      },
      {merge: true},
  );

  logger.info(`[incrementAccountCount] Tăng bộ đếm ${accountType} +1`);

  return {
    success: true,
    accountType: accountType,
  };
});

/**
 * 3. Cấp phát tên "GuestX" kế tiếp (Callable onCall)
 * Sử dụng Transaction server-side đảm bảo atomic và chống trùng lặp
 */
exports.allocateGuestUsername = onCall(async (request) => {
  const db = admin.firestore();
  const statsRef = db.collection("Counters").doc("AccountStats");

  const guestUsername = await db.runTransaction(async (transaction) => {
    const snap = await transaction.get(statsRef);
    let currentCount = 0;
    if (snap.exists && snap.data() && snap.data().GuestCount) {
      currentCount = snap.data().GuestCount;
    }

    const newCount = currentCount + 1;
    transaction.set(
        statsRef,
        {GuestCount: newCount},
        {merge: true},
    );

    return `Guest${newCount}`;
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
exports.updateLastLogin = onCall(async (request) => {
  const callerUid = request.auth ? request.auth.uid : null;
  const targetUid = (request.data && request.data.userId) || callerUid;

  if (!targetUid) {
    throw new HttpsError(
        "unauthenticated",
        "Yêu cầu đăng nhập hoặc cung cấp userId hợp lệ.",
    );
  }

  if (callerUid && targetUid !== callerUid) {
    throw new HttpsError(
        "permission-denied",
        "Bạn không có quyền cập nhật LastLogin cho người dùng khác.",
    );
  }

  const now = new Date().toISOString();
  const db = admin.firestore();
  await db.collection("Users").doc(targetUid).set(
      {LastLogin: now},
      {merge: true},
  );

  logger.info(`[updateLastLogin] Cập nhật LastLogin cho UID: ${targetUid}`);

  return {
    success: true,
    userId: targetUid,
    lastLogin: now,
  };
});

/**
 * 5. Lấy thông tin UserProfile (Callable onCall)
 */
exports.getUserProfile = onCall(async (request) => {
  const callerUid = request.auth ? request.auth.uid : null;
  const targetUid = (request.data && request.data.userId) || callerUid;

  if (!targetUid) {
    throw new HttpsError(
        "invalid-argument",
        "Thiếu thông tin userId.",
    );
  }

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
exports.setUserRole = onCall(async (request) => {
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

      const roleAfter = dataAfter.Role || "player";
      const roleBefore = dataBefore ? dataBefore.Role : null;

      // Chỉ cập nhật khi trường Role có sự thay đổi
      if (roleAfter !== roleBefore) {
        const userId = event.params.userId;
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

