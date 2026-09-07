using System.IO;
using Extinction.Core;
using Xunit;

namespace Extinction.Tests
{
    public class LoggerTests
    {
        [Fact]
        public void WritesFormattedLineToFile()
        {
            var path = Path.Combine(Path.GetTempPath(), Path.GetRandomFileName() + ".log");
            try
            {
                using (var logger = new Logger(path, null, logToFile: true))
                {
                    logger.Info("Hello {0}", "world");
                }

                var content = File.ReadAllText(path);
                Assert.Contains("[INFO]", content);
                Assert.Contains("Hello world", content);
            }
            finally
            {
                File.Delete(path);
            }
        }

        [Fact]
        public void FiltersMessagesBelowMinLevel()
        {
            var path = Path.Combine(Path.GetTempPath(), Path.GetRandomFileName() + ".log");
            try
            {
                using (var logger = new Logger(path, null, logToFile: true))
                {
                    logger.MinLevel = LogLevel.Warning;
                    logger.Debug("not-visible");
                    logger.Warning("visible");
                }

                var content = File.ReadAllText(path);
                Assert.DoesNotContain("not-visible", content);
                Assert.Contains("visible", content);
            }
            finally
            {
                File.Delete(path);
            }
        }

        [Fact]
        public void NoFileIsWrittenWhenFileLoggingDisabled()
        {
            var path = Path.Combine(Path.GetTempPath(), Path.GetRandomFileName() + ".log");
            using (var logger = new Logger(path, null, logToFile: false))
            {
                logger.Info("message");
            }

            Assert.False(File.Exists(path));
        }

        [Fact]
        public void ForwardsToConsoleWriter()
        {
            var received = string.Empty;
            using (var logger = new Logger(null, line => received = line, logToFile: false))
            {
                logger.Info("console message");
            }

            Assert.Contains("console message", received);
        }
    }
}