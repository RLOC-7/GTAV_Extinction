namespace Extinction.Loot
{
    public sealed class WeaponLootPlan
    {
        public bool AddWeapon { get; }
        public bool Duplicate { get; }
        public int AmmoToStore { get; }

        internal WeaponLootPlan(bool addWeapon, bool duplicate, int ammoToStore)
        {
            AddWeapon = addWeapon;
            Duplicate = duplicate;
            AmmoToStore = ammoToStore;
        }
    }

    public static class WeaponLootPolicy
    {
        public static bool TryCreatePlan(
            bool alreadyOwned,
            bool melee,
            int weaponCount,
            int ammoCount,
            int ammoFound,
            int maxPerItem,
            double currentWeightKg,
            double capacityKg,
            out WeaponLootPlan plan)
        {
            plan = null;
            if (weaponCount < 0 || ammoCount < 0 || ammoFound < 0 || maxPerItem < 1
                || currentWeightKg < 0 || capacityKg <= 0)
                return false;

            if (alreadyOwned && melee)
            {
                plan = new WeaponLootPlan(false, true, 0);
                return true;
            }

            bool addWeapon = !alreadyOwned && weaponCount < maxPerItem;
            bool duplicate = alreadyOwned || !addWeapon;
            int ammoToStore = melee ? 0 : ammoFound;
            if (ammoToStore > maxPerItem - ammoCount) return false;

            double addedWeight = (addWeapon ? InventoryWeight.UnitKg("WEAPON_PISTOL") : 0.0)
                + ammoToStore * InventoryWeight.UnitKg("AMMO:WEAPON_PISTOL");
            if (currentWeightKg + addedWeight > capacityKg) return false;

            plan = new WeaponLootPlan(addWeapon, duplicate, ammoToStore);
            return true;
        }
    }
}
