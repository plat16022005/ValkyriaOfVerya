const {setGlobalOptions} = require("firebase-functions");

// Cấu hình giới hạn số lượng container tối đa
setGlobalOptions({maxInstances: 10});

// ─────────────────────────────────────────────────────────────
// 1. NẠP CÁC MODULE CHỨC NĂNG (Clean Architecture)
// ─────────────────────────────────────────────────────────────
const demo = require("./modules/demo/demoController");
const gacha = require("./modules/gacha/gachaController");
const battle = require("./modules/battle/battleController");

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
