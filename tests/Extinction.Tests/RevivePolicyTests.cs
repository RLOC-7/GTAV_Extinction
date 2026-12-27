using Extinction.Zombies;
using Xunit;

namespace Extinction.Tests
{
    public class RevivePolicyTests
    {
        private static ReviveConfig Config()
        {
            return new ReviveConfig { Enabled = true, Chance = 0.35, DelayMs = 10000, MaxRevives = 1, PauseRadiusM = 3f };
        }

        [Fact]
        public void CleanKillUnderChanceRevives()
        {
            Assert.True(RevivePolicy.ShouldRevive(0.1, KillKind.Normal, 0, Config()));
            Assert.False(RevivePolicy.ShouldRevive(0.9, KillKind.Normal, 0, Config()));
        }

        [Fact]
        public void DirtyKillsNeverRevive()
        {
            var config = Config();
            Assert.False(RevivePolicy.ShouldRevive(0.0, KillKind.Headshot, 0, config));
            Assert.False(RevivePolicy.ShouldRevive(0.0, KillKind.Burning, 0, config));
            Assert.False(RevivePolicy.ShouldRevive(0.0, KillKind.Exploded, 0, config));
        }

        [Fact]
        public void ReviveCapAndSwitchesRespected()
        {
            var config = Config();
            Assert.False(RevivePolicy.ShouldRevive(0.1, KillKind.Normal, 1, config));
            Assert.False(RevivePolicy.ShouldRevive(0.1, KillKind.Normal, 0, new ReviveConfig { Enabled = false, Chance = 1.0 }));
            Assert.False(RevivePolicy.ShouldRevive(0.1, KillKind.Normal, 0, null));
            Assert.False(RevivePolicy.ShouldRevive(0.1, KillKind.Normal, 0, new ReviveConfig { Enabled = true, Chance = 0.0 }));
            var multi = Config();
            multi.MaxRevives = 2;
            Assert.True(RevivePolicy.ShouldRevive(0.1, KillKind.Normal, 1, multi));
        }

        [Fact]
        public void ReviveDueNeedsTimeAndDistance()
        {
            Assert.True(RevivePolicy.ReviveDue(20000, 15000, false));
            Assert.False(RevivePolicy.ReviveDue(14000, 15000, false));
            Assert.False(RevivePolicy.ReviveDue(20000, 15000, true));
            Assert.False(RevivePolicy.ReviveDue(20000, 0, false));
        }

        [Fact]
        public void ScheduledReviveUsesWrapSafeClockAndExplicitState()
        {
            var deadline = (long)int.MaxValue - 100 + 500;

            Assert.False(RevivePolicy.ReviveDue(
                (long)int.MinValue + 398, deadline, hasScheduledRevive: true, playerNear: false));
            Assert.True(RevivePolicy.ReviveDue(
                (long)int.MinValue + 399, deadline, hasScheduledRevive: true, playerNear: false));
            Assert.False(RevivePolicy.ReviveDue(
                (long)int.MinValue + 399, deadline, hasScheduledRevive: false, playerNear: false));
        }

        [Fact]
        public void RearmAfterPauseGivesGraceOnStepAway()
        {
            Assert.Equal(22000, RevivePolicy.RearmAfterPause(20000, 15000, true, 2000));
            Assert.Equal(15000, RevivePolicy.RearmAfterPause(20000, 15000, false, 2000));
            Assert.Equal(15000, RevivePolicy.RearmAfterPause(14000, 15000, true, 2000));
            Assert.Equal(0, RevivePolicy.RearmAfterPause(20000, 0, true, 2000));
        }
    }
}
