const test = require("node:test");
const assert = require("node:assert/strict");

const equipmentConfig = require("../modules/shared/equipmentConfig");

test("equipmentConfig.rollDynamicEquipment generates valid slot, rarity and substats", () => {
  for (let rarity = 0; rarity <= 4; rarity++) {
    const slot = (rarity % 6) + 1;
    const eq = equipmentConfig.rollDynamicEquipment(
        `eq_${rarity}`,
        `tpl_${slot}`,
        slot,
        "",
        rarity,
        rarity,
    );

    assert.equal(eq.Slot, slot);
    assert.equal(eq.Rarity, rarity);
    assert.equal(eq.EnhanceLevel, 0);
    assert.equal(eq.SubStats.length, rarity + 1);
    assert.ok(eq.MainStat && eq.MainStat.StatType >= 1 && eq.MainStat.StatType <= 11);
    assert.ok(eq.MainStat.BaseValue > 0);
  }
});

test("equipmentConfig.computeEquipmentStats scales main stat with enhance level", () => {
  const eq = {
    Slot: 1,
    Rarity: 2,
    EnhanceLevel: 0,
    MainStat: {
      StatType: equipmentConfig.STAT_TYPES.ATK,
      BaseValue: 100,
    },
    SubStats: [{StatType: equipmentConfig.STAT_TYPES.HP, Value: 250}],
  };

  const baseStats = equipmentConfig.computeEquipmentStats(eq);
  assert.equal(baseStats.atk, 100);
  assert.equal(baseStats.hp, 250);

  const plus20 = equipmentConfig.computeEquipmentStats({...eq, EnhanceLevel: 20});
  assert.ok(plus20.atk > baseStats.atk);
  assert.equal(plus20.hp, 250);
  assert.ok(equipmentConfig.scoreStats(plus20) > equipmentConfig.scoreStats(baseStats));
});

test("equipmentConfig.getEnhanceCost scales gold & stones across levels", () => {
  const costLv0To1 = equipmentConfig.getEnhanceCost(0, 0, 1);
  assert.ok(costLv0To1.gold > 0 && costLv0To1.stones > 0);

  const costLv0To10 = equipmentConfig.getEnhanceCost(0, 0, 10);
  assert.ok(costLv0To10.gold > costLv0To1.gold);
  assert.ok(costLv0To10.stones > costLv0To1.stones);
});

test("equipmentConfig.getSalvageReward includes base salvage and 70% enhance refund", () => {
  const unenhanced = equipmentConfig.getSalvageReward(1, 0);
  const enhanced = equipmentConfig.getSalvageReward(1, 10);

  assert.ok(unenhanced.gold > 0);
  assert.ok(unenhanced.stones > 0);
  assert.ok(enhanced.gold > unenhanced.gold);
  assert.ok(enhanced.stones > unenhanced.stones);
});

test("equipmentConfig.sumEquippedBonus sums valid slots and ignores mismatched slots", () => {
  const hero = {
    EquippedSlots: {
      1: "eq_weapon",
      2: "eq_mismatch",
      3: "eq_missing",
    },
  };
  const equipments = {
    eq_weapon: {
      Slot: 1,
      Rarity: 0,
      EnhanceLevel: 0,
      MainStat: {StatType: equipmentConfig.STAT_TYPES.ATK, BaseValue: 80},
      SubStats: [{StatType: equipmentConfig.STAT_TYPES.CRIT_RATE, Value: 1.5}],
    },
    eq_mismatch: {
      Slot: 4, // Sai slot so với key "2"
      Rarity: 0,
      EnhanceLevel: 0,
      MainStat: {StatType: equipmentConfig.STAT_TYPES.HP, BaseValue: 500},
      SubStats: [],
    },
  };

  const total = equipmentConfig.sumEquippedBonus(hero, equipments);
  assert.equal(total.atk, 80);
  assert.equal(total.critRate, 1.5);
  assert.equal(total.hp, 0);
});
