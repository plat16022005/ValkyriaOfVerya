const {setGlobalOptions} = require("firebase-functions");
const admin = require("firebase-admin");

// Khởi tạo Firebase Admin SDK
if (!admin.apps.length) {
  admin.initializeApp();
}

// Cấu hình giới hạn số lượng container tối đa
setGlobalOptions({maxInstances: 10});

// ─────────────────────────────────────────────────────────────
// 1. NẠP CÁC MODULE CHỨC NĂNG (Clean Architecture)
// ─────────────────────────────────────────────────────────────
const demo = require("./modules/demo/demoController");
const gacha = require("./modules/gacha/gachaController");
const battle = require("./modules/battle/battleController");
const user = require("./modules/user/userController");

// ─────────────────────────────────────────────────────────────
// 2. XUẤT BẢN CÁC FUNCTION CHO GOOGLE CLOUD
// ─────────────────────────────────────────────────────────────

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
