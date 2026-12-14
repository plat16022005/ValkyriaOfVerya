using NUnit.Framework;

namespace Valkyria.Tests.EditMode
{
    public class DamageCalculatorTests
    {
        [Test]
        public void CalculateDamage_ReturnsZeroWhenNullOrZeroMultiplier()
        {
            var calc = DamageCalculator.Instance;
            DamageResult nullRes = calc.CalculateDamage(null, new HeroRuntimeStats(1000, 100, 100, 100, 0, 150));
            Assert.AreEqual(0, nullRes.FinalDamage);

            var attacker = new HeroRuntimeStats(1000, 200, 50, 100, 0, 150);
            var defender = new HeroRuntimeStats(1000, 100, 300, 100, 0, 150, dodgeRate: 0f, parryRate: 0f);
            DamageResult buffRes = calc.CalculateDamage(attacker, defender, skillMultiplier: 0f, enableVariance: false, canDodge: false, canParry: false);
            Assert.AreEqual(0, buffRes.FinalDamage);
        }

        [Test]
        public void CalculateDamage_AppliesDefenseMitigationFormula()
        {
            var attacker = new HeroRuntimeStats(1000, 200, 50, 100, 0f, 150f);
            // DEF = 300 => giam 300 / (300 + 300) = 50% => 200 * 0.5 = 100
            var defender = new HeroRuntimeStats(1000, 100, 300f, 100, 0f, 150f, dodgeRate: 0f, parryRate: 0f);

            DamageResult res = DamageCalculator.Instance.CalculateDamage(
                attacker, defender, skillMultiplier: 1.0f, enableVariance: false, canDodge: false, canParry: false);

            Assert.AreEqual(200, res.RawDamage);
            Assert.AreEqual(100, res.FinalDamage);
            Assert.AreEqual(100, res.MitigatedDamage);
            Assert.IsFalse(res.IsCrit);
        }

        [Test]
        public void CalculateDamage_AppliesGuaranteedCrit()
        {
            var attacker = new HeroRuntimeStats(1000, 200, 50, 100, critRate: 100f, critDamage: 150f);
            var defender = new HeroRuntimeStats(1000, 100, 0f, 100, 0f, 150f, dodgeRate: 0f, parryRate: 0f);

            DamageResult res = DamageCalculator.Instance.CalculateDamage(
                attacker, defender, skillMultiplier: 1.0f, enableVariance: false, canDodge: false, canParry: false);

            Assert.IsTrue(res.IsCrit);
            Assert.AreEqual(300, res.FinalDamage);
        }

        [Test]
        public void CalculateDamage_HandlesGuaranteedDodgeAndParry()
        {
            var attacker = new HeroRuntimeStats(1000, 200, 50, 100, critRate: 0f, critDamage: 150f);

            var dodger = new HeroRuntimeStats(1000, 100, 0f, 100, 0f, 150f, dodgeRate: 100f, parryRate: 0f);
            DamageResult missRes = DamageCalculator.Instance.CalculateDamage(
                attacker, dodger, skillMultiplier: 1.0f, enableVariance: false, canDodge: true, canParry: true);
            Assert.IsTrue(missRes.IsMiss);
            Assert.AreEqual(0, missRes.FinalDamage);

            var parrier = new HeroRuntimeStats(1000, 100, 0f, 100, 0f, 150f, dodgeRate: 0f, parryRate: 100f);
            DamageResult parryRes = DamageCalculator.Instance.CalculateDamage(
                attacker, parrier, skillMultiplier: 1.0f, enableVariance: false, canDodge: false, canParry: true);
            Assert.IsTrue(parryRes.IsParry);
            Assert.AreEqual(100, parryRes.FinalDamage);
        }

        [Test]
        public void HeroRuntimeStats_ShieldAbsorbsDamageBeforeHp()
        {
            var hero = new HeroRuntimeStats(500, 100, 50, 100, 0, 150);
            hero.AddShield(150);

            int hpLost1 = hero.TakeDamage(100);
            Assert.AreEqual(0, hpLost1);
            Assert.AreEqual(50f, hero.Shield, 0.01f);
            Assert.AreEqual(500f, hero.CurrentHp, 0.01f);

            int hpLost2 = hero.TakeDamage(120);
            Assert.AreEqual(70, hpLost2);
            Assert.AreEqual(0f, hero.Shield, 0.01f);
            Assert.AreEqual(430f, hero.CurrentHp, 0.01f);
        }
    }
}
