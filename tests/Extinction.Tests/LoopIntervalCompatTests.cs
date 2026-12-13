using System.Collections.Generic;
using System.IO;
using Extinction.Core;
using Xunit;

namespace Extinction.Tests
{
    public class LoopIntervalCompatTests
    {
        private static GameLoop LoopForIni(string body)
        {
            var path = Path.Combine(Path.GetTempPath(), Path.GetRandomFileName() + ".ini");
            File.WriteAllText(path, body);
            try
            {
                var config = new Configuration(path);
                config.Load();
                var context = new GameContext(new Logger(null, null, logToFile: false), config);
                return context.GameLoop;
            }
            finally
            {
                File.Delete(path);
            }
        }

        [Fact]
        public void LegacyKeysStillHonored()
        {
            var loop = LoopForIni("[Loop]\nSlowTickIntervalMs=100\nSlowTick2IntervalMs=2000\nRegularTickIntervalMs=9000\n");
            Assert.Equal(100, loop.GetInterval(TickFrequency.Slow).TotalMilliseconds);
            Assert.Equal(2000, loop.GetInterval(TickFrequency.Regular).TotalMilliseconds);
            Assert.Equal(9000, loop.GetInterval(TickFrequency.Infrequent).TotalMilliseconds);
        }

        [Fact]
        public void NewKeysHonored()
        {
            var loop = LoopForIni("[Loop]\nSlowMs=111\nRegularMs=2222\nInfrequentMs=9999\n");
            Assert.Equal(111, loop.GetInterval(TickFrequency.Slow).TotalMilliseconds);
            Assert.Equal(2222, loop.GetInterval(TickFrequency.Regular).TotalMilliseconds);
            Assert.Equal(9999, loop.GetInterval(TickFrequency.Infrequent).TotalMilliseconds);
        }

        [Fact]
        public void NewKeysWinOverLegacy()
        {
            var loop = LoopForIni("[Loop]\nSlowMs=111\nSlowTickIntervalMs=100\n");
            Assert.Equal(111, loop.GetInterval(TickFrequency.Slow).TotalMilliseconds);
        }

        [Fact]
        public void DefaultsWithoutKeys()
        {
            var loop = LoopForIni("[General]\nDebug=false\n");
            Assert.Equal(250, loop.GetInterval(TickFrequency.Slow).TotalMilliseconds);
            Assert.Equal(1000, loop.GetInterval(TickFrequency.Regular).TotalMilliseconds);
            Assert.Equal(5000, loop.GetInterval(TickFrequency.Infrequent).TotalMilliseconds);
        }

        [Fact]
        public void MinimumsClamped()
        {
            var loop = LoopForIni("[Loop]\nSlowMs=10\nRegularMs=10\nInfrequentMs=10\n");
            Assert.Equal(50, loop.GetInterval(TickFrequency.Slow).TotalMilliseconds);
            Assert.Equal(250, loop.GetInterval(TickFrequency.Regular).TotalMilliseconds);
            Assert.Equal(1000, loop.GetInterval(TickFrequency.Infrequent).TotalMilliseconds);
        }
    }
}
