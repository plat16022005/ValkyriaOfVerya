using NUnit.Framework;

namespace Valkyria.Tests.EditMode
{
    public class EquipmentStatBonusTests
    {
        [Test]
        public void AddToBonus_AggregatesFlatAndPercentStats()
        {
            var bonus = EquipmentStatBonus.Zero;
            EquipStatUtil.AddToBonus(ref bonus, (int)EquipStatType.Hp, 500f);
            EquipStatUtil.AddToBonus(ref bonus, (int)EquipStatType.Atk, 60f);
            EquipStatUtil.AddToBonus(ref bonus, (int)EquipStatType.CritRate, 2.5f);

            Assert.AreEqual(500f, bonus.Hp, 0.001f);
            Assert.AreEqual(60f, bonus.Atk, 0.001f);
            Assert.AreEqual(2.5f, bonus.CritRate, 0.001f);
        }

        [Test]
        public void Operators_AddAndSubtractBonusesProperly()
        {
            var a = new EquipmentStatBonus { Hp = 300f, Atk = 50f, Speed = 4f };
            var b = new EquipmentStatBonus { Hp = 200f, Atk = 25f, Speed = 1f };

            var sum = a + b;
            var diff = a - b;

            Assert.AreEqual(500f, sum.Hp, 0.001f);
            Assert.AreEqual(75f, sum.Atk, 0.001f);
            Assert.AreEqual(5f, sum.Speed, 0.001f);
            Assert.AreEqual(100f, diff.Hp, 0.001f);
            Assert.AreEqual(25f, diff.Atk, 0.001f);
        }

        [Test]
        public void ScoreAndFormat_MatchExpectedWeightsAndLabels()
        {
            var bonus = new EquipmentStatBonus { Hp = 100f, Atk = 20f, Def = 10f };
            // 100*0.2 + 20*5 + 10*3 = 20 + 100 + 30 = 150
            Assert.AreEqual(150L, bonus.Score);
            Assert.AreEqual("+2.5%", EquipStatUtil.FormatValue(EquipStatType.CritRate, 2.5f, true));
            Assert.AreEqual("Speed", EquipStatUtil.GetDisplayName(EquipStatType.Speed));
        }
    }
}
