using Extinction.Core;
using Extinction.Survivors;
using Xunit;

namespace Extinction.Tests
{
    public class StreetRecruitmentTests
    {
        private static SurvivorManager CreateManager(GameContext context, int maxFollowers = 8)
        {
            var mgr = new SurvivorManager(context);
            // Use reflection-free approach: initialize via public API if available,
            // otherwise test through behavior. We test public contract only.
            return mgr;
        }

        [Fact]
        public void RecruitBlockReasonCoversStreetCases()
        {
            // Hostile faction blocks
            Assert.Equal("Facção hostil!",
                SurvivorPolicy.RecruitBlockReason(0, 8, SurvivorFaction.Hostile));
            // Trader type blocks
            Assert.Equal("É trader",
                SurvivorPolicy.RecruitBlockReason(0, 8, SurvivorFaction.Friendly, SurvivorType.Trader));
            // Group full blocks
            Assert.Equal("Grupo cheio",
                SurvivorPolicy.RecruitBlockReason(8, 8, SurvivorFaction.Friendly));
            // Friendly civilian is OK
            Assert.Null(
                SurvivorPolicy.RecruitBlockReason(0, 8, SurvivorFaction.Friendly, SurvivorType.Civilian));
        }

        [Fact]
        public void ShouldRecruitRespectsCaps()
        {
            Assert.False(SurvivorPolicy.ShouldRecruit(8, 8, SurvivorFaction.Friendly, false));
            Assert.True(SurvivorPolicy.ShouldRecruit(0, 8, SurvivorFaction.Friendly, false));
            Assert.False(SurvivorPolicy.ShouldRecruit(0, 8, SurvivorFaction.Hostile, false));
            Assert.False(SurvivorPolicy.ShouldRecruit(0, 8, SurvivorFaction.Friendly, true)); // already follower
        }

        [Fact]
        public void RegroupSpotIsCircular()
        {
            var s0 = SurvivorPolicy.RegroupSpot(0, 0, 0, 0, 1, 10f);
            Assert.Equal(10f, s0.DistanceTo(new WorldPosition(0, 0, 0)), 2);
            var s1 = SurvivorPolicy.RegroupSpot(0, 0, 0, 1, 2, 10f);
            var s2 = SurvivorPolicy.RegroupSpot(0, 0, 0, 0, 2, 10f);
            Assert.NotEqual(s0.X, s1.X);
        }
    }
}
