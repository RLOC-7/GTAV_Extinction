using Extinction.Zones;
using Extinction.Zombies;
using Xunit;

namespace Extinction.Tests
{
    public class DensityPolicyTests
    {
        [Theory]
        [InlineData(20, 1.0, 40, 20)]
        [InlineData(20, 2.0, 40, 40)]
        [InlineData(20, 2.0, 30, 30)]
        [InlineData(40, 0.2, 40, 8)]
        [InlineData(20, 0.0, 40, 0)]
        public void DesiredPopulationScalesWithDensity(int basePop, double density, int max, int expected)
        {
            Assert.Equal(expected, DensityPolicy.DesiredPopulation(basePop, density, max));
        }

        [Theory]
        [InlineData(0.02, 0.08, 0.08)]
        [InlineData(0.15, 0.03, 0.15)]
        public void HordeChanceTakesMax(double baseChance, double zoneChance, double expected)
        {
            Assert.Equal(expected, DensityPolicy.HordeChance(baseChance, zoneChance), 5);
        }

        [Theory]
        [InlineData(0, 2.0, 0)]
        [InlineData(3, 2.0, 6)]
        [InlineData(3, 0.2, 1)]
        [InlineData(3, 0.1, 0)]
        [InlineData(1, 0.2, 0)]
        public void ScaleBudgetKeepsZero(int budget, double density, int expected)
        {
            Assert.Equal(expected, DensityPolicy.ScaleBudget(budget, density));
        }

        [Fact]
        public void ExtremeBoostsRunnerAndBrute()
        {
            Assert.Equal(1.5, DensityPolicy.ThreatTypeMultiplier(ZoneThreat.Extreme, "Runner"));
            Assert.Equal(1.5, DensityPolicy.ThreatTypeMultiplier(ZoneThreat.Extreme, "Brute"));
            Assert.Equal(1.5, DensityPolicy.ThreatTypeMultiplier(ZoneThreat.Extreme, "Soldier"));
            Assert.Equal(1.0, DensityPolicy.ThreatTypeMultiplier(ZoneThreat.Extreme, "Walker"));
            Assert.Equal(1.0, DensityPolicy.ThreatTypeMultiplier(ZoneThreat.High, "Runner"));
        }
    }
}
