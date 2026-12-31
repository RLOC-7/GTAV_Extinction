using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace Extinction.Survival
{
    public sealed class SurvivalSaveData
    {
        public double Hunger = 100.0;
        public double Thirst = 100.0;
        public double Fatigue = 0.0;
        public double Blood = 100.0;
        public int BleedStacks;
        public InfectionStage InfectionStage = InfectionStage.None;
        public bool IsImmune;
        public int BackpackBonus;
        public int Armor = -1;
        public long InfectionStageLeftMs;
        public float SpawnX;
        public float SpawnY;
        public float SpawnZ;
        public bool HasSpawn;
        public Dictionary<string, int> Items = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        public Dictionary<string, int> Arsenal = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        public Dictionary<string, WeaponLoadoutSaveData> WeaponLoadouts = new Dictionary<string, WeaponLoadoutSaveData>(StringComparer.OrdinalIgnoreCase);
        public Dictionary<string, string> Equipment = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        public Dictionary<int, string> QuickSlots = new Dictionary<int, string>();
    }

    public sealed class WeaponLoadoutSaveData
    {
        public int TintIndex = -1;
        public List<uint> Components = new List<uint>();
        public double Durability = Core.WeaponDurabilityPolicy.DefaultDurability;
    }

    public static class SurvivalSave
    {
        public static string Serialize(SurvivalStats stats, IReadOnlyDictionary<string, int> items, int backpackBonus = 0, float spawnX = 0, float spawnY = 0, float spawnZ = 0, bool hasSpawn = false, IReadOnlyDictionary<string, int> arsenal = null, long infectionLeftMs = -1, IReadOnlyDictionary<string, string> equipment = null, IReadOnlyDictionary<int, string> quickSlots = null, IReadOnlyDictionary<string, WeaponLoadoutSaveData> weaponLoadouts = null, int armor = -1)
        {
            var sb = new StringBuilder();
            sb.AppendLine("SaveVersion=" + Core.SaveFiles.SaveVersion);
            sb.AppendLine("[Survival]");
            sb.AppendLine("Hunger=" + Round1(stats.Hunger).ToString(CultureInfo.InvariantCulture));
            sb.AppendLine("Thirst=" + Round1(stats.Thirst).ToString(CultureInfo.InvariantCulture));
            sb.AppendLine("Fatigue=" + Round1(stats.Fatigue).ToString(CultureInfo.InvariantCulture));
            sb.AppendLine("Blood=" + Round1(stats.Blood).ToString(CultureInfo.InvariantCulture));
            sb.AppendLine("BleedStacks=" + Math.Max(0, stats.BleedStacks));
            sb.AppendLine("InfectionStage=" + stats.InfectionStage);
            sb.AppendLine("IsImmune=" + (stats.IsImmune ? "true" : "false"));
            sb.AppendLine("BackpackBonus=" + Math.Max(0, Math.Min(200, backpackBonus)));
            if (armor >= 0) sb.AppendLine("Armor=" + Math.Max(0, Math.Min(100, armor)).ToString(CultureInfo.InvariantCulture));
            if (infectionLeftMs >= 0) sb.AppendLine("InfectionLeftMs=" + Math.Max(0, infectionLeftMs));
            if (hasSpawn)
            {
                sb.AppendLine("[Spawn]");
                sb.AppendLine("X=" + spawnX.ToString(CultureInfo.InvariantCulture));
                sb.AppendLine("Y=" + spawnY.ToString(CultureInfo.InvariantCulture));
                sb.AppendLine("Z=" + spawnZ.ToString(CultureInfo.InvariantCulture));
            }
            sb.AppendLine("[Inventory]");
            if (items != null)
            {
                foreach (var kv in items)
                {
                    if (string.IsNullOrEmpty(kv.Key) || kv.Value <= 0) continue;
                    sb.AppendLine(kv.Key + "=" + kv.Value);
                }
            }
            if (arsenal != null && arsenal.Count > 0)
            {
                sb.AppendLine("[Arsenal]");
                foreach (var kv in arsenal)
                {
                    if (string.IsNullOrEmpty(kv.Key) || kv.Value < 0) continue;
                    sb.AppendLine(kv.Key + "=" + kv.Value);
                }
            }
            if (weaponLoadouts != null && weaponLoadouts.Count > 0)
            {
                sb.AppendLine("[WeaponLoadouts]");
                foreach (var kv in weaponLoadouts)
                {
                    if (string.IsNullOrEmpty(kv.Key) || !kv.Key.StartsWith("WEAPON_", StringComparison.OrdinalIgnoreCase) || kv.Value == null) continue;
                    sb.Append(kv.Key.ToUpperInvariant()).Append('=')
                        .Append(kv.Value.TintIndex.ToString(CultureInfo.InvariantCulture)).Append('|');
                    var written = new HashSet<uint>();
                    bool first = true;
                    foreach (uint component in kv.Value.Components)
                    {
                        if (component == 0 || !written.Add(component)) continue;
                        if (!first) sb.Append(',');
                        sb.Append(component.ToString(CultureInfo.InvariantCulture));
                        first = false;
                    }
                    sb.Append('|');
                    sb.Append(kv.Value.Durability.ToString(CultureInfo.InvariantCulture));
                    sb.AppendLine();
                }
            }
            if (equipment != null && equipment.Count > 0)
            {
                sb.AppendLine("[Equipment]");
                foreach (var kv in equipment)
                {
                    if (string.IsNullOrEmpty(kv.Key) || string.IsNullOrEmpty(kv.Value)) continue;
                    sb.AppendLine(kv.Key + "=" + kv.Value);
                }
            }
            if (quickSlots != null && quickSlots.Count > 0)
            {
                sb.AppendLine("[QuickSlots]");
                foreach (var kv in quickSlots)
                {
                    if (kv.Key < 0 || kv.Key >= Loot.QuickSlotBar.SlotCount || string.IsNullOrWhiteSpace(kv.Value)) continue;
                    sb.AppendLine(kv.Key.ToString(CultureInfo.InvariantCulture) + "=" + kv.Value);
                }
            }
            return sb.ToString();
        }

        public static bool TryParse(string text, SurvivalSaveData data)
        {
            if (string.IsNullOrEmpty(text) || data == null) return false;
            bool recognized = false;
            string section = string.Empty;
            foreach (var rawLine in text.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries))
            {
                var line = rawLine.Trim();
                if (line.Length == 0 || line.StartsWith("#") || line.StartsWith(";")) continue;
                if (line.StartsWith("[") && line.EndsWith("]"))
                {
                    section = line.Substring(1, line.Length - 2).Trim();
                    continue;
                }
                int eq = line.IndexOf('=');
                if (eq <= 0) continue;
                var key = line.Substring(0, eq).Trim();
                var value = line.Substring(eq + 1).Trim();
                if (section.Equals("Survival", StringComparison.OrdinalIgnoreCase))
                {
                    if (TryReadDouble(key, "Hunger", value, v => data.Hunger = v)) recognized = true;
                    else if (TryReadDouble(key, "Thirst", value, v => data.Thirst = v)) recognized = true;
                    else if (TryReadDouble(key, "Fatigue", value, v => data.Fatigue = v)) recognized = true;
                    else if (TryReadDouble(key, "Blood", value, v => data.Blood = v)) recognized = true;
                    else if (TryReadInt(key, "BleedStacks", value, v => data.BleedStacks = v)) recognized = true;
                    else if (key.Equals("InfectionStage", StringComparison.OrdinalIgnoreCase)
                        && Enum.TryParse<InfectionStage>(value, true, out var stage))
                    {
                        data.InfectionStage = stage;
                        recognized = true;
                    }
                    else if (key.Equals("IsImmune", StringComparison.OrdinalIgnoreCase)
                        && bool.TryParse(value, out var immune))
                    {
                        data.IsImmune = immune;
                        recognized = true;
                    }
                    else if (key.Equals("BackpackBonus", StringComparison.OrdinalIgnoreCase)
                        && int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out var bonus))
                    {
                        data.BackpackBonus = Math.Max(0, Math.Min(200, bonus));
                        recognized = true;
                    }
                    else if (key.Equals("Armor", StringComparison.OrdinalIgnoreCase)
                        && int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out var armor))
                    {
                        data.Armor = Math.Max(0, Math.Min(100, armor));
                        recognized = true;
                    }
                    else if (key.Equals("InfectionLeftMs", StringComparison.OrdinalIgnoreCase)
                        && long.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out var left))
                    {
                        data.InfectionStageLeftMs = Math.Max(0, left);
                        recognized = true;
                    }
                }
                else if (section.Equals("Spawn", StringComparison.OrdinalIgnoreCase))
                {
                    bool coord = TryReadCoord(key, "X", value, v => data.SpawnX = v)
                        || TryReadCoord(key, "Y", value, v => data.SpawnY = v)
                        || TryReadCoord(key, "Z", value, v => data.SpawnZ = v);
                    if (coord)
                    {
                        data.HasSpawn = true;
                        recognized = true;
                    }
                }
                else if (section.Equals("Inventory", StringComparison.OrdinalIgnoreCase))
                {
                    if (int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out var count) && count > 0)
                    {
                        int maxCount = key.StartsWith("AMMO:", StringComparison.OrdinalIgnoreCase) ? 9999 : 999;
                        data.Items[key] = Math.Min(maxCount, count);
                        recognized = true;
                    }
                }
                else if (section.Equals("Arsenal", StringComparison.OrdinalIgnoreCase))
                {
                    if (int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out var ammo) && ammo >= 0)
                    {
                        string normalizedWeapon = key.StartsWith("WEAPON_", StringComparison.OrdinalIgnoreCase)
                            ? key.ToUpperInvariant()
                            : string.Empty;
                        if (!string.IsNullOrEmpty(normalizedWeapon))
                        {
                            data.Arsenal[normalizedWeapon] = Math.Min(9999, ammo);
                            recognized = true;
                        }
                    }
                }
                else if (section.Equals("WeaponLoadouts", StringComparison.OrdinalIgnoreCase))
                {
                    if (key.StartsWith("WEAPON_", StringComparison.OrdinalIgnoreCase))
                    {
                        var parts = value.Split('|');
                        if (parts.Length >= 2
                            && int.TryParse(parts[0], NumberStyles.Integer, CultureInfo.InvariantCulture, out var tintIndex)
                            && tintIndex >= -1)
                        {
                            var loadout = new WeaponLoadoutSaveData { TintIndex = tintIndex };
                            var seen = new HashSet<uint>();
                            foreach (var rawComponent in parts[1].Split(','))
                            {
                                if (loadout.Components.Count >= 256) break;
                                if (uint.TryParse(rawComponent, NumberStyles.Integer, CultureInfo.InvariantCulture, out var component)
                                    && component != 0 && seen.Add(component))
                                    loadout.Components.Add(component);
                            }
                            // Durability is optional (3rd field) for backward compatibility with older saves.
                            if (parts.Length >= 3
                                && double.TryParse(parts[2], NumberStyles.Float, CultureInfo.InvariantCulture, out var durability)
                                && durability >= 0.0 && durability <= 100.0)
                            {
                                loadout.Durability = durability;
                            }
                            data.WeaponLoadouts[key.ToUpperInvariant()] = loadout;
                            recognized = true;
                        }
                    }
                }
                else if (section.Equals("Equipment", StringComparison.OrdinalIgnoreCase))
                {
                    if (!string.IsNullOrEmpty(key) && !string.IsNullOrEmpty(value))
                    {
                        data.Equipment[key] = value;
                        recognized = true;
                    }
                }
                else if (section.Equals("QuickSlots", StringComparison.OrdinalIgnoreCase))
                {
                    if (int.TryParse(key, NumberStyles.Integer, CultureInfo.InvariantCulture, out var slot)
                        && slot >= 0 && slot < Loot.QuickSlotBar.SlotCount
                        && !string.IsNullOrWhiteSpace(value))
                    {
                        data.QuickSlots[slot] = value;
                        recognized = true;
                    }
                }
            }
            return recognized;
        }

        private static bool TryReadCoord(string key, string expected, string value, Action<float> set)
        {
            if (!key.Equals(expected, StringComparison.OrdinalIgnoreCase)) return false;
            if (!float.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out var v)) return false;
            set(v);
            return true;
        }

        private static double Round1(double v)
        {
            return Math.Round(Math.Max(0, Math.Min(100, v)), 1);
        }

        private static bool TryReadDouble(string key, string expected, string value, Action<double> set)
        {
            if (!key.Equals(expected, StringComparison.OrdinalIgnoreCase)) return false;
            if (!double.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out var v)) return false;
            set(Math.Max(0, Math.Min(100, v)));
            return true;
        }

        private static bool TryReadInt(string key, string expected, string value, Action<int> set)
        {
            if (!key.Equals(expected, StringComparison.OrdinalIgnoreCase)) return false;
            if (!int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out var v)) return false;
            set(Math.Max(0, Math.Min(99, v)));
            return true;
        }
    }
}
