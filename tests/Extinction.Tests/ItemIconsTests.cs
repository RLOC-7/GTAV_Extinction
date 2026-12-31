using Extinction.Loot;
using Xunit;

namespace Extinction.Tests
{
    public class ItemIconsTests
    {
        [Theory]
        [InlineData("BANDAGE", "bandage.png")]
        [InlineData("cannedfood", "cannedfood.png")]
        [InlineData("BUILD_WALL", "build_wall.png")]
        [InlineData("GOLD", "gold.png")]
        [InlineData("TENT", "tent.png")]
        public void ResolvesKnownIds(string id, string expected)
        {
            Assert.Equal(expected, ItemIcons.Resolve(id));
        }

        [Theory]
        [InlineData("AMMO:WEAPON_PISTOL", "ammo.png")]
        [InlineData("ammo:weapon_smg", "ammo.png")]
        [InlineData("BUILD_SANDBLOCK_5", "build_sandblock.png")]
        [InlineData("build_sandblock_1", "build_sandblock.png")]
        public void ResolvesPrefixRules(string id, string expected)
        {
            Assert.Equal(expected, ItemIcons.Resolve(id));
        }

        [Theory]
        [InlineData("WEAPON_KNIFE", "..\\..\\weapons\\weapon_knife.png")]
        [InlineData("weapon_pistol", "..\\..\\weapons\\weapon_pistol.png")]
        [InlineData("WEAPON_CARBINERIFLE_MK2", "..\\..\\weapons\\weapon_carbinerifle_mk2.png")]
        [InlineData("WEAPON_ASSAULTRIFLE_MK2", "..\\..\\weapons\\weapon_assaultriflemk2.png")]
        [InlineData("WEAPON_BULLPUPRIFLE_MK2", "..\\..\\weapons\\weapon_bullpupriflemk2.png")]
        [InlineData("WEAPON_COMBATMG_MK2", "..\\..\\weapons\\weapon_combatmgmk2.png")]
        [InlineData("WEAPON_HEAVYSNIPER_MK2", "..\\..\\weapons\\weapon_heavysnipermk2.png")]
        [InlineData("WEAPON_GADGET_PARACHUTE", "..\\..\\weapons\\gadget_parachute.png")]
        public void ResolvesPerWeaponIcon(string id, string expected)
        {
            Assert.Equal(expected, ItemIcons.Resolve(id));
        }

        [Theory]
        [InlineData("UNKNOWN_ITEM")]
        [InlineData("")]
        [InlineData(null)]
        public void FallsBackToNull(string id)
        {
            Assert.Null(ItemIcons.Resolve(id));
        }
    }
}
