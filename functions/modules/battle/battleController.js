const {onCall, HttpsError} = require("firebase-functions/v2/https");
const logger = require("firebase-functions/logger");

/**
 * Hàm xác nhận kết thúc trận đấu (Callable onCall).
 *
 * LƯU Ý BẢO MẬT: Hiện hệ thống CHƯA có battle session phía server (bắt đầu
 * trận, kiểm tra thể lực, cấu hình màn chơi, kết quả mô phỏng server-side)
 * nên hàm này KHÔNG ghi bất kỳ phần thưởng nào vào Firestore. Giá trị trả về
 * chỉ mang tính xem trước (preview) và KHÔNG được dùng để cộng tài sản.
 * Khi triển khai nhận thưởng thật, phải: đọc stage config từ Firestore, xác
 * thực battle session do server cấp, rồi mới ghi Wallet/Progress bằng Admin SDK.
 */
exports.claimBattleReward = onCall(async (request) => {
  if (!request.auth) {
    throw new HttpsError(
        "unauthenticated",
        "Vui lòng đăng nhập để lưu kết quả trận đấu!",
    );
  }

  const uid = request.auth.uid;
  const data = request.data || {};
  const stageId = String(data.stageId || "stage_1_1").trim();
  const starsWon = Number(data.starsWon === undefined ? 3 : data.starsWon);

  if (!/^[A-Za-z0-9_-]{1,64}$/.test(stageId)) {
    throw new HttpsError("invalid-argument", "stageId không hợp lệ.");
  }
  if (!Number.isInteger(starsWon) || starsWon < 1 || starsWon > 3) {
    throw new HttpsError("invalid-argument", "starsWon phải là số nguyên 1-3.");
  }

  logger.info(`[claimBattleReward] UID ${uid} báo hoàn thành ải: ${stageId}`);

  return {
    success: true,
    persisted: false,
    message: `Ghi nhận ải [${stageId}] (${starsWon} sao) - chưa cộng thưởng.`,
    stageId: stageId,
    rewards: {
      gold: starsWon * 100,
      playerExp: starsWon * 50,
    },
    serverTime: Date.now(),
  };
});
