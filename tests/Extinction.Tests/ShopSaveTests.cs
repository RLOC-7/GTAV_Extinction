using Extinction.World;
using Xunit;

namespace Extinction.Tests
{
    public class ShopSaveTests
    {
        [Fact]
        public void RoundTripPreservesUnlocked()
        {
            string text = ShopSave.Format(new[] { "AmmuVespucci", "Shop24Strawberry" });

            Assert.True(ShopSave.TryParse(text, out var unlocked));
            Assert.Equal(2, unlocked.Count);
            Assert.Contains("AmmuVespucci", unlocked);
            Assert.Contains("Shop24Strawberry", unlocked);
        }

        [Fact]
        public void EmptyOrMissingYieldsNothing()
        {
            Assert.False(ShopSave.TryParse(null, out var none));
            Assert.Empty(none);
            Assert.False(ShopSave.TryParse("SaveVersion=1\r\n[System]\r\nX=1\r\n", out var other));
            Assert.Empty(other);
            Assert.True(ShopSave.TryParse("SaveVersion=1\r\n[ShopsUnlocked]\r\nunlocked=\r\n", out var blank));
            Assert.Empty(blank);
        }
    }
}
