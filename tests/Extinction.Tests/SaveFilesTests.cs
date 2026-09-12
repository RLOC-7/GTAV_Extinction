using Extinction.Core;
using Xunit;

namespace Extinction.Tests
{
    public class SaveFilesTests
    {
        private static string TempPath()
        {
            return System.IO.Path.Combine(
                System.IO.Path.GetTempPath(),
                "ext_save_test_" + System.Guid.NewGuid().ToString("N") + ".ini");
        }

        [Fact]
        public void WriteAtomicKeepsBackupOfPrevious()
        {
            string path = TempPath();
            try
            {
                SaveFiles.WriteAtomic(path, "v1");
                SaveFiles.WriteAtomic(path, "v2");
                Assert.Equal("v2", System.IO.File.ReadAllText(path));
                Assert.Equal("v1", System.IO.File.ReadAllText(path + ".bak"));
            }
            finally
            {
                try { System.IO.File.Delete(path); } catch { }
                try { System.IO.File.Delete(path + ".bak"); } catch { }
            }
        }

        [Fact]
        public void TryReadTextMissingIsFalse()
        {
            Assert.False(SaveFiles.TryReadText(TempPath(), out var text));
            Assert.Null(text);
        }

        [Theory]
        [InlineData("SaveVersion=1\n[A]\nx=1", 1)]
        [InlineData("saveversion=2", 2)]
        [InlineData("[A]\nx=1", -1)]
        [InlineData("SaveVersion=abc", -1)]
        [InlineData("", -1)]
        public void ReadVersion(string text, int expected)
        {
            Assert.Equal(expected, SaveFiles.ReadVersion(text));
        }

        [Theory]
        [InlineData("SaveVersion=1", true)]
        [InlineData("[A]\nx=1", true)]
        [InlineData("SaveVersion=99", false)]
        public void IsSupportedVersion(string text, bool expected)
        {
            Assert.Equal(expected, SaveFiles.IsSupportedVersion(text));
        }

        [Fact]
        public void BackupPathAppendsBak()
        {
            Assert.Equal("a.ini.bak", SaveFiles.BackupPath("a.ini"));
            Assert.Null(SaveFiles.BackupPath(null));
        }
    }
}
