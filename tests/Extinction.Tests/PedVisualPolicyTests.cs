using Extinction.Core;
using Xunit;

namespace Extinction.Tests
{
    public class PedVisualPolicyTests
    {
        [Fact]
        public void FreemodeUsesComponent5ForBackpackAndComponent9ForVest()
        {
            var bag = PedVisualPolicy.ResolveBackpack(PlayerPedKind.Freemode, -1, -1, 0);
            Assert.True(bag.IsValid);
            Assert.Equal(5, bag.Component);
            Assert.Equal(1, bag.Drawable);

            var vest = PedVisualPolicy.ResolveVest(PlayerPedKind.Freemode, -1, -1, 0);
            Assert.True(vest.IsValid);
            Assert.Equal(9, vest.Component);
            Assert.Equal(1, vest.Drawable);
        }

        [Theory]
        [InlineData(PlayerPedKind.Michael)]
        [InlineData(PlayerPedKind.Franklin)]
        [InlineData(PlayerPedKind.Trevor)]
        [InlineData(PlayerPedKind.Other)]
        public void StoryModeUsesComponent9ForBagAndSkipsAutoVest(PlayerPedKind kind)
        {
            var bag = PedVisualPolicy.ResolveBackpack(kind, -1, -1, 0);
            Assert.True(bag.IsValid);
            Assert.Equal(9, bag.Component);
            Assert.Equal(1, bag.Drawable);

            var vest = PedVisualPolicy.ResolveVest(kind, -1, -1, 0);
            Assert.False(vest.IsValid);
        }

        [Fact]
        public void ExplicitOverridesWorkForBothBackpackAndVest()
        {
            var bag = PedVisualPolicy.ResolveBackpack(PlayerPedKind.Franklin, 5, 42, 3);
            Assert.Equal(5, bag.Component);
            Assert.Equal(42, bag.Drawable);
            Assert.Equal(3, bag.Texture);

            var vest = PedVisualPolicy.ResolveVest(PlayerPedKind.Michael, 8, 2, 1);
            Assert.True(vest.IsValid);
            Assert.Equal(8, vest.Component);
            Assert.Equal(2, vest.Drawable);
            Assert.Equal(1, vest.Texture);
        }
    }
}
