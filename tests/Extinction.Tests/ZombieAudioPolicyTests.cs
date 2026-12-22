using Extinction.Zombies;
using Xunit;

namespace Extinction.Tests
{
    public class ZombieAudioPolicyTests
    {
        [Fact]
        public void SharedVoiceChannelHonorsMinimumInterval()
        {
            Assert.False(ZombieAudioPolicy.CanPlay(999, 0, true, 1000));
            Assert.True(ZombieAudioPolicy.CanPlay(1000, 0, true, 1000));
            Assert.True(ZombieAudioPolicy.CanPlay(0, 0, false, 1000));
            Assert.True(ZombieAudioPolicy.CanPlay(10, 10, true, 0));
        }

        [Fact]
        public void GlobalVoiceChannelSupportsTickCountWraparound()
        {
            Assert.False(ZombieAudioPolicy.CanPlay(
                (long)int.MinValue + 498,
                (long)int.MaxValue - 500,
                true,
                1000));
            Assert.True(ZombieAudioPolicy.CanPlay(
                (long)int.MinValue + 499,
                (long)int.MaxValue - 500,
                true,
                1000));
        }

        [Theory]
        [InlineData(ZombieState.Chasing, true)]
        [InlineData(ZombieState.Attacking, true)]
        [InlineData(ZombieState.Idle, false)]
        [InlineData(ZombieState.Searching, false)]
        public void OnlyEngagedStatesCanKeepScreamAudioQueued(ZombieState state, bool expected)
        {
            Assert.Equal(expected, ZombieAudioPolicy.IsVocalState(state));
        }
    }
}
