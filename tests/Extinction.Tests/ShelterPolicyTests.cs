using System.Collections.Generic;
using Extinction.Shelter;
using Xunit;

namespace Extinction.Tests
{
    public class ShelterPolicyTests
    {
        [Fact]
        public void MergeWeaponRowsAppendsOwnedAndSorts()
        {
            var inv = new Dictionary<string, int>(System.StringComparer.OrdinalIgnoreCase)
            {
                { "BANDAGE", 3 },
                { "SCRAP", 5 }
            };
            var owned = new Dictionary<string, int>(System.StringComparer.OrdinalIgnoreCase)
            {
                { "WEAPON_PISTOL", 120 }
            };

            var rows = ShelterPolicy.MergeWeaponRows(inv, owned);

            Assert.Equal(3, rows.Count);
            Assert.Equal("BANDAGE", rows[0].Key);
            Assert.Equal("SCRAP", rows[1].Key);
            Assert.Equal("WEAPON_PISTOL", rows[2].Key);
            Assert.Equal(120, rows[2].Value);
        }

        [Fact]
        public void MergeWeaponRowsOwnedWinsOverInventoryDupe()
        {
            var inv = new Dictionary<string, int>(System.StringComparer.OrdinalIgnoreCase)
            {
                { "WEAPON_PISTOL", 10 }
            };
            var owned = new Dictionary<string, int>(System.StringComparer.OrdinalIgnoreCase)
            {
                { "weapon_pistol", 250 }
            };

            var rows = ShelterPolicy.MergeWeaponRows(inv, owned);

            Assert.Single(rows);
            Assert.Equal(250, rows[0].Value);
        }

        [Fact]
        public void MergeWeaponRowsHandlesNullsAndBlanks()
        {
            var rows = ShelterPolicy.MergeWeaponRows(null, null);

            Assert.Empty(rows);

            var withBlank = ShelterPolicy.MergeWeaponRows(
                new Dictionary<string, int> { { "", 1 } },
                new Dictionary<string, int> { { "WEAPON_KNIFE", 0 } });

            Assert.Single(withBlank);
            Assert.Equal("WEAPON_KNIFE", withBlank[0].Key);
        }
    }
}
