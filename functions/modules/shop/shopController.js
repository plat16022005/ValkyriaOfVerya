const {HttpsError} = require("firebase-functions/v2/https");
const {onCallSecure} = require("../shared/secureCall");
const logger = require("firebase-functions/logger");
const {resolveShard} = require("../shared/serverGuard");
const E = require("../shared/equipmentConfig");
const {recordPlayerActivityInTx} = require("../shared/playerLogger");
const {trackGameplayEvent} = require("../analytics/analyticsTracker");

const MAX_PURCHASE_QTY_PER_CALL = 10;

/**
 * Danh mục Cửa hàng chuẩn hóa phía Server (Authoritative Shop Catalog).
 * Giá cả, giới hạn ngày và phần thưởng do Server quyết định hoàn toàn.
 */
const SHOP_CATALOG = [
  // ── 1. HÀNG NGÀY (Daily) ──────────────────────────────────────────────────
  {
    offerId: "daily_exp_chip_1",
    category: "daily",
    title: "Chip Cải Tiến Sơ Cấp",
    subtitle: "Gói ×10 Chip EXP nhỏ",
    description: "Tăng kinh nghiệm nhanh cho Valkyrie mới gia nhập.",
    rewardType: "item",
    itemId: "item_01",
    rewardQuantity: 10,
    currencyType: "gold",
    price: 5000,
    originalPrice: 5000,
    discountPercent: 0,
    dailyLimit: 5,
    rarity: 0,
    equipSlot: 0,
    minRarity: 0,
    maxRarity: 0,
  },
  {
    offerId: "daily_exp_chip_2",
    category: "daily",
    title: "Chip Cải Tiến Trung Cấp",
    subtitle: "Gói ×5 Chip EXP vừa",
    description: "Nguồn kinh nghiệm ổn định giúp Valkyrie thăng cấp.",
    rewardType: "item",
    itemId: "item_02",
    rewardQuantity: 5,
    currencyType: "gold",
    price: 12000,
    originalPrice: 12000,
    discountPercent: 0,
    dailyLimit: 3,
    rarity: 1,
    equipSlot: 0,
    minRarity: 0,
    maxRarity: 0,
  },
  {
    offerId: "daily_exp_chip_3",
    category: "daily",
    title: "Chip Cải Tiến Cao Cấp",
    subtitle: "Gói ×3 Chip EXP lớn",
    description: "Cung cấp lượng lớn EXP cho các Valkyrie chủ lực.",
    rewardType: "item",
    itemId: "item_03",
    rewardQuantity: 3,
    currencyType: "gold",
    price: 30000,
    originalPrice: 30000,
    discountPercent: 0,
    dailyLimit: 2,
    rarity: 2,
    equipSlot: 0,
    minRarity: 0,
    maxRarity: 0,
  },
  {
    offerId: "daily_enhance_stone",
    category: "daily",
    title: "Đá Cường Hóa",
    subtitle: "Gói ×10 Đá cường hóa",
    description: "Nguyên liệu thiết yếu để cường hóa trang bị Valkyrie.",
    rewardType: "item",
    itemId: "item_07",
    rewardQuantity: 10,
    currencyType: "gold",
    price: 15000,
    originalPrice: 15000,
    discountPercent: 0,
    dailyLimit: 5,
    rarity: 1,
    equipSlot: 0,
    minRarity: 0,
    maxRarity: 0,
  },
  {
    offerId: "daily_ascension_core",
    category: "daily",
    title: "Lõi Thăng Hoa",
    subtitle: "Gói ×2 Lõi đột phá",
    description: "Dùng để đột phá phẩm chất và mở giới hạn cấp độ Tướng.",
    rewardType: "item",
    itemId: "item_06",
    rewardQuantity: 2,
    currencyType: "gold",
    price: 25000,
    originalPrice: 25000,
    discountPercent: 0,
    dailyLimit: 2,
    rarity: 2,
    equipSlot: 0,
    minRarity: 0,
    maxRarity: 0,
  },
  {
    offerId: "daily_ticket_std",
    category: "daily",
    title: "Lõi Cộng Hưởng Sơ Cấp",
    subtitle: "×1 Vé Chiêu Mộ Thường",
    description: "Dùng để triệu hồi Valkyrie tại Banner Thường.",
    rewardType: "item",
    itemId: "item_04",
    rewardQuantity: 1,
    currencyType: "gems",
    price: 120,
    originalPrice: 120,
    discountPercent: 0,
    dailyLimit: 5,
    rarity: 2,
    equipSlot: 0,
    minRarity: 0,
    maxRarity: 0,
  },
  {
    offerId: "daily_ticket_prem",
    category: "daily",
    title: "Lõi Cộng Hưởng Cao Cấp",
    subtitle: "×1 Vé Chiêu Mộ Giới Hạn",
    description: "Dùng để triệu hồi Valkyrie SSR/UR tại Banner Đặc Biệt.",
    rewardType: "item",
    itemId: "item_05",
    rewardQuantity: 1,
    currencyType: "gems",
    price: 240,
    originalPrice: 240,
    discountPercent: 0,
    dailyLimit: 3,
    rarity: 3,
    equipSlot: 0,
    minRarity: 0,
    maxRarity: 0,
  },
  {
    offerId: "daily_energy_pack",
    category: "daily",
    title: "Tiếp Tế Thể Lực",
    subtitle: "+60 Thể lực chiến dịch",
    description: "Bổ sung ngay 60 Thể lực để tiếp tục chinh phục ải PVE.",
    rewardType: "energy",
    itemId: "currency_energy",
    rewardQuantity: 60,
    currencyType: "gems",
    price: 50,
    originalPrice: 50,
    discountPercent: 0,
    dailyLimit: 5,
    rarity: 1,
    equipSlot: 0,
    minRarity: 0,
    maxRarity: 0,
  },
  {
    offerId: "daily_gold_pouch",
    category: "daily",
    title: "Rương Vàng Tiếp Tế",
    subtitle: "+50,000 Vàng",
    description: "Nhận ngay 50,000 Vàng phục vụ nâng cấp & cường hóa.",
    rewardType: "gold",
    itemId: "currency_gold",
    rewardQuantity: 50000,
    currencyType: "gems",
    price: 80,
    originalPrice: 80,
    discountPercent: 0,
    dailyLimit: 5,
    rarity: 2,
    equipSlot: 0,
    minRarity: 0,
    maxRarity: 0,
  },

  // ── 2. TRANG BỊ (Equipment) ───────────────────────────────────────────────
  {
    offerId: "equip_weapon_01",
    category: "equipment",
    title: "Trường Kiếm Rực Lửa",
    subtitle: "Vũ Khí (Hiếm ~ Huyền Thoại)",
    description: "Rèn ngẫu nhiên chỉ số khi mua. Tối ưu cho Tướng tấn công.",
    rewardType: "equipment",
    itemId: "equip_weapon_01",
    rewardQuantity: 1,
    currencyType: "gold",
    price: 35000,
    originalPrice: 35000,
    discountPercent: 0,
    dailyLimit: 2,
    rarity: 2,
    equipSlot: 1,
    minRarity: 1,
    maxRarity: 3,
  },
  {
    offerId: "equip_helmet_01",
    category: "equipment",
    title: "Chiến Khôi Lửa",
    subtitle: "Mũ (Hiếm ~ Huyền Thoại)",
    description: "Rèn ngẫu nhiên chỉ số HP/DEF giúp tăng sức chống chịu.",
    rewardType: "equipment",
    itemId: "equip_helmet_01",
    rewardQuantity: 1,
    currencyType: "gold",
    price: 30000,
    originalPrice: 30000,
    discountPercent: 0,
    dailyLimit: 2,
    rarity: 2,
    equipSlot: 2,
    minRarity: 1,
    maxRarity: 3,
  },
  {
    offerId: "equip_armor_01",
    category: "equipment",
    title: "Chiến Giáp Hoàng Kim",
    subtitle: "Áo Giáp (Hiếm ~ Huyền Thoại)",
    description: "Rèn ngẫu nhiên chỉ số giáp và sinh lực cho tiền tuyến.",
    rewardType: "equipment",
    itemId: "equip_armor_01",
    rewardQuantity: 1,
    currencyType: "gold",
    price: 30000,
    originalPrice: 30000,
    discountPercent: 0,
    dailyLimit: 2,
    rarity: 2,
    equipSlot: 3,
    minRarity: 1,
    maxRarity: 3,
  },
  {
    offerId: "equip_boots_01",
    category: "equipment",
    title: "Chiến Hài Bạc",
    subtitle: "Giày (Hiếm ~ Huyền Thoại)",
    description: "Rèn ngẫu nhiên tốc độ và né tránh để giành lượt đi trước.",
    rewardType: "equipment",
    itemId: "equip_boots_01",
    rewardQuantity: 1,
    currencyType: "gold",
    price: 30000,
    originalPrice: 30000,
    discountPercent: 0,
    dailyLimit: 2,
    rarity: 2,
    equipSlot: 4,
    minRarity: 1,
    maxRarity: 3,
  },
  {
    offerId: "equip_accessory_02",
    category: "equipment",
    title: "Dây Chuyền Tinh Tú",
    subtitle: "Phụ Kiện (Sử Thi ~ Thần Thoại)",
    description: "Cơ hội ra phẩm Thần Thoại! Tăng mạnh Bạo kích & ST Bạo.",
    rewardType: "equipment",
    itemId: "equip_accessory_02",
    rewardQuantity: 1,
    currencyType: "gems",
    price: 180,
    originalPrice: 180,
    discountPercent: 0,
    dailyLimit: 2,
    rarity: 3,
    equipSlot: 5,
    minRarity: 2,
    maxRarity: 4,
  },
  {
    offerId: "equip_gloves_02",
    category: "equipment",
    title: "Nhẫn Ma Tinh",
    subtitle: "Găng Tay (Sử Thi ~ Thần Thoại)",
    description: "Cơ hội ra phẩm Thần Thoại! Gia tăng Công, ST Bạo và Đỡ đòn.",
    rewardType: "equipment",
    itemId: "equip_gloves_02",
    rewardQuantity: 1,
    currencyType: "gems",
    price: 180,
    originalPrice: 180,
    discountPercent: 0,
    dailyLimit: 2,
    rarity: 3,
    equipSlot: 6,
    minRarity: 2,
    maxRarity: 4,
  },
  {
    offerId: "equip_weapon_02",
    category: "equipment",
    title: "Lưỡi Kiếm Ám Ảnh",
    subtitle: "Vũ Khí (Sử Thi ~ Thần Thoại)",
    description: "Vũ khí cao cấp với tỉ lệ roll dòng phụ ATK% và Bạo kích cao.",
    rewardType: "equipment",
    itemId: "equip_weapon_02",
    rewardQuantity: 1,
    currencyType: "gems",
    price: 220,
    originalPrice: 220,
    discountPercent: 0,
    dailyLimit: 1,
    rarity: 4,
    equipSlot: 1,
    minRarity: 2,
    maxRarity: 4,
  },
  {
    offerId: "equip_armor_02",
    category: "equipment",
    title: "Áo Choàng Tinh Linh",
    subtitle: "Áo Giáp (Sử Thi ~ Thần Thoại)",
    description: "Giáp tinh linh cao cấp giúp gia tăng vượt bậc DEF% & HP%.",
    rewardType: "equipment",
    itemId: "equip_armor_02",
    rewardQuantity: 1,
    currencyType: "gems",
    price: 200,
    originalPrice: 200,
    discountPercent: 0,
    dailyLimit: 1,
    rarity: 3,
    equipSlot: 3,
    minRarity: 2,
    maxRarity: 4,
  },

  // ── 3. MẢNH TƯỚNG (Shards) ────────────────────────────────────────────────
  {
    offerId: "shard_hitomi",
    category: "shards",
    title: "Mảnh Hitomi",
    subtitle: "×5 Mảnh Tướng (Pháp Sư)",
    description: "Dùng để đột phá sao cho Valkyrie Hitomi.",
    rewardType: "item",
    itemId: "shard_hero_hitomi",
    rewardQuantity: 5,
    currencyType: "gold",
    price: 25000,
    originalPrice: 25000,
    discountPercent: 0,
    dailyLimit: 2,
    rarity: 2,
    equipSlot: 0,
    minRarity: 0,
    maxRarity: 0,
  },
  {
    offerId: "shard_ayu",
    category: "shards",
    title: "Mảnh Ayu",
    subtitle: "×5 Mảnh Tướng (Xạ Thủ)",
    description: "Dùng để đột phá sao cho Valkyrie Ayu.",
    rewardType: "item",
    itemId: "shard_hero_ayu",
    rewardQuantity: 5,
    currencyType: "gold",
    price: 25000,
    originalPrice: 25000,
    discountPercent: 0,
    dailyLimit: 2,
    rarity: 2,
    equipSlot: 0,
    minRarity: 0,
    maxRarity: 0,
  },
  {
    offerId: "shard_mika",
    category: "shards",
    title: "Mảnh Mika",
    subtitle: "×5 Mảnh Tướng (Đỡ Đòn)",
    description: "Dùng để đột phá sao cho Valkyrie Mika.",
    rewardType: "item",
    itemId: "shard_hero_mika",
    rewardQuantity: 5,
    currencyType: "gold",
    price: 25000,
    originalPrice: 25000,
    discountPercent: 0,
    dailyLimit: 2,
    rarity: 2,
    equipSlot: 0,
    minRarity: 0,
    maxRarity: 0,
  },
  {
    offerId: "shard_neve",
    category: "shards",
    title: "Mảnh Neve",
    subtitle: "×5 Mảnh Tướng (Đấu Sĩ)",
    description: "Dùng để đột phá sao cho Valkyrie Neve.",
    rewardType: "item",
    itemId: "shard_hero_neve",
    rewardQuantity: 5,
    currencyType: "gold",
    price: 25000,
    originalPrice: 25000,
    discountPercent: 0,
    dailyLimit: 2,
    rarity: 2,
    equipSlot: 0,
    minRarity: 0,
    maxRarity: 0,
  },
  {
    offerId: "shard_irina",
    category: "shards",
    title: "Mảnh Irina",
    subtitle: "×5 Mảnh Tướng (Sát Thủ)",
    description: "Dùng để đột phá sao cho Valkyrie Irina.",
    rewardType: "item",
    itemId: "shard_hero_irina",
    rewardQuantity: 5,
    currencyType: "gems",
    price: 120,
    originalPrice: 120,
    discountPercent: 0,
    dailyLimit: 2,
    rarity: 3,
    equipSlot: 0,
    minRarity: 0,
    maxRarity: 0,
  },
  {
    offerId: "shard_yuuha",
    category: "shards",
    title: "Mảnh Yuuha",
    subtitle: "×5 Mảnh Tướng (Hỗ Trợ)",
    description: "Dùng để đột phá sao cho Valkyrie Yuuha.",
    rewardType: "item",
    itemId: "shard_hero_yuuha",
    rewardQuantity: 5,
    currencyType: "gems",
    price: 120,
    originalPrice: 120,
    discountPercent: 0,
    dailyLimit: 2,
    rarity: 3,
    equipSlot: 0,
    minRarity: 0,
    maxRarity: 0,
  },
  {
    offerId: "shard_yuki",
    category: "shards",
    title: "Mảnh Yuki",
    subtitle: "×5 Mảnh Tướng (Pháp Sư)",
    description: "Dùng để đột phá sao cho Valkyrie Yuki.",
    rewardType: "item",
    itemId: "shard_hero_yuki",
    rewardQuantity: 5,
    currencyType: "gems",
    price: 160,
    originalPrice: 160,
    discountPercent: 0,
    dailyLimit: 2,
    rarity: 3,
    equipSlot: 0,
    minRarity: 0,
    maxRarity: 0,
  },
  {
    offerId: "shard_setsuna",
    category: "shards",
    title: "Mảnh Setsuna",
    subtitle: "×5 Mảnh Tướng (Đấu Sĩ UR)",
    description: "Mảnh đột phá hiếm cho Valkyrie Setsuna.",
    rewardType: "item",
    itemId: "shard_hero_setsuna",
    rewardQuantity: 5,
    currencyType: "gems",
    price: 250,
    originalPrice: 250,
    discountPercent: 0,
    dailyLimit: 1,
    rarity: 4,
    equipSlot: 0,
    minRarity: 0,
    maxRarity: 0,
  },

  // ── 4. GÓI ƯU ĐÃI (Special) ───────────────────────────────────────────────
  {
    offerId: "special_std_ticket_x5",
    category: "special",
    title: "Bộ 5 Lõi Cộng Hưởng",
    subtitle: "×5 Vé Chiêu Mộ Thường",
    description: "Tiết kiệm 13% so với mua lẻ hàng ngày.",
    rewardType: "item",
    itemId: "item_04",
    rewardQuantity: 5,
    currencyType: "gems",
    price: 520,
    originalPrice: 600,
    discountPercent: 13,
    dailyLimit: 2,
    rarity: 2,
    equipSlot: 0,
    minRarity: 0,
    maxRarity: 0,
  },
  {
    offerId: "special_prem_ticket_x5",
    category: "special",
    title: "Bộ 5 Lõi Cao Cấp",
    subtitle: "×5 Vé Chiêu Mộ Giới Hạn",
    description: "Ưu đãi đặc biệt dành cho nhà thám hiểm.",
    rewardType: "item",
    itemId: "item_05",
    rewardQuantity: 5,
    currencyType: "gems",
    price: 1050,
    originalPrice: 1200,
    discountPercent: 12,
    dailyLimit: 1,
    rarity: 4,
    equipSlot: 0,
    minRarity: 0,
    maxRarity: 0,
  },
  {
    offerId: "special_ascension_x5",
    category: "special",
    title: "Túi Lõi Thăng Hoa",
    subtitle: "×5 Lõi Đột Phá Tướng",
    description: "Đủ nguyên liệu nâng phẩm chất cho đội hình chính.",
    rewardType: "item",
    itemId: "item_06",
    rewardQuantity: 5,
    currencyType: "gems",
    price: 180,
    originalPrice: 200,
    discountPercent: 10,
    dailyLimit: 2,
    rarity: 3,
    equipSlot: 0,
    minRarity: 0,
    maxRarity: 0,
  },
  {
    offerId: "special_stone_x30",
    category: "special",
    title: "Kho Đá Cường Hóa",
    subtitle: "×30 Đá cường hóa",
    description: "Cường hóa trang bị lên các mốc +10/+20 dễ dàng.",
    rewardType: "item",
    itemId: "item_07",
    rewardQuantity: 30,
    currencyType: "gems",
    price: 100,
    originalPrice: 120,
    discountPercent: 15,
    dailyLimit: 3,
    rarity: 2,
    equipSlot: 0,
    minRarity: 0,
    maxRarity: 0,
  },
  {
    offerId: "special_chip3_x10",
    category: "special",
    title: "Hộp Chip EXP Cao Cấp",
    subtitle: "×10 Chip cải tiến cao cấp",
    description: "Đẩy nhanh cấp độ đội hình chủ lực.",
    rewardType: "item",
    itemId: "item_03",
    rewardQuantity: 10,
    currencyType: "gems",
    price: 120,
    originalPrice: 135,
    discountPercent: 10,
    dailyLimit: 3,
    rarity: 2,
    equipSlot: 0,
    minRarity: 0,
    maxRarity: 0,
  },
  {
    offerId: "special_gold_chest",
    category: "special",
    title: "Kho Báu Vàng Lớn",
    subtitle: "+200,000 Vàng",
    description: "Gói vàng ưu đãi giúp thoải mái nâng cấp trang bị & tướng.",
    rewardType: "gold",
    itemId: "currency_gold",
    rewardQuantity: 200000,
    currencyType: "gems",
    price: 280,
    originalPrice: 320,
    discountPercent: 12,
    dailyLimit: 2,
    rarity: 3,
    equipSlot: 0,
    minRarity: 0,
    maxRarity: 0,
  },
];

