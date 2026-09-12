using Extinction.Survival;
using Xunit;

namespace Extinction.Tests
{
    public class PlayerAnimsTests
    {
        [Theory]
        [InlineData("Eat", true)]
        [InlineData("Drink", true)]
        [InlineData("Heal", false)]
        [InlineData("Wave", false)]
        [InlineData("LootCorpse", false)]
        [InlineData("LootCrate", false)]
        [InlineData("Repair", true)]
        [InlineData("Build", true)]
        public void CatalogHasAction(string action, bool upperBody)
        {
            Assert.True(PlayerAnims.Catalog.TryGetValue(action, out var clip));
            Assert.False(string.IsNullOrEmpty(clip.Dict));
            Assert.False(string.IsNullOrEmpty(clip.Name));
            Assert.Equal(upperBody, clip.UpperBody);
        }

        [Fact]
        public void ReferenceDictsAreWellFormed()
        {
            Assert.True(PlayerAnims.Catalog["LootCorpse"].Dict == "pickup_object");
            Assert.True(PlayerAnims.Catalog["Repair"].Dict == "mp_intro_seq@");
            Assert.True(PlayerAnims.Catalog["Drink"].Name == "loop_bottle");
        }

        [Fact]
        public void RobberyActionExists()
        {
            Assert.True(PlayerAnims.Catalog.TryGetValue("Robbery", out var clip));
            Assert.Equal("oddjobs@shop_robbery@rob_till", clip.Dict);
            Assert.True(clip.UpperBody);
        }

        [Fact]
        public void UnknownActionIsFalse()
        {
            Assert.False(PlayerAnims.Catalog.ContainsKey("Dance"));
        }

        [Fact]
        public void EnabledDefaultsTrue()
        {
            Assert.True(PlayerAnims.Enabled(null));
            Assert.True(PlayerAnims.Enabled(new Core.Configuration()));
        }
    }
}
