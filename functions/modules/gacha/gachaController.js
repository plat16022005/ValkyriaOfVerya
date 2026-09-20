const {onCall, HttpsError} = require("firebase-functions/v2/https");
const logger = require("firebase-functions/logger");

// Danh sách tướng mẫu theo phẩm cấp (RNG Pool)
const HERO_POOL = {
  SSR: [
    {id: "hero_hitomi_ssr", name: "Hitomi Nữ Thần Ánh Sáng", rate: 0.05},
  ],
  SR: [
    {id: "hero_ayu_sr", name: "Ayu Tinh Linh Rừng", rate: 0.25},
  ],
  R: [
    {id: "hero_novice_r", name: "Hiệp Sĩ Tập Sự", rate: 0.70},
  ],
};

/**
 * Hàm quay tướng Gacha chuẩn an toàn trên Server (Callable onCall)
 */
exports.rollHeroGacha = onCall(async (request) => {
  // 1. Kiểm tra xác thực (Bảo mật: Phải đăng nhập mới được quay)
  if (!request.auth) {
    throw new HttpsError(
        "unauthenticated",
        "Bạn cần đăng nhập tài khoản trước khi quay Gacha!",
    );
  }

  const uid = request.auth.uid;
  const bannerType = (request.data && request.data.bannerType) || "standard";

  logger.info(`[rollHeroGacha] UID ${uid} đang quay banner: ${bannerType}`);

  // 2. Thuật toán Random may mắn (RNG) thực hiện 100% trên Server Google
  const roll = Math.random(); // Giá trị từ 0.0 đến 1.0
  let pulledHero;

  if (roll < 0.05) {
    pulledHero = HERO_POOL.SSR[0];
  } else if (roll < 0.30) {
    pulledHero = HERO_POOL.SR[0];
  } else {
    pulledHero = HERO_POOL.R[0];
  }

  // 3. Trả kết quả về cho Unity
  return {
    success: true,
    message: `Chúc mừng bạn đã triệu hồi thành công [${pulledHero.name}]!`,
    hero: {
      id: pulledHero.id,
      name: pulledHero.name,
      rarity: roll < 0.05 ? "SSR" : roll < 0.30 ? "SR" : "R",
    },
    costGems: 160,
    timestamp: Date.now(),
  };
});