const OFFER_MAP = new Map();
for (let i = 0; i < SHOP_CATALOG.length; i++) {
  OFFER_MAP.set(SHOP_CATALOG[i].offerId, SHOP_CATALOG[i]);
}

/**
 * Bắt buộc người gọi phải đăng nhập Firebase Auth.
 * @param {object} request Yêu cầu Callable
 * @param {string} label Tên hành động
 * @return {string} UID người chơi
 */
function requireUid(request, label) {
  if (!request.auth || !request.auth.uid) {
    throw new HttpsError(
        "unauthenticated",
        `Yêu cầu đăng nhập trước khi ${label}.`,
    );
  }
  return request.auth.uid;
}

/**
 * Ngày UTC hiện tại (YYYY-MM-DD) để reset lượt mua hàng ngày.
 * @return {string} Chuỗi ngày UTC
 */
function getTodayUtcKey() {
  return new Date().toISOString().slice(0, 10);
}

/**
 * Trích xuất số lượng đã mua trong ngày từ UserData/ShopState.
 * @param {object} shopState Dữ liệu ShopState
 * @param {string} todayKey Ngày UTC hiện tại
 * @return {object} Map offerId -> count
 */
function resolveDailyPurchasedMap(shopState, todayKey) {
  if (!shopState || shopState.DateKey !== todayKey) {
    return {};
  }
  const raw = shopState.PurchasedCounts;
  if (!raw || typeof raw !== "object") return {};
  return {...raw};
}

