using Extinction.Core;
using Extinction.Progression;
using Xunit;

namespace Extinction.Tests
{
    public class VanillaStatsPolicyTests
    {
        [Theory]
        [InlineData(SkillId.Combat, VanillaStatType.Strength)]
        [InlineData(SkillId.Survival, VanillaStatType.Stamina)]
        [InlineData(SkillId.Stealth, VanillaStatType.Stealth)]
        [InlineData(SkillId.Shooting, VanillaStatType.Shooting)]
        [InlineData(SkillId.Driving, VanillaStatType.Driving)]
        [InlineData(SkillId.Flying, VanillaStatType.Flying)]
        [InlineData(SkillId.LungCapacity, VanillaStatType.LungCapacity)]
        [InlineData(SkillId.Scavenging, VanillaStatType.None)]
        [InlineData(SkillId.Medical, VanillaStatType.None)]
        [InlineData(SkillId.Engineering, VanillaStatType.None)]
        [InlineData(SkillId.Senses, VanillaStatType.None)]
        public void MapsSkillsToVanillaStats(SkillId skill, VanillaStatType expected)
        {
            Assert.Equal(expected, VanillaStatsPolicy.StatFor(skill));
            Assert.Equal(expected != VanillaStatType.None, VanillaStatsPolicy.IsVanillaBacked(skill));
        }

        [Theory]
        [InlineData(PlayerPedKind.Michael, VanillaStatType.Stamina, "SP0_STAMINA")]
        [InlineData(PlayerPedKind.Franklin, VanillaStatType.Shooting, "SP1_SHOOTING_ABILITY")]
        [InlineData(PlayerPedKind.Trevor, VanillaStatType.Flying, "SP2_FLYING_ABILITY")]
        [InlineData(PlayerPedKind.Freemode, VanillaStatType.Strength, "MP0_STRENGTH")]
        [InlineData(PlayerPedKind.Other, VanillaStatType.Stamina, null)]
        [InlineData(PlayerPedKind.Michael, VanillaStatType.None, null)]
        public void ResolvesNativeStatNamesByPedKind(PlayerPedKind kind, VanillaStatType stat, string expected)
        {
            Assert.Equal(expected, VanillaStatsPolicy.StatName(kind, stat));
        }

        [Theory]
        [InlineData(0, 10, 0)]
        [InlineData(1, 10, 10)]
        [InlineData(5, 10, 50)]
        [InlineData(10, 10, 100)]
        [InlineData(15, 10, 100)]
        public void TargetStatValueScalesAndClamps(int points, int max, int expected)
        {
            Assert.Equal(expected, VanillaStatsPolicy.TargetStatValue(points, max));
        }

        [Fact]
        public void MergeVanillaStatNeverDowngradesEarnedStat()
        {
            Assert.Equal(75, VanillaStatsPolicy.MergeVanillaStat(75, 40));
            Assert.Equal(80, VanillaStatsPolicy.MergeVanillaStat(50, 80));
            Assert.Equal(100, VanillaStatsPolicy.MergeVanillaStat(120, 10));
            Assert.Equal(0, VanillaStatsPolicy.MergeVanillaStat(-5, 0));
        }

        [Fact]
        public void SensoryRadiiGrowWithSkillPoints()
        {
            Assert.Equal(0f, VanillaStatsPolicy.SenseRevealRadius(0, 10));
            Assert.Equal(27f, VanillaStatsPolicy.SenseRevealRadius(1, 10));
            Assert.Equal(90f, VanillaStatsPolicy.SenseRevealRadius(10, 10));

            Assert.Equal(0f, VanillaStatsPolicy.LootSenseRadius(0, 10));
            Assert.Equal(12.5f, VanillaStatsPolicy.LootSenseRadius(1, 10));
            Assert.Equal(35f, VanillaStatsPolicy.LootSenseRadius(10, 10));
        }

        [Fact]
        public void MedicalScalesReduceInfectionAndBleedChancesWithFloor()
        {
            Assert.Equal(1.0, VanillaStatsPolicy.InfectionChanceScale(0.0), 6);
            Assert.Equal(0.5, VanillaStatsPolicy.InfectionChanceScale(0.5), 6);
            Assert.Equal(0.4, VanillaStatsPolicy.InfectionChanceScale(0.9), 6);

            Assert.Equal(1.0, VanillaStatsPolicy.BleedChanceScale(0.0), 6);
            Assert.Equal(0.6, VanillaStatsPolicy.BleedChanceScale(0.5), 6);
            Assert.Equal(0.4, VanillaStatsPolicy.BleedChanceScale(0.9), 6);
        }
    }
}
