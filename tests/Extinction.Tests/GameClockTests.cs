using Extinction.Core;
using Xunit;

namespace Extinction.Tests
{
    public class GameClockTests
    {
        [Fact]
        public void ElapsedNormal()
        {
            Assert.Equal(5000, GameClock.ElapsedMs(15000, 10000));
            Assert.True(GameClock.HasElapsed(70000, 10000, 60000));
            Assert.False(GameClock.HasElapsed(69999, 10000, 60000));
        }

        [Fact]
        public void ElapsedAcrossTickCountWrap()
        {
            int nearMax = int.MaxValue - 1000;
            int wrapped = int.MinValue + 4000;
            long elapsed = GameClock.ElapsedMs(wrapped, nearMax);
            Assert.True(elapsed > 4000 && elapsed < 10000);
            Assert.True(GameClock.HasElapsed(wrapped, nearMax, 4000));
            Assert.False(GameClock.HasElapsed(wrapped, nearMax, 60000));
        }

        [Fact]
        public void CooldownSurvivesWrap()
        {
            int last = int.MaxValue - 5000;
            int now = int.MinValue + 5000;
            Assert.True(GameClock.HasElapsed(now, last, 6000));
            Assert.False(GameClock.ElapsedMs(now, last) < 0);
        }
    }
}
