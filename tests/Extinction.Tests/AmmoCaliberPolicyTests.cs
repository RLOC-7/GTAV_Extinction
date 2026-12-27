using Extinction.Core;
using Xunit;

namespace Extinction.Tests
{
    public class AmmoCaliberPolicyTests
    {
        [Theory]
        [InlineData("WEAPON_PISTOL", AmmoCaliberPolicy.Caliber9mm)]
        [InlineData("WEAPON_COMBATPISTOL", AmmoCaliberPolicy.Caliber9mm)]
        [InlineData("WEAPON_APPISTOL", AmmoCaliberPolicy.Caliber9mm)]
        [InlineData("WEAPON_SMG", AmmoCaliberPolicy.Caliber9mm)]
        [InlineData("WEAPON_MICROSMG", AmmoCaliberPolicy.Caliber9mm)]
        [InlineData("AMMO:WEAPON_PISTOL", AmmoCaliberPolicy.Caliber9mm)]
        [InlineData("AMMO:9MM", AmmoCaliberPolicy.Caliber9mm)]
        [InlineData("WEAPON_HEAVYPISTOL", AmmoCaliberPolicy.Caliber45Acp)]
        [InlineData("WEAPON_GUSENBERG", AmmoCaliberPolicy.Caliber45Acp)]
        [InlineData("WEAPON_PISTOL50", AmmoCaliberPolicy.Caliber50Cal)]
        [InlineData("WEAPON_REVOLVER", AmmoCaliberPolicy.Caliber50Cal)]
        [InlineData("WEAPON_CARBINERIFLE", AmmoCaliberPolicy.Caliber556)]
        [InlineData("WEAPON_SPECIALCARBINE", AmmoCaliberPolicy.Caliber556)]
        [InlineData("AMMO:WEAPON_CARBINERIFLE", AmmoCaliberPolicy.Caliber556)]
        [InlineData("WEAPON_ASSAULTRIFLE", AmmoCaliberPolicy.Caliber762)]
        [InlineData("WEAPON_COMBATMG", AmmoCaliberPolicy.Caliber762)]
        [InlineData("WEAPON_SHOTGUN", AmmoCaliberPolicy.Caliber12g)]
        [InlineData("WEAPON_PUMPSHOTGUN", AmmoCaliberPolicy.Caliber12g)]
        [InlineData("WEAPON_SAWNOFFSHOTGUN", AmmoCaliberPolicy.Caliber12g)]
        [InlineData("AMMO:WEAPON_PUMPSHOTGUN", AmmoCaliberPolicy.Caliber12g)]
        [InlineData("WEAPON_SNIPERRIFLE", AmmoCaliberPolicy.CaliberSniper)]
        [InlineData("WEAPON_HEAVYSNIPER", AmmoCaliberPolicy.CaliberSniper)]
        [InlineData("WEAPON_RPG", AmmoCaliberPolicy.CaliberHeavy)]
        [InlineData("WEAPON_MINIGUN", AmmoCaliberPolicy.CaliberHeavy)]
        public void ResolvesWeaponsAndLegacyAmmoToSharedCaliber(string input, string expected)
        {
            Assert.Equal(expected, AmmoCaliberPolicy.ResolveAmmoId(input));
        }

        [Fact]
        public void NormalizeAmmoIdLeavesNonAmmoItemsUntouched()
        {
            Assert.Equal("BANDAGE", AmmoCaliberPolicy.NormalizeAmmoId("BANDAGE"));
            Assert.Equal("WEAPON_PISTOL", AmmoCaliberPolicy.NormalizeAmmoId("WEAPON_PISTOL"));
            Assert.Equal(AmmoCaliberPolicy.Caliber9mm, AmmoCaliberPolicy.NormalizeAmmoId("AMMO:WEAPON_SMG"));
        }

        [Fact]
        public void MatchesCaliberSupportsCrossWeaponSharing()
        {
            Assert.True(AmmoCaliberPolicy.MatchesCaliber("AMMO:9MM", "WEAPON_PISTOL"));
            Assert.True(AmmoCaliberPolicy.MatchesCaliber("AMMO:9MM", "WEAPON_SMG"));
            Assert.True(AmmoCaliberPolicy.MatchesCaliber("AMMO:WEAPON_PISTOL", "WEAPON_COMBATPISTOL"));
            Assert.False(AmmoCaliberPolicy.MatchesCaliber("AMMO:9MM", "WEAPON_CARBINERIFLE"));
            Assert.False(AmmoCaliberPolicy.MatchesCaliber("AMMO:556", "WEAPON_ASSAULTRIFLE"));
            Assert.True(AmmoCaliberPolicy.MatchesCaliber("AMMO:12G", "WEAPON_SAWNOFFSHOTGUN"));
        }

        [Fact]
        public void DisplayNameReturnsFriendlyCaliberLabels()
        {
            Assert.Equal("Balas 9mm", AmmoCaliberPolicy.DisplayName("AMMO:9MM"));
            Assert.Equal("Balas 9mm", AmmoCaliberPolicy.DisplayName("AMMO:WEAPON_PISTOL"));
            Assert.Equal("Balas 5.56mm", AmmoCaliberPolicy.DisplayName("AMMO:556"));
            Assert.Equal("Balas 7.62mm", AmmoCaliberPolicy.DisplayName("AMMO:762"));
            Assert.Equal("Balas 12g", AmmoCaliberPolicy.DisplayName("AMMO:12G"));
            Assert.Equal("Balas .45 ACP", AmmoCaliberPolicy.DisplayName("AMMO:45ACP"));
            Assert.Equal("Balas .50", AmmoCaliberPolicy.DisplayName("AMMO:50CAL"));
            Assert.Equal("Balas Sniper", AmmoCaliberPolicy.DisplayName("AMMO:SNIPER"));
            Assert.Equal("Balas Pesada", AmmoCaliberPolicy.DisplayName("AMMO:HEAVY"));
        }
    }
}
