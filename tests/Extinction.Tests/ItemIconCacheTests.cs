using Extinction.UI;
using Xunit;

namespace Extinction.Tests
{
    public class ItemIconCacheTests
    {
        [Fact]
        public void ValidPngSignature()
        {
            Assert.True(ItemIconCache.HasPngSignature(new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 0x00 }));
        }

        [Theory]
        [InlineData(new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x00 })]
        [InlineData(new byte[] { 0xFF, 0xD8, 0xFF, 0xE0, 0x00, 0x10, 0x4A, 0x46 })]
        [InlineData(new byte[] { 0x00 })]
        public void InvalidSignature(byte[] header)
        {
            Assert.False(ItemIconCache.HasPngSignature(header));
        }

        [Fact]
        public void NullSignatureIsFalse()
        {
            Assert.False(ItemIconCache.HasPngSignature(null));
        }
    }
}
