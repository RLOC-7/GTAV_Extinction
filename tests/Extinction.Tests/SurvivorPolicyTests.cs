using Extinction.Survivors;
using Xunit;

namespace Extinction.Tests
{
    public class SurvivorPolicyTests
    {
        [Fact]
        public void RecruitBlockReasonExplains()
        {
            Assert.Null(SurvivorPolicy.RecruitBlockReason(0, 8, SurvivorFaction.Neutral, SurvivorType.Civilian));
            Assert.Equal("Facção hostil!", SurvivorPolicy.RecruitBlockReason(0, 8, SurvivorFaction.Hostile, SurvivorType.Bandit));
            Assert.Equal("É trader", SurvivorPolicy.RecruitBlockReason(0, 8, SurvivorFaction.Neutral, SurvivorType.Trader));
            Assert.Equal("Grupo cheio", SurvivorPolicy.RecruitBlockReason(8, 8, SurvivorFaction.Neutral, SurvivorType.Civilian));
        }

        [Fact]
        public void ShouldRecruitUnchanged()
        {
            Assert.True(SurvivorPolicy.ShouldRecruit(0, 8, SurvivorFaction.Neutral, false, SurvivorType.Civilian));
            Assert.False(SurvivorPolicy.ShouldRecruit(0, 8, SurvivorFaction.Neutral, true, SurvivorType.Civilian));
            Assert.False(SurvivorPolicy.ShouldRecruit(0, 8, SurvivorFaction.Hostile, false, SurvivorType.Bandit));
            Assert.False(SurvivorPolicy.ShouldRecruit(0, 8, SurvivorFaction.Neutral, false, SurvivorType.Trader));
            Assert.False(SurvivorPolicy.ShouldRecruit(8, 8, SurvivorFaction.Neutral, false, SurvivorType.Civilian));
        }

        [Fact]
        public void RegroupSpotRingsAroundPlayer()
        {
            var a = SurvivorPolicy.RegroupSpot(100, 200, 30, 0, 4, 2.5f);
            Assert.Equal(102.5f, a.X, 3);
            Assert.Equal(200f, a.Y, 3);
            Assert.Equal(30f, a.Z, 3);
            var b = SurvivorPolicy.RegroupSpot(100, 200, 30, 2, 4, 2.5f);
            Assert.Equal(97.5f, b.X, 3);
            Assert.Equal(200f, b.Y, 3);
        }
    }
}
