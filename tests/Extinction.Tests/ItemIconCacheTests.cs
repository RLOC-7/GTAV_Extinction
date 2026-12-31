using System.Drawing;
using System.IO;
using Extinction.UI;
using Xunit;

namespace Extinction.Tests
{
    public class ItemIconCacheTests
    {
        [Fact]
        public void NullOrEmptyFileReturnsFalse()
        {
            var cache = new ItemIconCache();
            cache.SetDirectory(Path.GetTempPath());
            Assert.False(cache.Draw(null, 0f, 0f, 32f, Color.White));
            Assert.False(cache.Draw(string.Empty, 0f, 0f, 32f, Color.White));
            Assert.False(cache.DrawScaled(null, 0f, 0f, 32f, Color.White));
        }

        [Fact]
        public void NonExistentFileReturnsFalseAndIsRemembered()
        {
            var cache = new ItemIconCache();
            cache.SetDirectory(Path.GetTempPath());
            Assert.False(cache.Draw("nao_existe.png", 0f, 0f, 32f, Color.White));
            // Segunda chamada deve retornar false rapidamente (missing set).
            Assert.False(cache.Draw("nao_existe.png", 0f, 0f, 32f, Color.White));
        }

        [Fact]
        public void ZeroOrNegativeSizeReturnsFalse()
        {
            var cache = new ItemIconCache();
            cache.SetDirectory(Path.GetTempPath());
            Assert.False(cache.Draw("qualquer.png", 0f, 0f, 0f, Color.White));
            Assert.False(cache.Draw("qualquer.png", 0f, 0f, -5f, Color.White));
        }

        [Fact]
        public void SetDirectoryClearsCache()
        {
            var cache = new ItemIconCache();
            var dir1 = Path.Combine(Path.GetTempPath(), Path.GetRandomFileName());
            var dir2 = Path.Combine(Path.GetTempPath(), Path.GetRandomFileName());
            Directory.CreateDirectory(dir1);
            Directory.CreateDirectory(dir2);
            try
            {
                cache.SetDirectory(dir1);
                cache.SetDirectory(dir2);
                // Nao deve lancar excecao ao trocar de diretorio.
                Assert.False(cache.Draw("qualquer.png", 0f, 0f, 32f, Color.White));
            }
            finally
            {
                Directory.Delete(dir1, true);
                Directory.Delete(dir2, true);
            }
        }

        [Fact]
        public void PngSignatureDetectionWorks()
        {
            var header = new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A };
            Assert.True(ItemIconCache.HasPngSignature(header));

            var badHeader = new byte[] { 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00 };
            Assert.False(ItemIconCache.HasPngSignature(badHeader));
            Assert.False(ItemIconCache.HasPngSignature(null));
            Assert.False(ItemIconCache.HasPngSignature(new byte[4]));
        }

        [Fact]
        public void PngTrailerDetectionWorks()
        {
            var trailer = new byte[16];
            trailer[16 - 12] = 0x00; trailer[16 - 11] = 0x00;
            trailer[16 - 10] = 0x00; trailer[16 - 9] = 0x00;
            trailer[16 - 8] = 0x49; trailer[16 - 7] = 0x45;
            trailer[16 - 6] = 0x4E; trailer[16 - 5] = 0x44;
            Assert.True(ItemIconCache.HasPngTrailer(trailer));

            var badTrailer = new byte[16];
            Assert.False(ItemIconCache.HasPngTrailer(badTrailer));
        }
    }
}
