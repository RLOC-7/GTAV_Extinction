using System.Drawing;
using System.IO;
using Extinction.Core;
using Extinction.UI;
using Xunit;

namespace Extinction.Tests
{
    public class MenuThemeTests
    {
        [Fact]
        public void DefaultsMatchMochilaIdentity()
        {
            var theme = MenuTheme.Default();

            Assert.Equal(Color.FromArgb(240, 2, 2, 3), theme.Background);
            Assert.Equal(Color.FromArgb(255, 0, 255, 102), theme.Accent);
            Assert.Equal(Color.FromArgb(100, 31, 40, 51), theme.Slot);
            Assert.Equal(1f, theme.Scale);
        }

        [Fact]
        public void NullConfigGivesDefaults()
        {
            var theme = MenuTheme.FromConfig(null);

            Assert.Equal(Color.FromArgb(255, 0, 255, 102), theme.Accent);
        }

        [Fact]
        public void FromConfigReadsMenuSection()
        {
            var path = Path.Combine(Path.GetTempPath(), Path.GetRandomFileName() + ".ini");
            File.WriteAllText(path,
                "[Menu]\r\n" +
                "AccentR=255\r\n" +
                "AccentG=200\r\n" +
                "AccentB=50\r\n" +
                "BgOpacity=180\r\n" +
                "SlotOpacity=120\r\n" +
                "Scale=1.5\r\n");

            try
            {
                var config = new Configuration(path);
                config.Load();

                var theme = MenuTheme.FromConfig(config);
                Assert.Equal(Color.FromArgb(255, 255, 200, 50), theme.Accent);
                Assert.Equal(180, theme.Background.A);
                Assert.Equal(120, theme.Slot.A);
                Assert.Equal(1.5f, theme.Scale);
            }
            finally
            {
                File.Delete(path);
            }
        }

        [Fact]
        public void FromConfigClamps()
        {
            var path = Path.Combine(Path.GetTempPath(), Path.GetRandomFileName() + ".ini");
            File.WriteAllText(path,
                "[Menu]\r\n" +
                "AccentR=999\r\n" +
                "AccentG=-5\r\n" +
                "Scale=9.0\r\n");

            try
            {
                var config = new Configuration(path);
                config.Load();

                var theme = MenuTheme.FromConfig(config);
                Assert.Equal(255, theme.Accent.R);
                Assert.Equal(0, theme.Accent.G);
                Assert.Equal(2f, theme.Scale);
            }
            finally
            {
                File.Delete(path);
            }
        }
    }
}
