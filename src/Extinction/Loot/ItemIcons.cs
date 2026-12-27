using System;
using System.Collections.Generic;

namespace Extinction.Loot
{
    /// <summary>
    /// Maps inventory item ids to HUD icon file names (assets/hud/items/).
    /// Returns null when there is no icon (text fallback). Pure; unit-tested.
    /// </summary>
    public static class ItemIcons
    {
        private static readonly Dictionary<string, string> WeaponFileOverrides = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            { "ASSAULTRIFLE_MK2", "weapon_assaultriflemk2.png" },
            { "BULLPUPRIFLE_MK2", "weapon_bullpupriflemk2.png" },
            { "COMBATMG_MK2", "weapon_combatmgmk2.png" },
            { "HEAVYSNIPER_MK2", "weapon_heavysnipermk2.png" },
            { "GADGET_PARACHUTE", "gadget_parachute.png" },
        };

        private static readonly Dictionary<string, string> Map = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            { "BANDAGE", "bandage.png" },
            { "ANTIBIOTIC", "antibiotic.png" },
            { "CANNEDFOOD", "cannedfood.png" },
            { "WATERBOTTLE", "waterbottle.png" },
            { "MORPHINE", "morphine.png" },
            { "MEDKIT", "medkit.png" },
            { "SUPPRESSOR", "suppressor.png" },
            { "BACKPACK", "backpack.png" },
            { "DIRTYWATER", "dirtywater.png" },
            { "CHLORINE", "chlorine.png" },
            { "GOLD", "gold.png" },
            { "VEST", "vest.png" },
            { "SALINEBAG", "salinebag.png" },
            { "IRONTABLETS", "irontablets.png" },
            { "CLOTH", "cloth.png" },
            { "SCRAP", "scrap.png" },
            { "METAL", "metal.png" },
            { "ROPE", "rope.png" },
            { "CANVAS", "canvas.png" },
            { "CARBONFIBER", "carbonfiber.png" },
            { "DUCTTAPE", "ducttape.png" },
            { "EMPTYBOTTLE", "emptybottle.png" },
            { "PLANK", "plank.png" },
            { "MAP", "map.png" },
            { "GPS", "gps.png" },
            { "REPAIRKIT", "repairkit.png" },
            { "ALCOHOL", "alcohol.png" },
            { "BATTERY", "battery.png" },
            { "MATCHES", "matches.png" },
            { "PLASTIC", "plastic.png" },
            { "RAWMEAT", "rawmeat.png" },
            { "COOKEDMEAT", "cookedmeat.png" },
            { "VEHICLEPARTS", "vehicleparts.png" },
            { "WEAPONSPARTS", "weaponsparts.png" },
            { "WOOD", "wood.png" },
            { "MULTIVITAMIN", "multivitamin.png" },
            { "IVSTARTKIT", "ivstartkit.png" },
            { "IVSALINEBAG", "ivsalinebag.png" },
            { "RAGS", "rags.png" },
            { "PLASTICEXPLOSIVE", "plasticexplosive.png" },
            { "REMOTEDET", "remotedet.png" },
            { "PIPEBOMB", "pipebomb.png" },
            { "TENT", "tent.png" },
            { "WORKBENCH", "workbench.png" },
            { "BUILD_WALL", "build_wall.png" },
            { "BUILD_BARRICADE", "build_barricade.png" },
            { "BUILD_STAIRS", "build_stairs.png" },
            { "BUILD_DOOR", "build_door.png" },
            { "BUILD_IRONGATE", "build_irongate.png" },
            { "BUILD_FENCE", "build_fence.png" },
            { "BUILD_IRONGRILLE", "build_irongrille.png" },
            { "BUILD_WEAPONCRATE", "build_weaponcrate.png" },
            { "BUILD_CAMPFIRE", "build_campfire.png" },
            { "BUILD_WOODENBARRICADE", "build_woodenbarricade.png" },
            { "BUILD_WOODENDOOR", "build_woodendoor.png" },
            { "SAND", "sand.png" },
            { "CEMENT", "cement.png" },
            { "STONE", "stone.png" },
            { "JERRYCAN", "..\\..\\weapons\\weapon_petrolcan.png" },
            { "EMPTYJERRYCAN", "..\\..\\weapons\\weapon_petrolcan.png" },
        };

        /// <summary>
        /// Icon file name for the item id, or null for text fallback.
        /// Weapon ids resolve to the per-weapon PNG under assets/weapons
        /// (relative to the hud/items base dir); missing files fall back
        /// to text via the icon cache, so unknown guns stay safe.
        /// </summary>
        public static string Resolve(string id)
        {
            if (string.IsNullOrEmpty(id)) return null;
            if (id.StartsWith("AMMO:", StringComparison.OrdinalIgnoreCase)) return "ammo.png";
            if (id.StartsWith("WEAPON_", StringComparison.OrdinalIgnoreCase))
            {
                string slug = id.Substring(7).Trim().ToLowerInvariant();
                if (string.IsNullOrEmpty(slug)) return "weapon.png";
                string weaponFile = WeaponFileOverrides.TryGetValue(slug, out var overrideFile)
                    ? overrideFile
                    : "weapon_" + slug + ".png";
                return "..\\..\\weapons\\" + weaponFile;
            }
            if (id.StartsWith("BUILD_SANDBLOCK_", StringComparison.OrdinalIgnoreCase)) return "build_sandblock.png";
            return Map.TryGetValue(id, out var mappedFile) ? mappedFile : null;
        }
    }
}
