const test = require("node:test");
const assert = require("node:assert/strict");

const gacha = require("../modules/gacha/gachaController")._test;
const giftcode = require("../modules/giftcode/giftcodeController")._test;
const battle = require("../modules/battle/battleController")._test;
const mail = require("../modules/mail/mailController")._test;
const item = require("../modules/item/itemController")._test;
const arena = require("../modules/arena/arenaController")._test;
const shop = require("../modules/shop/shopController")._test;
const leaderboard = require("../modules/leaderboard/leaderboardSync");

test("Gacha helpers normalize hero keys and lookup case-insensitively", () => {
  assert.equal(gacha.normalizeHeroKey("hero_Irina"), "irina");
  assert.equal(gacha.normalizeHeroKey("Yuki"), "yuki");
  assert.equal(gacha.toCanonicalHeroId("ayu"), "hero_ayu");
  assert.equal(gacha.toCanonicalHeroId("hero_ayu"), "hero_ayu");
  assert.equal(gacha.getIgnoreCase({HeroName: "Ayu"}, "heroname"), "Ayu");
});

test("Giftcode validation checks format, schedule window and allowed servers", () => {
  assert.equal(giftcode.GIFTCODE_RE.test("VALKYRIA2026"), true);
  assert.equal(giftcode.GIFTCODE_RE.test("ab"), false);

  const now = Date.parse("2026-12-14T12:00:00Z");
  assert.equal(giftcode.isNotStartedYet("2026-12-15T00:00:00Z", now), true);
  assert.equal(giftcode.isNotStartedYet("2026-12-10T00:00:00Z", now), false);
  assert.equal(giftcode.isExpired("2026-12-14T11:59:59Z", now), true);
  assert.equal(giftcode.isExpired("2026-12-14T13:00:00Z", now), false);

  assert.equal(giftcode.isServerAllowed(["ALL"], "server-1"), true);
  assert.equal(giftcode.isServerAllowed(["server-1", "server-2"], "server-2"), true);
  assert.equal(giftcode.isServerAllowed(["server-1"], "server-3"), false);
});

test("Battle stage helpers normalize, compare and advance stage progression", () => {
  assert.equal(battle.normalizeStageId("stage_1_3"), "1-3");
  assert.equal(battle.normalizeStageId(" 2-5 "), "2-5");
  assert.ok(battle.compareStageOrder("1-4", "1-3") > 0);
  assert.ok(battle.compareStageOrder("2-1", "1-5") > 0);
  assert.equal(battle.resolveNextStageId("1-3", ""), "1-4");
  assert.equal(battle.resolveNextStageId("1-5", ""), "2-1");
  assert.equal(battle.resolveNextStageId("1-2", "stage_1_3"), "1-3");
});

test("Mail helpers normalize rewards and apply currencies/items to player state", () => {
  const rewards = mail.normalizeRewards({
    Gold: 1500,
    Gems: 200,
    Energy: 30,
    Items: [
      {ItemId: "item_01", Quantity: 5, Rarity: 1},
      {ItemId: "bad id!", Quantity: 5},
    ],
  });
  assert.equal(mail.computeHasRewards(rewards), true);
  assert.equal(rewards.Gold, 1500);
  assert.equal(rewards.Gems, 200);
  assert.equal(rewards.Energy, 30);
  assert.equal(rewards.Items.length, 1);
  assert.equal(rewards.Items[0].ItemId, "item_01");

  const applied = mail.applyMailRewardsToPlayerState(
      [{Rewards: rewards}],
      {Gold: 500, Gems: 50, Energy: 10},
      {item_01: 2},
      {},
      new Map(),
  );
  assert.equal(applied.newWallet.Gold, 2000);
  assert.equal(applied.newWallet.Gems, 250);
  assert.equal(applied.newWallet.Energy, 40);
  assert.equal(applied.newInventory.item_01, 7);
});

test("Item & Hero EXP helpers level up correctly and respect max level cap", () => {
  const needed = item.expRequiredForLevel(1);
  assert.ok(needed > 0);

  const up = item.applyExp(1, 0, needed + 10, 20);
  assert.equal(up.level, 2);
  assert.equal(up.exp, 10);

  const capped = item.applyExp(19, 0, 9999999, 20);
  assert.equal(capped.level, 20);
  assert.equal(capped.exp, 0);

  assert.equal(item.parseAmount(5, 100, "SL"), 5);
  assert.throws(() => item.parseAmount(0, 100, "SL"));
});

test("Arena helpers sanitize formation team and compute daily attempts", () => {
  const team = arena.sanitizeTeam([
    {HeroId: "hero_irina", SlotIndex: 1},
    {HeroId: "hero_irina", SlotIndex: 2}, // duplicate hero should be ignored
    {HeroId: "hero_yuki", SlotIndex: 99}, // invalid slot should be ignored
    {HeroId: "hero_ayu", SlotIndex: 4},
  ]);
  assert.equal(team.length, 2);
  assert.equal(arena.isSameArenaTeam(team, [...team]), true);

  const today = new Date().toISOString().slice(0, 10);
  const attempts = arena.computeDailyAttempts(
      {DailyAttemptsResetDate: today, DailyAttemptsUsed: 2},
      today,
  );
  assert.equal(attempts.used, 2);
  assert.ok(attempts.remaining >= 0);

  const resetAttempts = arena.computeDailyAttempts(
      {DailyAttemptsResetDate: "2020-01-01", DailyAttemptsUsed: 5},
      today,
  );
  assert.equal(resetAttempts.used, 0);
});

test("Shop helpers reset daily purchase counts on new UTC date", () => {
  const today = shop.getTodayUtcKey();
  assert.deepEqual(
      shop.resolveDailyPurchasedMap({DateKey: today, PurchasedCounts: {offer_1: 2}}, today),
      {offer_1: 2},
  );
  assert.deepEqual(
      shop.resolveDailyPurchasedMap({DateKey: "2020-01-01", PurchasedCounts: {offer_1: 2}}, today),
      {},
  );
});

test("Leaderboard helpers parse stage progress and build summary record", () => {
  const progress = leaderboard.parseStageProgress("1-4");
  assert.equal(progress.label, "1-4");
  assert.equal(progress.order, 1004);
  assert.equal(leaderboard.formatNumber(12345), "12,345");

  const summary = leaderboard.buildSummaryRecord(
      "uid_1",
      {
        profile: {InGameName: "Tester", Level: 10, AvatarId: "avatar_irina_01"},
        progress: {MaxStage: "1-4", StarsWon: {"1-1": 3, "1-2": 3}},
        heroes: {
          hero_irina: {HeroId: "hero_irina", Level: 10, Quality: 1, Star: 2},
        },
        equipments: {},
        formation: {
          ActiveTeamIndex: 1,
          Team1: [{HeroId: "hero_irina", SlotIndex: 1}],
        },
      },
      new Map([
        ["hero_irina", {HeroName: "Irina", BaseHp: 1000, BaseAtk: 100, BaseDef: 50}],
      ]),
  );
  assert.equal(summary.UserId, "uid_1");
  assert.equal(summary.PlayerName, "Tester");
  assert.equal(summary.StageLabel, "1-4");
  assert.equal(summary.TotalStars, 6);
  assert.ok(summary.CombatPower > 0);
});
