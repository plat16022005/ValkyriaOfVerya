const {
  ITEM_TYPE_EQUIPMENT,
  ENHANCE_STONE_ITEM_ID,
} = require("./equipmentConfig");

/**
 * Bộ mẫu ngoại hình Trang bị gọn nhẹ (2 mẫu mỗi ô = 12 mẫu) + Đá cường hóa (item_07).
 * Chỉ dùng để giữ Hình ảnh & Tên mẫu; còn Rarity, MainStat, SubStats được roll ngẫu nhiên 100% lúc rơi đồ.
 */
const VISUAL_TEMPLATES = [
  // 1: Vũ Khí
  {id: "equip_weapon_01", slot: 1, name: "Trường Kiếm Rực Lửa", desc: "Kiếm chiến rèn từ hỏa tinh thép; phẩm chất và thuộc tính sinh ngẫu nhiên."},
  {id: "equip_weapon_02", slot: 1, name: "Lưỡi Kiếm Ám Ảnh", desc: "Lưỡi kiếm mang năng lượng huyền bí; phẩm chất và thuộc tính sinh ngẫu nhiên."},
  // 2: Mũ
  {id: "equip_helmet_01", slot: 2, name: "Chiến Khôi Lửa", desc: "Mũ giáp bảo hộ tiền tuyến; phẩm chất và thuộc tính sinh ngẫu nhiên."},
  {id: "equip_helmet_02", slot: 2, name: "Mũ Trùm Bóng Đêm", desc: "Mũ trùm nhẹ tăng khả năng tập trung; phẩm chất và thuộc tính sinh ngẫu nhiên."},
  // 3: Áo Giáp
  {id: "equip_armor_01", slot: 3, name: "Chiến Giáp Hoàng Kim", desc: "Giáp nặng phòng hộ kiên cố; phẩm chất và thuộc tính sinh ngẫu nhiên."},
  {id: "equip_armor_02", slot: 3, name: "Áo Choàng Tinh Linh", desc: "Áo choàng dệt ma lực linh hoạt; phẩm chất và thuộc tính sinh ngẫu nhiên."},
  // 4: Giày
  {id: "equip_boots_01", slot: 4, name: "Chiến Hài Bạc", desc: "Ủng chiến cơ động cao; phẩm chất và thuộc tính sinh ngẫu nhiên."},
  {id: "equip_boots_02", slot: 4, name: "Ủng Bóng Tối", desc: "Ủng da nhẹ gia tăng tốc độ; phẩm chất và thuộc tính sinh ngẫu nhiên."},
  // 5: Phụ Kiện
  {id: "equip_accessory_01", slot: 5, name: "Huy Hiệu Sư Tử", desc: "Phù hiệu cổ truyền sức mạnh; phẩm chất và thuộc tính sinh ngẫu nhiên."},
  {id: "equip_accessory_02", slot: 5, name: "Dây Chuyền Tinh Tú", desc: "Mặt dây chuyền hội tụ tinh lực; phẩm chất và thuộc tính sinh ngẫu nhiên."},
  // 6: Găng Tay
  {id: "equip_gloves_01", slot: 6, name: "Thủ Giáp Thép", desc: "Găng giáp bọc thép tăng uy lực; phẩm chất và thuộc tính sinh ngẫu nhiên."},
  {id: "equip_gloves_02", slot: 6, name: "Nhẫn Ma Tinh", desc: "Vòng tay/nhẫn ma lực tinh xảo; phẩm chất và thuộc tính sinh ngẫu nhiên."},
];

/**
 * Dựng toàn bộ ItemConfigs mẫu trang bị (chỉ giữ Slot, Tên, Hình ảnh mẫu) + Đá cường hóa.
 * @return {object[]} Danh sách document ItemConfigs
 */
function buildSeedConfigs() {
  const docs = VISUAL_TEMPLATES.map((tpl) => ({
    ItemId: tpl.id,
    ItemName: tpl.name,
    Description: tpl.desc,
    Type: ITEM_TYPE_EQUIPMENT,
    Rarity: 0,
    MaxStack: 1,
    DropLocationHint: "Rớt ngẫu nhiên từ phó bản, sự kiện hoặc cửa hàng",
    ConsumableType: 0,
    EffectValue: 0,
    Slot: tpl.slot,
    SetId: "",
    TargetHeroId: "",
  }));

  docs.push({
    ItemId: ENHANCE_STONE_ITEM_ID,
    ItemName: "Đá cường hóa",
    Description: "Nguyên liệu dùng để cường hóa trang bị.",
    Type: 1,
    Rarity: 1,
    MaxStack: 9999,
    DropLocationHint: "Rớt từ phó bản, phân giải trang bị",
    ConsumableType: 0,
    EffectValue: 0,
    Slot: 0,
    SetId: "",
    TargetHeroId: "",
  });

  return docs;
}

module.exports = {buildSeedConfigs, VISUAL_TEMPLATES};
