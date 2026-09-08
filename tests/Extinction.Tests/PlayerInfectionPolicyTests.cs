using Extinction.Survival;
using Xunit;

namespace Extinction.Tests
{
    public class PlayerInfectionPolicyTests
    {
        [Fact]
        public void ImmunityRollsOnceOnFirstBite()
        {
            Assert.True(PlayerInfectionPolicy.ShouldGrantImmunity(0.01, 0.05, false, InfectionStage.None));
            Assert.False(PlayerInfectionPolicy.ShouldGrantImmunity(0.01, 0.05, true, InfectionStage.None));
            Assert.False(PlayerInfectionPolicy.ShouldGrantImmunity(0.01, 0.05, false, InfectionStage.Exposed));
            Assert.False(PlayerInfectionPolicy.ShouldGrantImmunity(0.5, 0.05, false, InfectionStage.None));
        }

        [Fact]
        public void ImmuneNeverInfects()
        {
            Assert.False(PlayerInfectionPolicy.ShouldInfect(0.0, 1.0, true, InfectionStage.None));
            Assert.False(PlayerInfectionPolicy.ShouldInfect(0.0, 1.0, false, InfectionStage.Exposed));
            Assert.True(PlayerInfectionPolicy.ShouldInfect(0.1, 0.25, false, InfectionStage.None));
        }

        [Fact]
        public void StagesAdvanceInOrder()
        {
            Assert.Equal(InfectionStage.Incubating, PlayerInfectionPolicy.NextStage(InfectionStage.Exposed));
            Assert.Equal(InfectionStage.Symptomatic, PlayerInfectionPolicy.NextStage(InfectionStage.Incubating));
            Assert.Equal(InfectionStage.Critical, PlayerInfectionPolicy.NextStage(InfectionStage.Symptomatic));
            Assert.Equal(InfectionStage.Critical, PlayerInfectionPolicy.NextStage(InfectionStage.Critical));
        }

        [Fact]
        public void OnlyLateStagesDamage()
        {
            Assert.Equal(0, PlayerInfectionPolicy.StageDamagePerSec(InfectionStage.Exposed, 1.0, 4.0));
            Assert.Equal(0, PlayerInfectionPolicy.StageDamagePerSec(InfectionStage.Incubating, 1.0, 4.0));
            Assert.Equal(1.0, PlayerInfectionPolicy.StageDamagePerSec(InfectionStage.Symptomatic, 1.0, 4.0));
            Assert.Equal(4.0, PlayerInfectionPolicy.StageDamagePerSec(InfectionStage.Critical, 1.0, 4.0));
        }

        [Theory]
        [InlineData(100.0, 100.0, InfectionStage.None, true, true)]
        [InlineData(50.0, 100.0, InfectionStage.Critical, true, true)]
        [InlineData(50.0, 100.0, InfectionStage.Critical, false, false)]
        [InlineData(50.0, 100.0, InfectionStage.Symptomatic, true, false)]
        [InlineData(50.0, 100.0, InfectionStage.None, true, false)]
        public void SprintLockCoversExhaustionAndCritical(double fatigue, double threshold, InfectionStage stage, bool criticalBlocks, bool expected)
        {
            Assert.Equal(expected, PlayerInfectionPolicy.ShouldLockSprint(fatigue, threshold, stage, criticalBlocks));
        }
    }
}
