using GTA;

namespace Extinction.Core
{
    /// <summary>
    /// Pure weapon category rules. Melee weapons carry no ammo, so ammo
    /// grants, ammo loot and ammo crafting must never target them.
    /// No game API beyond the WeaponHash enum; unit-testable.
    /// </summary>
    public static class WeaponPolicy
    {
        public static bool IsMeleeWeapon(WeaponHash hash)
        {
            switch (hash)
            {
                case WeaponHash.Knife:
                case WeaponHash.Nightstick:
                case WeaponHash.Hammer:
                case WeaponHash.Bat:
                case WeaponHash.GolfClub:
                case WeaponHash.Crowbar:
                case WeaponHash.Bottle:
                case WeaponHash.Dagger:
                case WeaponHash.Hatchet:
                case WeaponHash.KnuckleDuster:
                case WeaponHash.Machete:
                case WeaponHash.Flashlight:
                case WeaponHash.SwitchBlade:
                case WeaponHash.BattleAxe:
                case WeaponHash.PoolCue:
                case WeaponHash.Wrench:
                case WeaponHash.StoneHatchet:
                    return true;
                default:
                    return false;
            }
        }
    }
}
