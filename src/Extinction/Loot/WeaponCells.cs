using System;
using System.Collections.Generic;

namespace Extinction.Loot
{
    /// <summary>One owned weapon row for the backpack weapons tab.</summary>
    public sealed class WeaponCell
    {
        public string Id;
        public string Label;
        public string Icon;
    }

    /// <summary>
    /// Builds the weapons-tab rows from an ownership probe (the ped owns
    /// weapons; the counter inventory does not track them). Extra melee/
    /// utility guns beyond the curated loot pool are included so found
    /// weapons show up too. Pure; the caller supplies HAS_PED_GOT_WEAPON.
    /// </summary>
    public static class WeaponCells
    {
        private static readonly string[] ExtraWeapons = new[]
        {
            "WEAPON_KNIFE",
            "WEAPON_FLASHLIGHT",
            "WEAPON_MOLOTOV",
            "WEAPON_FLARE",
        };

        public static List<WeaponCell> Build(Func<string, bool> owns)
        {
            var cells = new List<WeaponCell>();
            if (owns == null) return cells;
            foreach (var id in BonusWeaponPolicy.AllowedWeapons)
            {
                AddIfOwned(cells, owns, id);
            }
            foreach (var id in ExtraWeapons)
            {
                AddIfOwned(cells, owns, id);
            }
            return cells;
        }

        private static void AddIfOwned(List<WeaponCell> cells, Func<string, bool> owns, string id)
        {
            try
            {
                if (!owns(id)) return;
                cells.Add(new WeaponCell
                {
                    Id = id,
                    Label = InventoryLabels.DisplayName(id),
                    Icon = ItemIcons.Resolve(id)
                });
            }
            catch { }
        }
    }
}
