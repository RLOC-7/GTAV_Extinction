using Extinction.Survival;
using Xunit;

namespace Extinction.Tests
{
    public class SurvivalStatsTests
    {
        [Fact]
        public void ClampKeepsWithinBounds()
        {
            var s = new SurvivalStats { Hunger = -10, Thirst = 150, Fatigue = 200 };
            s.Clamp();
            Assert.Equal(0, s.Hunger);
            Assert.Equal(100, s.Thirst);
            Assert.Equal(100, s.Fatigue);
        }

        [Fact]
        public void CloneIsIndependent()
        {
            var a = new SurvivalStats { Hunger = 80, Thirst = 60, Fatigue = 20 };
            var b = a.Clone();
            b.Hunger = 0;
            Assert.Equal(80, a.Hunger);
        }

        [Fact]
        public void DefaultsAreCorrect()
        {
            var s = new SurvivalStats();
            Assert.Equal(100, s.Hunger);
            Assert.Equal(100, s.Thirst);
            Assert.Equal(0, s.Fatigue);
        }

        [Fact]
        public void ClearAfflictionsResetsImmunity()
        {
            var s = new SurvivalStats { IsImmune = true, InfectionStage = InfectionStage.Symptomatic };
            s.BleedExpiries.Add(1000L);
            s.ClearAfflictions();
            Assert.False(s.IsImmune);
            Assert.Equal(InfectionStage.None, s.InfectionStage);
            Assert.Empty(s.BleedExpiries);
        }
    }
}
