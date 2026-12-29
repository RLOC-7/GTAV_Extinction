using System.Collections.Generic;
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

        [Fact]
        public void IsRecentSoundReturnsFalseForEmptyList()
        {
            var recent = new List<string>();
            Assert.False(ZombieAudioPolicy.IsRecentSound("PAIN_LOW", recent, 4));
        }

        [Fact]
        public void IsRecentSoundDetectsRecentSound()
        {
            var recent = new List<string> { "GROAN_1", "PAIN_LOW", "SCREAM_A" };
            Assert.True(ZombieAudioPolicy.IsRecentSound("PAIN_LOW", recent, 4));
        }

        [Fact]
        public void IsRecentSoundRespectsMaxRecentWindow()
        {
            var recent = new List<string> { "A", "B", "C", "D", "E" };
            // Only the last 4 are checked: "B", "C", "D", "E".
            Assert.True(ZombieAudioPolicy.IsRecentSound("E", recent, 4));
            Assert.True(ZombieAudioPolicy.IsRecentSound("B", recent, 4));
            // "A" fell out of the window.
            Assert.False(ZombieAudioPolicy.IsRecentSound("A", recent, 4));
        }

        [Fact]
        public void IsRecentSoundIsCaseInsensitive()
        {
            var recent = new List<string> { "pain_low" };
            Assert.True(ZombieAudioPolicy.IsRecentSound("PAIN_LOW", recent, 4));
        }

        [Fact]
        public void IsRecentSoundReturnsFalseForNullOrEmptySoundId()
        {
            var recent = new List<string> { "PAIN_LOW" };
            Assert.False(ZombieAudioPolicy.IsRecentSound(null, recent, 4));
            Assert.False(ZombieAudioPolicy.IsRecentSound("", recent, 4));
        }

        [Fact]
        public void IsRecentSoundDisabledWhenMaxRecentIsZeroOrNegative()
        {
            var recent = new List<string> { "PAIN_LOW" };
            Assert.False(ZombieAudioPolicy.IsRecentSound("PAIN_LOW", recent, 0));
            Assert.False(ZombieAudioPolicy.IsRecentSound("PAIN_LOW", recent, -1));
        }

        [Fact]
        public void IsRecentSoundReturnsFalseForNullList()
        {
            Assert.False(ZombieAudioPolicy.IsRecentSound("PAIN_LOW", null, 4));
        }
    }
}
