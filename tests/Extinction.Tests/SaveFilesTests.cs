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

        [Fact]
        public void WriteAtomicRefusesFutureVersion()
        {
            string path = TempPath();
            string sidecar = null;
            try
            {
                System.IO.File.WriteAllText(path, "SaveVersion=99\n[Data]\nx=1");
                SaveFiles.WriteAtomic(path, "SaveVersion=1\n[Data]\nx=2");
                // Future file untouched; ours parked in a sidecar.
                Assert.Equal("SaveVersion=99\n[Data]\nx=1", System.IO.File.ReadAllText(path));
                sidecar = path + ".refused-v99.ini";
                Assert.True(System.IO.File.Exists(sidecar));
                Assert.Equal("SaveVersion=1\n[Data]\nx=2", System.IO.File.ReadAllText(sidecar));
                Assert.False(SaveFiles.IsSupportedVersion(System.IO.File.ReadAllText(path)));
                Assert.True(SaveFiles.IsFutureVersionOnDisk(path));
            }
            finally
            {
                try { System.IO.File.Delete(path); } catch { }
                try { System.IO.File.Delete(path + ".bak"); } catch { }
                try { if (sidecar != null) System.IO.File.Delete(sidecar); } catch { }
            }
        }

        [Fact]
        public void WriteAtomicNormalPathUnaffected()
        {
            string path = TempPath();
            try
            {
                SaveFiles.WriteAtomic(path, "SaveVersion=1\n[Data]\nx=1");
                Assert.False(SaveFiles.IsFutureVersionOnDisk(path));
                Assert.Equal("SaveVersion=1\n[Data]\nx=1", System.IO.File.ReadAllText(path));
                Assert.False(System.IO.File.Exists(path + ".refused-v1.ini"));
            }
            finally
            {
                try { System.IO.File.Delete(path); } catch { }
                try { System.IO.File.Delete(path + ".bak"); } catch { }
            }
        }
    }
}
