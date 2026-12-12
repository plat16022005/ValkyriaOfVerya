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
const demo = process.env.FUNCTIONS_EMULATOR === "true" ?
  require("./modules/demo/demoController") :
  null;
const gacha = require("./modules/gacha/gachaController");
const battle = require("./modules/battle/battleController");
const user = require("./modules/user/userController");
const system = require("./modules/system/systemController");
const loginGuard = require("./modules/auth/loginGuardController");
const server = require("./modules/server/serverController");
const item = require("./modules/item/itemController");
const hero = require("./modules/hero/heroController");
const equipment = require("./modules/equipment/equipmentController");
const mail = require("./modules/mail/mailController");
const giftcode = require("./modules/giftcode/giftcodeController");
const activityLog = require("./modules/log/logController");
const arena = require("./modules/arena/arenaController");
const shop = require("./modules/shop/shopController");
const leaderboard = require("./modules/leaderboard/leaderboardController");
const tutorial = require("./modules/tutorial/tutorialController");
const analytics = require("./modules/analytics/analyticsController");

// ─────────────────────────────────────────────────────────────
// 2. XUẤT BẢN CÁC FUNCTION CHO GOOGLE CLOUD
// ─────────────────────────────────────────────────────────────

// [Hệ Thống & Kiểm Tra Kết Nối Mạng]
exports.ping = system.ping;
exports.getServerTime = system.getServerTime;

// [Demo & Kiểm thử] CHỈ xuất bản khi chạy Emulator để không lộ endpoint công khai trên production
if (demo) {
  exports.helloWorld = demo.helloWorld;
  exports.testGameFunction = demo.testGameFunction;
  exports.testCallableGameFunction = demo.testCallableGameFunction;
}

// [Bảo mật đăng nhập: chống dò mật khẩu / spam tạo tài khoản / dọn dữ liệu rate limit]
exports.checkLoginAllowed = loginGuard.checkLoginAllowed;
exports.reportLoginFailure = loginGuard.reportLoginFailure;
exports.reportLoginSuccess = loginGuard.reportLoginSuccess;
exports.cleanupSecurityData = loginGuard.cleanupSecurityData;

// [Tính năng Game: Quay tướng Gacha]
exports.rollHeroGacha = gacha.rollHeroGacha;
exports.getGachaHistory = gacha.getGachaHistory;
exports.getGachaState = gacha.getGachaState;

// [Tính năng Game: Chiến dịch PVE & Nhận thưởng trận chiến 3x3]
exports.startCampaignStage = battle.startCampaignStage;
exports.claimBattleReward = battle.claimBattleReward;
exports.claimCampaignChest = battle.claimCampaignChest;

// [Tính năng Tài Khoản & Người Dùng: Firestore Operations]
exports.saveUserProfile = user.saveUserProfile;
exports.incrementAccountCount = user.incrementAccountCount;
exports.allocateGuestUsername = user.allocateGuestUsername;
exports.updateLastLogin = user.updateLastLogin;
exports.getUserProfile = user.getUserProfile;
exports.setUserRole = user.setUserRole;
exports.onUserRoleChanged = user.onUserRoleChanged;
exports.getInitialUserData = user.getInitialUserData;
exports.saveUserFormation = user.saveUserFormation;
exports.getPlayerFullProfile = user.getPlayerFullProfile;
exports.setPlayerInGameName = user.setPlayerInGameName;

// [Quản Lý Máy Chủ Gameplay (Multi-Database Shards) & Security Rules]
exports.createNewServer = server.createNewServer;
exports.applyRulesToServer = server.applyRulesToServer;

// [Tính năng Vật Phẩm & Trang Bị: Item & Inventory Operations]
exports.useItem = item.useItem;
exports.useHeroExpBatch = item.useHeroExpBatch;
exports.equipHeroItem = item.equipHeroItem;
exports.unequipHeroItem = item.unequipHeroItem;
exports.addInventoryItems = item.addInventoryItems;

// [Hệ thống Trang Bị (thực thể riêng, 6 ô, cường hóa, phân giải)]
exports.equipHeroEquipment = equipment.equipHeroEquipment;
exports.unequipHeroEquipment = equipment.unequipHeroEquipment;
exports.unequipAllHeroEquipments = equipment.unequipAllHeroEquipments;
exports.autoEquipBestHero = equipment.autoEquipBestHero;
exports.enhanceEquipment = equipment.enhanceEquipment;
exports.toggleEquipmentLock = equipment.toggleEquipmentLock;
exports.salvageEquipments = equipment.salvageEquipments;
exports.grantEquipments = equipment.grantEquipments;
exports.seedEquipmentConfigs = equipment.seedEquipmentConfigs;

// [Tính năng Nâng Cấp & Phẩm Chất Tướng: Hero Progression]
exports.promoteHeroQuality = hero.promoteHeroQuality;
exports.promoteHeroStar = hero.promoteHeroStar;
exports.summonHeroFromShard = hero.summonHeroFromShard;

// [Tính năng Hòm Thư Hệ Thống & Nhận Quà Đền Bù: Hybrid Mailbox]
exports.getPlayerMailbox = mail.getPlayerMailbox;
exports.markMailRead = mail.markMailRead;
exports.claimMailReward = mail.claimMailReward;
exports.claimAllMailRewards = mail.claimAllMailRewards;

// [Tính năng Nhập Mã Quà Tặng: Giftcode Redemption]
exports.redeemGiftcode = giftcode.redeemGiftcode;

// [Tính năng Nhật Ký Hoạt Động Người Chơi: Player Activity Logs cho Manager]
exports.getPlayerActivityLogs = activityLog.getPlayerActivityLogs;

// [Tính năng Đấu Trường (Arena PvP): BXH, Đội Hình Đấu Trường, Khiêu Chiến & Hoán Đổi Hạng]
exports.enterArenaAndGetRankings = arena.enterArenaAndGetRankings;
exports.saveArenaFormation = arena.saveArenaFormation;
exports.startArenaChallenge = arena.startArenaChallenge;
exports.completeArenaChallenge = arena.completeArenaChallenge;
exports.getArenaPlayerProfile = arena.getArenaPlayerProfile;

// [Tính năng Cửa Hàng (Shop): Danh mục mặt hàng & Giao dịch nguyên tử]
exports.getShopCatalog = shop.getShopCatalog;
exports.purchaseShopItem = shop.purchaseShopItem;

// [Tính năng Bảng Xếp Hạng (Leaderboard): Cấp, Lực Chiến, Cốt Truyện, Đấu Trường, Valkyria]
exports.getLeaderboard = leaderboard.getLeaderboard;
exports.rebuildLeaderboardSummary = leaderboard.rebuildLeaderboardSummary;

// [Tính năng Hướng Dẫn Tân Thủ (Tutorial & Hội Thoại)]
exports.completeTutorial = tutorial.completeTutorial;
exports.claimTutorialHeroReward = tutorial.claimTutorialHeroReward;
exports.claimTutorialItemReward = tutorial.claimTutorialItemReward;

// [Tính năng Thống Kê & Báo Cáo Game / Người Dùng cho Web Admin]
exports.rebuildGameAnalytics = analytics.rebuildGameAnalytics;
exports.scheduledAnalyticsRollup = analytics.scheduledAnalyticsRollup;
exports.getAnalyticsDashboard = analytics.getAnalyticsDashboard;
exports.getUserAnalyticsDetail = analytics.getUserAnalyticsDetail;
exports.recordPlaytimeHeartbeat = analytics.recordPlaytimeHeartbeat;


