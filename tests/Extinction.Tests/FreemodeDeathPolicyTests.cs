using Xunit;
using Extinction.Survival;

namespace Extinction.Tests
{
    public class FreemodeDeathPolicyTests
    {
        [Fact]
        public void ShouldClearInventoryFollowsPreserveInventory()
        {
            Assert.False(FreemodeDeathPolicy.ShouldClearInventory(true));
            Assert.True(FreemodeDeathPolicy.ShouldClearInventory(false));
        }

        [Theory]
        [InlineData(0, 10.0, 0)]
        [InlineData(100, 0.0, 0)]
        [InlineData(100, 100.0, 100)]
        [InlineData(1000, 10.0, 100)]
        [InlineData(1000, 33.0, 330)]
        [InlineData(7, 100.0, 7)]
        public void ComputeXpLostIsClampedToTotalXp(int totalXp, double penaltyPercent, int expected)
        {
            Assert.Equal(expected, FreemodeDeathPolicy.ComputeXpLost(totalXp, penaltyPercent));
        }

        [Fact]
        public void ApplyXpPenaltyWithoutPenaltyChangesNothing()
        {
            var outcome = FreemodeDeathPolicy.ApplyXpPenalty(500, 20, 3, 100, 1.5, 0.0);
            Assert.Equal(0, outcome.XpLost);
            Assert.Equal(500, outcome.NewTotalXp);
            Assert.Equal(20, outcome.NewXpIntoLevel);
            Assert.Equal(3, outcome.NewLevel);
            Assert.Equal(0, outcome.LevelsLost);
        }

        [Fact]
        public void ApplyXpPenaltyRemovesPercentAndRecalculates()
        {
            // 10% de 1000 = 100 de XP perdidos.
            var outcome = FreemodeDeathPolicy.ApplyXpPenalty(1000, 100, 4, 100, 1.5, 10.0);
            Assert.Equal(100, outcome.XpLost);
            Assert.Equal(900, outcome.NewTotalXp);
        }

        [Fact]
        public void ApplyXpPenaltyCanDropLevels()
        {
            // TotalXp baixo, perder tudo volta ao nivel 1.
            var outcome = FreemodeDeathPolicy.ApplyXpPenalty(100, 50, 2, 100, 1.5, 100.0);
            Assert.Equal(100, outcome.XpLost);
            Assert.Equal(0, outcome.NewTotalXp);
            Assert.Equal(1, outcome.NewLevel);
            Assert.True(outcome.LevelsLost >= 1);
        }

        [Fact]
        public void ApplyXpPenaltyNeverNegative()
        {
            var outcome = FreemodeDeathPolicy.ApplyXpPenalty(10, 5, 1, 100, 1.5, 100.0);
            Assert.Equal(0, outcome.NewTotalXp);
            Assert.Equal(0, outcome.NewXpIntoLevel);
            Assert.Equal(1, outcome.NewLevel);
        }
    }
}
