const test = require("node:test");
const assert = require("node:assert/strict");

const {
  clampQuality,
  getMaxLevelForQuality,
  getCoreCostForNextQuality,
  getQualityStatMultiplier,
} = require("../modules/shared/heroQuality");
const {
  clampStar,
  getStarTier,
  getStarGrowthMultiplier,
} = require("../modules/shared/heroStar");
const {
  computeHeroCombatPower,
} = require("../modules/shared/combatPower");
const {
  hashKey,
  consumeMemory,
  buildRateLimitError,
  RULES,
} = require("../modules/shared/rateLimiter");
const {
  assertSafePayload,
} = require("../modules/shared/secureCall");
const {
  normalizePlatformKey,
  getVietnamDateKey,
} = require("../modules/analytics/analyticsTracker");

test("heroQuality clamps tiers and computes level cap / multiplier", () => {
  assert.equal(clampQuality(-3), 0);
  assert.equal(clampQuality(99), 5);
  assert.equal(clampQuality("2"), 2);
  assert.equal(getMaxLevelForQuality(0), 20);
  assert.equal(getMaxLevelForQuality(5), 100);
  assert.equal(getCoreCostForNextQuality(0), 1);
  assert.equal(getCoreCostForNextQuality(5), 0);
  assert.equal(getQualityStatMultiplier(2), 1.25);
});

test("heroStar clamps 1..5 and returns growth multipliers", () => {
  assert.equal(clampStar(0), 1);
  assert.equal(clampStar(10), 5);
  assert.equal(getStarTier(3).bonusSpeed, 7);
  assert.equal(getStarGrowthMultiplier(1), 1);
  assert.equal(getStarGrowthMultiplier(5), 2);
});

test("computeHeroCombatPower matches base formula and fallback", () => {
  assert.equal(computeHeroCombatPower({}, null), 1000);
  const cfg = {
    BaseHp: 1000,
    BaseAtk: 100,
    BaseDef: 50,
    BaseSpeed: 100,
    BaseCritRate: 10,
    BaseCritDamage: 150,
    HpGrowthPerLevel: 100,
    AtkGrowthPerLevel: 10,
    DefGrowthPerLevel: 5,
  };
  const hero = {Level: 1, Star: 1, Quality: 0};
  const cpLv1 = computeHeroCombatPower(hero, cfg);
  assert.ok(cpLv1 > 0);
  const cpHigher = computeHeroCombatPower({Level: 10, Star: 3, Quality: 2}, cfg);
  assert.ok(cpHigher > cpLv1);
});

test("rateLimiter.consumeMemory allows within limit and blocks overflow", () => {
  const bucketKey = `unit_test_${Date.now()}_${Math.random()}`;
  assert.equal(consumeMemory(bucketKey, 2, 60).allowed, true);
  assert.equal(consumeMemory(bucketKey, 2, 60).allowed, true);
  const blocked = consumeMemory(bucketKey, 2, 60);
  assert.equal(blocked.allowed, false);
  assert.ok(blocked.retryAfterSec >= 1);
  assert.equal(hashKey("test@example.com").length, 40);
  const err = buildRateLimitError(12);
  assert.equal(err.code, "resource-exhausted");
  assert.ok(RULES.redeemGiftcode && RULES.checkLoginAllowed);
});

test("secureCall.assertSafePayload blocks prototype pollution, deep & oversized data", () => {
  assertSafePayload(null);
  assertSafePayload({serverId: "server-1", count: 1});
  assert.throws(() => assertSafePayload(["not", "an", "object"]));

  const protoPayload = JSON.parse("{\"__proto__\":{\"polluted\":true}}");
  assert.throws(() => assertSafePayload(protoPayload), (e) => e.code === "invalid-argument");

  const deep = {};
  let cursor = deep;
  for (let i = 0; i < 15; i++) {
    cursor.next = {};
    cursor = cursor.next;
  }
  assert.throws(() => assertSafePayload(deep), (e) => e.code === "invalid-argument");
  assert.throws(
      () => assertSafePayload({big: "a".repeat(130 * 1024)}),
      (e) => e.code === "invalid-argument",
  );
});

test("analyticsTracker normalizes platforms and UTC+7 date keys", () => {
  assert.equal(normalizePlatformKey("WindowsPlayer"), "pc");
  assert.equal(normalizePlatformKey("WindowsEditor"), "pc");
  assert.equal(normalizePlatformKey("WebGLPlayer"), "web");
  assert.equal(normalizePlatformKey("Android"), "android");
  assert.equal(normalizePlatformKey("IPhonePlayer"), "ios");
  assert.equal(normalizePlatformKey("PlayStation"), "other");
  assert.equal(normalizePlatformKey(""), "");

  // 2026-12-14 18:00:00 UTC = 2026-12-15 01:00:00 UTC+7
  const utcMs = Date.UTC(2026, 11, 14, 18, 0, 0);
  assert.equal(getVietnamDateKey(utcMs), "2026-12-15");
});
