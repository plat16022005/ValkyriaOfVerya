const {setGlobalOptions} = require("firebase-functions");
const admin = require("firebase-admin");

// Khởi tạo Firebase Admin SDK
if (!admin.apps.length) {
  admin.initializeApp();
}

// Cấu hình toàn cục cho toàn bộ Cloud Functions:
// - region: asia-southeast1 (Singapore)
// - maxInstances: 10
setGlobalOptions({
  region: "asia-southeast1",
  maxInstances: 10,
});

// ─────────────────────────────────────────────────────────────
// 1. NẠP CÁC MODULE CHỨC NĂNG (Clean Architecture)
// ─────────────────────────────────────────────────────────────
const demo = require("./modules/demo/demoController");
const gacha = require("./modules/gacha/gachaController");
const battle = require("./modules/battle/battleController");
const user = require("./modules/user/userController");
const system = require("./modules/system/systemController");

// ─────────────────────────────────────────────────────────────
// 2. XUẤT BẢN CÁC FUNCTION CHO GOOGLE CLOUD
// ─────────────────────────────────────────────────────────────

// [Hệ Thống & Kiểm Tra Kết Nối Mạng]
exports.ping = system.ping;
exports.getServerTime = system.getServerTime;

// [Demo & Kiểm thử]
exports.helloWorld = demo.helloWorld;
exports.testGameFunction = demo.testGameFunction;
exports.testCallableGameFunction = demo.testCallableGameFunction;

// [Tính năng Game: Quay tướng Gacha]
exports.rollHeroGacha = gacha.rollHeroGacha;

// [Tính năng Game: Nhận thưởng trận chiến 3x3]
exports.claimBattleReward = battle.claimBattleReward;

// [Tính năng Tài Khoản & Người Dùng: Firestore Operations]
exports.saveUserProfile = user.saveUserProfile;
exports.incrementAccountCount = user.incrementAccountCount;
exports.allocateGuestUsername = user.allocateGuestUsername;
exports.updateLastLogin = user.updateLastLogin;
exports.getUserProfile = user.getUserProfile;
exports.setUserRole = user.setUserRole;
exports.onUserRoleChanged = user.onUserRoleChanged;
