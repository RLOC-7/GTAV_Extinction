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
                case "MAP": return "Mapa";
                case "GPS": return "GPS";
                case "REPAIRKIT": return "Kit reparo";
                case "ALCOHOL": return "Alcool";
                case "BATTERY": return "Bateria";
                case "MATCHES": return "Fosforos";
                case "PLASTIC": return "Plastico";
                case "RAWMEAT": return "Carne crua";
                case "COOKEDMEAT": return "Carne cozida";
                case "VEHICLEPARTS": return "Pecas de veiculo";
                case "WEAPONSPARTS": return "Pecas de arma";
                case "WOOD": return "Madeira";
                case "MULTIVITAMIN": return "Multivitaminico";
                case "IVSTARTKIT": return "Kit de acesso venoso";
                case "IVSALINEBAG": return "Bolsa de soro IV";
                case "RAGS": return "Trapos";
                case "PLASTICEXPLOSIVE": return "Explosivo plastico";
                case "REMOTEDET": return "Detonador remoto";
                case "PIPEBOMB": return "Bomba caseira";
                case "TENT": return "Tenda";
                case "WORKBENCH": return "Bancada portatil";
                case "BUILD_WALL": return "Parede";
                case "BUILD_BARRICADE": return "Barricada";
                case "BUILD_STAIRS": return "Escada";
                case "BUILD_DOOR": return "Porta";
                case "BUILD_IRONGATE": return "Portao de ferro";
                case "BUILD_FENCE": return "Cerca de madeira";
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
                case "BUILD_FENCEGATE": return "Portao de cerca";
                case "BUILD_WIREFENCE": return "Cerca de arame";
                case "BUILD_WOODENBRIDGE": return "Ponte de madeira";
                case "BUILD_SANDYFENCE": return "Cerca";
                case "SAND": return "Areia";
                case "CEMENT": return "Cimento";
                case "STONE": return "Pedra";
                case "ELECTRONICS": return "Eletronicos";
                case "PARKMETER": return "Parquimetro";
                case "LOCKPICK": return "Gazua";
                case "NAILS": return "Pregos";
                case "BARBEDWIRE": return "Arame farpado";
            }
            if (id.StartsWith("AMMO:", System.StringComparison.OrdinalIgnoreCase))
                return "Balas " + ShortWeapon(LootItem.AmmoWeaponName(id));
            if (id.StartsWith("WEAPON_", System.StringComparison.OrdinalIgnoreCase))
                return ShortWeapon(id);
            return id;
        }

        /// <summary>Truncates a display name to fit a grid cell.</summary>
        public static string Short(string name, int max = 14)
        {
            if (string.IsNullOrEmpty(name)) return "?";
            if (max < 4) max = 4;
            return name.Length > max ? name.Substring(0, max - 1) + "..." : name;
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
                case "IVSALINEBAG":
                case "EMPTYBOTTLE":
                case "COOKEDMEAT":
                case "RAWMEAT":
                case "PIPEBOMB":
                case "MULTIVITAMIN":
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
