using System;
using System.Collections.Generic;

namespace Extinction.Shelter
{
    /// <summary>
    /// Pure helpers for the shelter chest UI. Merging inventory rows with
    /// ped-owned weapons (which never live in the inventory dict) so both
    /// appear on the left panel. No game API; unit-testable.
    /// </summary>
    public static class ShelterPolicy
    {
        /// <summary>
        /// Merges plain inventory counts with owned weapon ammo. Weapon rows
        /// win over same-id inventory entries (ammo-accurate); result is
        /// sorted case-insensitively for a stable UI.
        /// </summary>
        public static List<KeyValuePair<string, int>> MergeWeaponRows(
            IReadOnlyDictionary<string, int> inventory,
            IReadOnlyDictionary<string, int> ownedWeapons)
        {
            var merged = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            if (inventory != null)
            {
                foreach (var kv in inventory)
                {
                    if (string.IsNullOrEmpty(kv.Key)) continue;
                    merged[kv.Key] = kv.Value;
                }
            }
            if (ownedWeapons != null)
            {
                foreach (var kv in ownedWeapons)
                {
                    if (string.IsNullOrEmpty(kv.Key)) continue;
                    merged[kv.Key] = kv.Value;
                }
            }
            var list = new List<KeyValuePair<string, int>>(merged);
            list.Sort((a, b) => string.Compare(a.Key, b.Key, StringComparison.OrdinalIgnoreCase));
            return list;
        }
    }
}
