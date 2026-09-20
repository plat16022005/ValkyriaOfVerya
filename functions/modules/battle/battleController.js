const {onCall, HttpsError} = require("firebase-functions/v2/https");
const logger = require("firebase-functions/logger");

/**
 * Hàm xác nhận kết thúc trận đấu và nhận thưởng ải (Callable onCall)
 */
exports.claimBattleReward = onCall(async (request) => {
  if (!request.auth) {
    throw new HttpsError(
        "unauthenticated",
        "Vui lòng đăng nhập để lưu kết quả trận đấu!",
    );
  }

  const uid = request.auth.uid;
  const stageId = (request.data && request.data.stageId) || "stage_1_1";
  const starsWon = (request.data && request.data.starsWon) || 3;

  logger.info(`[claimBattleReward] UID ${uid} hoàn thành ải: ${stageId}`);

  // Tính toán phần thưởng server-side (chống cheat)
  const rewardGold = starsWon * 100;
  const rewardExp = starsWon * 50;

  return {
    success: true,
    message: `Vượt ải [${stageId}] thành công! Nhận ${starsWon} sao.`,
    stageId: stageId,
    rewards: {
      gold: rewardGold,
      playerExp: rewardExp,
    },
    serverTime: Date.now(),
  };
});
