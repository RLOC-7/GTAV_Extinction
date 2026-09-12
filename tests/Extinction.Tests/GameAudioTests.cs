using Extinction.Core;
using Xunit;

namespace Extinction.Tests
{
    public class GameAudioTests
    {
        [Fact]
        public void EnabledDefaultsTrue()
        {
            Assert.True(GameAudio.Enabled(null));
            Assert.True(GameAudio.Enabled(new Configuration()));
        }

        [Fact]
        public void PlayNeverThrows()
        {
            GameAudio.Play(null, null, null);
            GameAudio.Play(null, "SELECT", GameAudio.FrontendSet);
            GameAudio.Move(null);
            GameAudio.Select(null);
            GameAudio.Back(null);
            GameAudio.Error(null);
            GameAudio.RankUp(null);
        }
    }
}
