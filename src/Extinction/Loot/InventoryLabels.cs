using System;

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
                case "SUPPRESSOR": return "Silenciador";
                case "BACKPACK": return "Mochila";
                case "DIRTYWATER": return "Agua suja";
                case "CHLORINE": return "Cloro";
                case "GOLD": return "Ouro";
                case "VEST": return "Colete";
                case "SALINEBAG": return "Soro fisiologico";
                case "IRONTABLETS": return "Sulfato ferroso";
                case "CLOTH": return "Tecido";
                case "SCRAP": return "Sucata";
                case "METAL": return "Metal";
                case "ROPE": return "Corda";
                case "CANVAS": return "Lona";
                case "CARBONFIBER": return "Fibra de carbono";
                case "DUCTTAPE": return "Fita adesiva";
                case "EMPTYBOTTLE": return "Garrafa vazia";
                case "PLANK": return "Tabua";
                case "TENT": return "Tenda";
                case "WORKBENCH": return "Bancada portatil";
                case "BUILD_WALL": return "Parede";
                case "BUILD_BARRICADE": return "Barricada";
                case "BUILD_STAIRS": return "Escada";
                case "BUILD_DOOR": return "Porta";
                case "BUILD_IRONGATE": return "Portao de ferro";
                case "BUILD_FENCE": return "Cerca";
                case "BUILD_IRONGRILLE": return "Grade de ferro";
                case "BUILD_WEAPONCRATE": return "Caixa de armas";
                case "BUILD_CAMPFIRE": return "Fogueira";
                case "BUILD_WOODENBARRICADE": return "Barricada de madeira";
                case "BUILD_WOODENDOOR": return "Porta de madeira";
                case "BUILD_SANDBLOCK_1": return "Bloco de areia 1";
                case "BUILD_SANDBLOCK_2": return "Bloco de areia 2";
                case "BUILD_SANDBLOCK_3": return "Bloco de areia 3";
                case "BUILD_SANDBLOCK_4": return "Bloco de areia 4";
                case "BUILD_SANDBLOCK_5": return "Bloco de areia 5";
                case "SAND": return "Areia";
                case "CEMENT": return "Cimento";
                case "STONE": return "Pedra";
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
            if (id.StartsWith("BUILD_", StringComparison.OrdinalIgnoreCase)) return true;
            switch (id.ToUpperInvariant())
            {
                case "BANDAGE":
                case "ANTIBIOTIC":
                case "CANNEDFOOD":
                case "WATERBOTTLE":
                case "MORPHINE":
                case "MEDKIT":
                case "SUPPRESSOR":
                case "BACKPACK":
                case "DIRTYWATER":
                case "VEST":
                case "SALINEBAG":
                case "IRONTABLETS":
                case "TENT":
                case "WORKBENCH":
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
