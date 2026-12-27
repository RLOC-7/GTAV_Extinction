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
        /// <summary>
        /// Apenas armas de fogo possuem munição AMMO:* no inventário.
        /// Exclui corpos a corpos, arremessáveis, PetroCan (galão de gasolina)
        /// e itens sem munição, evitando entradas AMMO:WEAPON_PETROLCAN e
        /// scans desperdiçados de munição que nunca é usada.
        /// </summary>
        public static bool IsAmmoBearingWeapon(WeaponHash hash)
        {
            if (hash == WeaponHash.Unarmed || IsMeleeWeapon(hash)) return false;
            switch (hash)
            {
                case WeaponHash.PetrolCan:
                case WeaponHash.FireExtinguisher:
                case WeaponHash.Molotov:
                case WeaponHash.Grenade:
                case WeaponHash.StickyBomb:
                case WeaponHash.PipeBomb:
                case WeaponHash.Flare:
                case WeaponHash.SmokeGrenade:
                case WeaponHash.BZGas:
                case WeaponHash.ProximityMine:
                case WeaponHash.Snowball:
                case WeaponHash.Ball:
                case WeaponHash.Parachute:
                    return false;
                default:
                    return true;
            }
        }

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