/**
 * 1. Lấy danh sách mặt hàng Cửa hàng kèm số lượt đã mua trong ngày.
 */
exports.getShopCatalog = onCallSecure("getShopCatalog", async (request) => {
  const callerUid = requireUid(request, "tải Cửa hàng");
  const data = request.data || {};
  const {serverId, shardDb} = await resolveShard(data.serverId);
  const todayKey = getTodayUtcKey();

  const shopStateRef = shardDb
      .collection("Users")
      .doc(callerUid)
      .collection("UserData")
      .doc("ShopState");

  try {
    const snap = await shopStateRef.get();
    const stateData = snap.exists ? snap.data() : null;
    const purchasedMap = resolveDailyPurchasedMap(stateData, todayKey);

    const items = SHOP_CATALOG.map((offer) => {
      const bought = Math.max(0, Math.trunc(Number(purchasedMap[offer.offerId]) || 0));
      const remaining = Math.max(0, offer.dailyLimit - bought);
      return {
        ...offer,
        purchasedToday: bought,
        remainingStock: remaining,
      };
    });

    logger.info(
        `[getShopCatalog] UID: ${callerUid} (${serverId}) items=${items.length}`,
    );

    return {
      success: true,
      resetDateUtc: todayKey,
      items,
    };
  } catch (error) {
    logger.error(`[getShopCatalog] Lỗi: ${error.message}`);
    if (error instanceof HttpsError) throw error;
    throw new HttpsError("internal", error.message || "Lỗi tải Cửa hàng.");
  }
});

