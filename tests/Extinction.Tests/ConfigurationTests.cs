using System;
using System.IO;
using Extinction.Core;
using Xunit;

namespace Extinction.Tests
{
    public class ConfigurationTests
    {
        [Fact]
        public void LoadsSectionsAndKeys()
        {
            var path = Path.Combine(Path.GetTempPath(), Path.GetRandomFileName() + ".ini");
            File.WriteAllText(path,
                "# comment line\r\n" +
                "[General]\r\n" +
                "Enabled=true\r\n" +
                "LogLevel=Debug\r\n" +
                "MaxZombies=40\r\n" +
                "\r\n" +
                "[Loop]\r\n" +
                "SlowInterval=250\r\n");

            try
            {
                var config = new Configuration(path);
                config.Load();

                Assert.True(config.FileExists);
                Assert.True(config.GetBool("General", "Enabled", false));
                Assert.Equal("Debug", config.GetString("General", "LogLevel"));
                Assert.Equal(40, config.GetInt("General", "MaxZombies", 0));
                Assert.Equal(250, config.GetInt("Loop", "SlowInterval", 0));
            }
            finally
            {
                File.Delete(path);
            }
        }

        [Fact]
        public void MissingFileFallsBackToDefaults()
        {
            var config = new Configuration(@"Z:\does-not-exist\extinction.ini");
            config.Load();

            Assert.False(config.FileExists);
            Assert.False(config.GetBool("General", "Enabled", false));
            Assert.Equal("Info", config.GetString("General", "LogLevel", "Info"));
            Assert.False(config.Has("General", "Anything"));
        }

        [Fact]
        public void InvalidNumericValueFallsBackToDefault()
        {
            var path = Path.Combine(Path.GetTempPath(), Path.GetRandomFileName() + ".ini");
            File.WriteAllText(path, "[Spawn]\nMaxZombies=not-a-number\n");

            try
            {
                var config = new Configuration(path);
                config.Load();

                Assert.Equal(10, config.GetInt("Spawn", "MaxZombies", 10));
            }
            finally
            {
                File.Delete(path);
            }
        }

        [Fact]
        public void KeysWithoutSectionGoToEmptySection()
        {
            var path = Path.Combine(Path.GetTempPath(), Path.GetRandomFileName() + ".ini");
            File.WriteAllText(path, "TopLevel=value\n");

            try
            {
                var config = new Configuration(path);
                config.Load();

                Assert.Equal("value", config.GetString(string.Empty, "TopLevel"));
            }
            finally
            {
                File.Delete(path);
            }
        }

        [Fact]
        public void ReloadRefreshesValues()
        {
            var path = Path.Combine(Path.GetTempPath(), Path.GetRandomFileName() + ".ini");
            File.WriteAllText(path, "[General]\nEnabled=false\n");

            try
            {
                var config = new Configuration(path);
                config.Load();
                Assert.False(config.GetBool("General", "Enabled", true));

                File.WriteAllText(path, "[General]\nEnabled=true\n");
                config.Reload();
                Assert.True(config.GetBool("General", "Enabled", true));
            }
            finally
            {
                File.Delete(path);
            }
        }

        [Fact]
        public void GetEnumParsesInsensitively()
        {
            var path = Path.Combine(Path.GetTempPath(), Path.GetRandomFileName() + ".ini");
            File.WriteAllText(path, "[General]\nLogLevel=warning\n");

            try
            {
                var config = new Configuration(path);
                config.Load();

                Assert.Equal(LogLevel.Warning, config.GetEnum<LogLevel>("General", "LogLevel", LogLevel.Info));
                Assert.Equal(LogLevel.Trace, config.GetEnum<LogLevel>("General", "Missing", LogLevel.Trace));
            }
            finally
            {
                File.Delete(path);
            }
        }

        [Theory]
        [InlineData("1", true)]
        [InlineData("0", false)]
        [InlineData("yes", true)]
        [InlineData("no", false)]
        [InlineData("on", true)]
        [InlineData("off", false)]
        [InlineData("true", true)]
        [InlineData("FALSE", false)]
        [InlineData("maybe", true)]
        public void GetBoolAcceptsCommonSpellings(string raw, bool expected)
        {
            var path = Path.Combine(Path.GetTempPath(), Path.GetRandomFileName() + ".ini");
            File.WriteAllText(path, "[General]\nEnabled=" + raw + "\n");

            try
            {
                var config = new Configuration(path);
                config.Load();

                // "maybe" is invalid -> default (true here).
                Assert.Equal(expected, config.GetBool("General", "Enabled", true));
            }
            finally
            {
                File.Delete(path);
            }
        }

        [Fact]
        public void ReloadPreservesValuesWhenFileMissing()
        {
            var path = Path.Combine(Path.GetTempPath(), Path.GetRandomFileName() + ".ini");
            File.WriteAllText(path, "[General]\nEnabled=true\n");

            try
            {
                var config = new Configuration(path);
                config.Load();
                Assert.True(config.GetBool("General", "Enabled", false));

                File.Delete(path);
                config.Reload();
                Assert.True(config.GetBool("General", "Enabled", false));
            }
            finally
            {
                try { File.Delete(path); } catch { }
            }
        }

        [Fact]
        public void UnreadKeysReportsUnconsumedEntries()
        {
            var path = Path.Combine(Path.GetTempPath(), Path.GetRandomFileName() + ".ini");
            File.WriteAllText(path, "[General]\nEnabled=true\nTypoKey=1\n");

            try
            {
                var config = new Configuration(path);
                config.Load();
                Assert.True(config.GetBool("General", "Enabled", false));

                var unread = new System.Collections.Generic.List<string>(config.UnreadKeys());
                Assert.Single(unread);
                Assert.Equal("General/TypoKey", unread[0]);
            }
            finally
            {
                try { File.Delete(path); } catch { }
            }
        }
    }
}