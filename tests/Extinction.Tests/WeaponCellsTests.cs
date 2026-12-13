using System.Collections.Generic;
using Extinction.Loot;
using Xunit;

namespace Extinction.Tests
{
    public class WeaponCellsTests
    {
        [Fact]
        public void NullProbeGivesEmpty()
        {
            Assert.Empty(WeaponCells.Build(null));
        }

        [Fact]
        public void NoWeaponsGivesEmpty()
        {
            Assert.Empty(WeaponCells.Build(id => false));
        }

        [Fact]
        public void OwnedWeaponsListedWithLabelAndIcon()
        {
            var owned = new HashSet<string>(System.StringComparer.OrdinalIgnoreCase) { "WEAPON_PISTOL", "WEAPON_KNIFE" };
            var cells = WeaponCells.Build(id => owned.Contains(id));
            Assert.Equal(2, cells.Count);
            var pistol = cells.Find(c => c.Id == "WEAPON_PISTOL");
            Assert.NotNull(pistol);
            Assert.False(string.IsNullOrWhiteSpace(pistol.Label));
            Assert.NotEqual("WEAPON_PISTOL", pistol.Label);
            Assert.EndsWith("weapon_pistol.png", pistol.Icon);
            var knife = cells.Find(c => c.Id == "WEAPON_KNIFE");
            Assert.NotNull(knife);
        }

        [Fact]
        public void ThrowingProbeSkipped()
        {
            var cells = WeaponCells.Build(id => throw new System.InvalidOperationException("no game"));
            Assert.Empty(cells);
        }
    }
}
