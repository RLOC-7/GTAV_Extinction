namespace Extinction.Loot
{
    public static class InventoryLabels
    {
        public static string DisplayName(string id)
        {
            if (string.IsNullOrEmpty(id)) return "?";
            switch (id.ToUpperInvariant())
            {
                case "BANDAGE": return "Bandagem";
                case "ANTIBIOTIC": return "Antibiotico";
                case "CANNEDFOOD": return "Comida enlatada";
                case "WATERBOTTLE": return "Agua";
                case "MORPHINE": return "Morfina";
                case "MEDKIT": return "Kit medico";
                case "CLOTH": return "Tecido";
                case "SCRAP": return "Sucata";
                case "METAL": return "Metal";
                case "TENT": return "Tenda";
            }
            if (id.StartsWith("AMMO:", System.StringComparison.OrdinalIgnoreCase))
                return "Balas " + ShortWeapon(LootItem.AmmoWeaponName(id));
            if (id.StartsWith("WEAPON_", System.StringComparison.OrdinalIgnoreCase))
                return ShortWeapon(id);
            return id;
        }

        public static bool IsUsable(string id)
        {
            if (string.IsNullOrEmpty(id)) return false;
            switch (id.ToUpperInvariant())
            {
                case "BANDAGE":
                case "ANTIBIOTIC":
                case "CANNEDFOOD":
                case "WATERBOTTLE":
                case "MORPHINE":
                case "MEDKIT":
                    return true;
                default:
                    return false;
            }
        }

        private static string ShortWeapon(string weaponName)
        {
            return weaponName.StartsWith("WEAPON_", System.StringComparison.OrdinalIgnoreCase)
                ? weaponName.Substring(7)
                : weaponName;
        }
    }
}
