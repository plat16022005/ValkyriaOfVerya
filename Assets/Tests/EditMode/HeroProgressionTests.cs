using NUnit.Framework;

namespace Valkyria.Tests.EditMode
{
    public class HeroProgressionTests
    {
        [Test]
        public void HeroQualityConfig_ClampsQualityAndReturnsExpectedMaxLevels()
        {
            Assert.AreEqual(0, HeroQualityConfig.ClampQuality(-3));
            Assert.AreEqual(HeroQualityConfig.MAX_QUALITY, HeroQualityConfig.ClampQuality(99));
            Assert.AreEqual(20, HeroQualityConfig.GetMaxLevel(0));
            Assert.AreEqual(40, HeroQualityConfig.GetMaxLevel(1));
            Assert.AreEqual(100, HeroQualityConfig.GetMaxLevel(5));
        }

        [Test]
        public void HeroQualityConfig_StatBonusIncreasesWithTier()
        {
            var common = HeroQualityConfig.GetTier(0);
            var mythic = HeroQualityConfig.GetTier(5);

            Assert.AreEqual(0f, common.StatBonusPercent, 0.0001f);
            Assert.AreEqual(1.0f, mythic.StatBonusPercent, 0.0001f);
            Assert.AreEqual(0, mythic.CoreCostToNext);
        }
    }
}
