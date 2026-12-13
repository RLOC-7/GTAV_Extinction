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

        [Fact]
        public void RotatesOversizedLogKeepingOneBackup()
        {
            var path = Path.Combine(Path.GetTempPath(), Path.GetRandomFileName() + ".log");
            string backup = path + ".old";
            try
            {
                // Just over the 5 MB cap.
                using (var fs = new FileStream(path, FileMode.Create, FileAccess.Write))
                {
                    fs.SetLength(Logger.MaxLogBytes + 1024);
                }
                using (var logger = new Logger(path, null, logToFile: true))
                {
                    logger.Info("fresh");
                }

                Assert.True(File.Exists(backup));
                Assert.True(new FileInfo(backup).Length > Logger.MaxLogBytes);
                Assert.True(new FileInfo(path).Length < Logger.MaxLogBytes);
                Assert.Contains("fresh", File.ReadAllText(path));
            }
            finally
            {
                try { File.Delete(path); } catch { }
                try { File.Delete(backup); } catch { }
            }
        }

        [Fact]
        public void KeepsSmallLogUntouched()
        {
            var path = Path.Combine(Path.GetTempPath(), Path.GetRandomFileName() + ".log");
            string backup = path + ".old";
            try
            {
                File.WriteAllText(path, "previous");
                using (var logger = new Logger(path, null, logToFile: true))
                {
                    logger.Info("more");
                }

                Assert.False(File.Exists(backup));
                Assert.Contains("previous", File.ReadAllText(path));
            }
            finally
            {
                try { File.Delete(path); } catch { }
                try { File.Delete(backup); } catch { }
            }
        }
    }
}