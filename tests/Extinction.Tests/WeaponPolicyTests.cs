using Extinction.Core;
using GTA;
using Xunit;

namespace Extinction.Tests
{
    public class WeaponPolicyTests
    {
        [Theory]
        [InlineData(WeaponHash.Knife)]
        [InlineData(WeaponHash.Nightstick)]
        [InlineData(WeaponHash.Hammer)]
        [InlineData(WeaponHash.Bat)]
        [InlineData(WeaponHash.GolfClub)]
        [InlineData(WeaponHash.Crowbar)]
        [InlineData(WeaponHash.Bottle)]
        [InlineData(WeaponHash.Dagger)]
        [InlineData(WeaponHash.Hatchet)]
        [InlineData(WeaponHash.KnuckleDuster)]
        [InlineData(WeaponHash.Machete)]
        [InlineData(WeaponHash.Flashlight)]
        [InlineData(WeaponHash.SwitchBlade)]
        [InlineData(WeaponHash.BattleAxe)]
        [InlineData(WeaponHash.PoolCue)]
        [InlineData(WeaponHash.Wrench)]
        [InlineData(WeaponHash.StoneHatchet)]
        public void MeleeWeaponsHaveNoAmmo(WeaponHash hash)
        {
            Assert.True(WeaponPolicy.IsMeleeWeapon(hash));
        }

        [Theory]
        [InlineData(WeaponHash.Pistol)]
        [InlineData(WeaponHash.CombatPistol)]
        [InlineData(WeaponHash.SMG)]
        [InlineData(WeaponHash.AssaultRifle)]
        [InlineData(WeaponHash.CarbineRifle)]
        [InlineData(WeaponHash.CombatMG)]
        [InlineData(WeaponHash.PumpShotgun)]
        [InlineData(WeaponHash.SniperRifle)]
        [InlineData(WeaponHash.RPG)]
        [InlineData(WeaponHash.Grenade)]
        [InlineData(WeaponHash.Molotov)]
        [InlineData(WeaponHash.Minigun)]
        [InlineData(WeaponHash.Unarmed)]
        public void RangedAndThrowableWeaponsTakeAmmo(WeaponHash hash)
        {
            Assert.False(WeaponPolicy.IsMeleeWeapon(hash));
        }

        [Theory]
        [InlineData(WeaponHash.Pistol)]
        [InlineData(WeaponHash.SMG)]
        [InlineData(WeaponHash.CarbineRifle)]
        [InlineData(WeaponHash.AssaultRifle)]
        [InlineData(WeaponHash.PumpShotgun)]
        [InlineData(WeaponHash.SawnOffShotgun)]
        [InlineData(WeaponHash.AssaultShotgun)]
        [InlineData(WeaponHash.CombatShotgun)]
        [InlineData(WeaponHash.SniperRifle)]
        [InlineData(WeaponHash.Minigun)]
        public void FirearmsCarryAmmo(WeaponHash hash)
        {
            Assert.True(WeaponPolicy.IsAmmoBearingWeapon(hash));
        }

        [Theory]
        [InlineData(WeaponHash.Unarmed)]
        [InlineData(WeaponHash.Knife)]
        [InlineData(WeaponHash.Bat)]
        [InlineData(WeaponHash.PetrolCan)]
        [InlineData(WeaponHash.FireExtinguisher)]
        [InlineData(WeaponHash.Molotov)]
        [InlineData(WeaponHash.Grenade)]
        [InlineData(WeaponHash.StickyBomb)]
        [InlineData(WeaponHash.PipeBomb)]
        [InlineData(WeaponHash.Flare)]
        [InlineData(WeaponHash.SmokeGrenade)]
        [InlineData(WeaponHash.BZGas)]
        [InlineData(WeaponHash.ProximityMine)]
        [InlineData(WeaponHash.Snowball)]
        [InlineData(WeaponHash.Ball)]
        [InlineData(WeaponHash.Parachute)]
        public void NonFirearmsDoNotCarryAmmo(WeaponHash hash)
        {
            Assert.False(WeaponPolicy.IsAmmoBearingWeapon(hash));
        }
    }
}