/**
 * 2. Mua vật phẩm / trang bị / gói tài nguyên trong Cửa hàng (Transaction nguyên tử).
 */
exports.purchaseShopItem = onCallSecure("purchaseShopItem", async (request) => {
  const callerUid = requireUid(request, "mua vật phẩm Cửa hàng");
  const data = request.data || {};
  const offerId = String(data.offerId || "").trim();
  const offer = OFFER_MAP.get(offerId);

  if (!offer) {
    throw new HttpsError("not-found", "Mặt hàng không tồn tại trong Cửa hàng.");
  }

  let quantity = Math.trunc(Number(data.quantity) || 1);
  if (quantity < 1 || quantity > MAX_PURCHASE_QTY_PER_CALL) {
    throw new HttpsError(
        "invalid-argument",
        `Số lượng mua mỗi lần phải từ 1 đến ${MAX_PURCHASE_QTY_PER_CALL}.`,
    );
  }
  if (offer.rewardType === "equipment") {
    quantity = 1;
  }

  const {serverId, shardDb} = await resolveShard(data.serverId);
  const userDataCol = shardDb
      .collection("Users")
      .doc(callerUid)
      .collection("UserData");
  const walletRef = userDataCol.doc("Wallet");
  const shopStateRef = userDataCol.doc("ShopState");
  const invRef = userDataCol.doc("Inventory");
  const equipRef = userDataCol.doc("Equipments");

  const todayKey = getTodayUtcKey();
  const nowIso = new Date().toISOString();

  try {
    const txResult = await shardDb.runTransaction(async (tx) => {
      const reads = [tx.get(walletRef), tx.get(shopStateRef)];
      if (offer.rewardType === "item") {
        reads.push(tx.get(invRef));
      } else if (offer.rewardType === "equipment") {
        reads.push(tx.get(equipRef));
      }

      const snaps = await Promise.all(reads);
      const walletSnap = snaps[0];
      const shopStateSnap = snaps[1];
      const extraSnap = snaps.length > 2 ? snaps[2] : null;

      const walletData = (walletSnap.exists && walletSnap.data()) || {
        Gold: 0,
        Gems: 0,
        Energy: 120,
        MaxEnergy: 120,
        LastEnergyRecover: 0,
      };
      const shopStateData = shopStateSnap.exists ? shopStateSnap.data() : null;
      const purchasedMap = resolveDailyPurchasedMap(shopStateData, todayKey);

      const alreadyBought = Math.max(
          0,
          Math.trunc(Number(purchasedMap[offer.offerId]) || 0),
      );
      if (alreadyBought + quantity > offer.dailyLimit) {
        throw new HttpsError(
            "failed-precondition",
            "Mặt hàng này đã hết lượt mua trong ngày.",
        );
      }

      const totalCost = offer.price * quantity;
      const currentGold = Math.max(0, Math.trunc(Number(walletData.Gold) || 0));
      const currentGems = Math.max(0, Math.trunc(Number(walletData.Gems) || 0));
      const currentEnergy = Math.max(0, Math.trunc(Number(walletData.Energy) || 0));

      const updatedWallet = {...walletData};
      if (offer.currencyType === "gold") {
        if (currentGold < totalCost) {
          throw new HttpsError(
              "failed-precondition",
              "Bạn không đủ Vàng để mua vật phẩm này.",
          );
        }
        updatedWallet.Gold = currentGold - totalCost;
      } else {
        if (currentGems < totalCost) {
          throw new HttpsError(
              "failed-precondition",
              "Bạn không đủ Kim Cương để mua vật phẩm này.",
          );
        }
        updatedWallet.Gems = currentGems - totalCost;
      }

      const inventoryDelta = {};
      const grantedEquipments = [];
      const totalRewardQty = offer.rewardQuantity * quantity;

      if (offer.rewardType === "gold") {
        const baseGold = Math.max(0, Math.trunc(Number(updatedWallet.Gold) || 0));
        updatedWallet.Gold = baseGold + totalRewardQty;
      } else if (offer.rewardType === "energy") {
        updatedWallet.Energy = currentEnergy + totalRewardQty;
      } else if (offer.rewardType === "item") {
        const invData = (extraSnap && extraSnap.exists && extraSnap.data()) || {};
        const prevQty = Math.max(0, Math.trunc(Number(invData[offer.itemId]) || 0));
        const newQty = prevQty + totalRewardQty;
        tx.set(invRef, {[offer.itemId]: newQty}, {merge: true});
        inventoryDelta[offer.itemId] = newQty;
      } else if (offer.rewardType === "equipment") {
        const eqData = (extraSnap && extraSnap.exists && extraSnap.data()) || {};
        const currentCount = Object.keys(eqData).length;
        if (currentCount + quantity > E.MAX_EQUIPMENTS) {
          throw new HttpsError(
              "failed-precondition",
              `Kho trang bị đã đầy (${E.MAX_EQUIPMENTS}/${E.MAX_EQUIPMENTS}). Hãy phân giải bớt trước khi mua.`,
          );
        }

        const newEqPatch = {};
        for (let i = 0; i < quantity; i++) {
          const equipUid = E.newEquipUid();
          const rolled = E.rollDynamicEquipment(
              equipUid,
              offer.itemId,
              offer.equipSlot,
              "",
              offer.minRarity,
              offer.maxRarity,
          );
          newEqPatch[equipUid] = rolled;
          grantedEquipments.push(rolled);
        }
        tx.set(equipRef, newEqPatch, {merge: true});
      }

      const newBoughtCount = alreadyBought + quantity;
      purchasedMap[offer.offerId] = newBoughtCount;

      tx.set(walletRef, updatedWallet, {merge: true});
      tx.set(shopStateRef, {
        DateKey: todayKey,
        PurchasedCounts: purchasedMap,
        UpdatedAt: nowIso,
      });

      const costUnit = offer.currencyType === "gold" ? "Vàng" : "Kim Cương";
      recordPlayerActivityInTx(tx, shardDb, callerUid, {
        serverId,
        category: "SHOP",
        action: "SHOP_PURCHASE",
        summary:
          `Mua ${offer.title} x${quantity} ` +
          `(-${totalCost} ${costUnit})`,
        metadata: {
          offerId: offer.offerId,
          quantity,
          totalCost,
          currencyType: offer.currencyType,
          rewardType: offer.rewardType,
          totalRewardQty,
        },
      });

      return {
        offerId: offer.offerId,
        quantity,
        purchasedToday: newBoughtCount,
        remainingStock: Math.max(0, offer.dailyLimit - newBoughtCount),
        wallet: updatedWallet,
        inventoryDelta,
        grantedEquipments,
      };
    });

    await trackGameplayEvent({
      uid: callerUid,
      serverId,
      category: "SHOP",
      action: "SHOP_PURCHASE",
      metadata: {
        offerId: offer.offerId,
        quantity: txResult.quantity,
        currencyType: offer.currencyType,
        totalCost: Number(offer.price || 0) * Number(txResult.quantity || 1),
      },
    });

    logger.info(
        `[purchaseShopItem] ${callerUid} (${serverId}) ` +
        `bought ${offer.offerId} x${txResult.quantity}`,
    );

    return {
      success: true,
      message: `Mua thành công ${offer.title} (×${offer.rewardQuantity * txResult.quantity})!`,
      ...txResult,
    };
  } catch (error) {
    logger.error(`[purchaseShopItem] Lỗi: ${error.message}`);
    if (error instanceof HttpsError) throw error;
    throw new HttpsError("internal", error.message || "Lỗi giao dịch Cửa hàng.");
  }
});

exports._test = {
  getTodayUtcKey,
  resolveDailyPurchasedMap,
};
