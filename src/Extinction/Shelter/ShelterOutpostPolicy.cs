using System;
using System.Collections.Generic;
using System.Globalization;
using Extinction.Core;
using Extinction.Zones;

namespace Extinction.Shelter
{
    public sealed class ForeignBuildableData
    {
        public string BuildId;
        public WorldPosition Pos;
        public float Heading;
        public bool Locked = true;
    }

    public sealed class ForeignShelterData
    {
        public bool HasShelter;
        public int Level = 1;
        public WorldPosition Pos;
        public bool HasWorkbench;
        public WorldPosition WorkbenchPos;
        public readonly List<ForeignBuildableData> Buildables = new List<ForeignBuildableData>();
        public readonly List<WorldPosition> Outposts = new List<WorldPosition>();
    }

    /// <summary>
    /// Pure rules for per-character shelter outposts ("postos avançados"):
    /// unlock level, capacity scaling by main shelter level, spacing, safezone
    /// checks across main base + outposts, build-anchor selection, 100-slot
    /// outpost storage rules, and foreign-base layout parsing.
    /// No GTA runtime calls; fully unit-testable.
    /// </summary>
    public static class ShelterOutpostPolicy
    {
        public const int OutpostUnlockLevel = 3;
        public const float MinOutpostSpacingMeters = 35f;
        public const float OutpostRadiusRatio = 0.7f;
        public const float MinOutpostRadius = 10f;
        public const int OutpostStorageMaxSlots = 100;
        public const int OutpostStorageItemCap = 100;
        public const int OutpostStorageAmmoCap = 9999;

        public static int OutpostSlotCapForItem(string itemId)
        {
            if (string.IsNullOrEmpty(itemId)) return OutpostStorageItemCap;
            if (itemId.StartsWith("AMMO:", StringComparison.OrdinalIgnoreCase)
                || itemId.StartsWith("WEAPON_", StringComparison.OrdinalIgnoreCase))
            {
                return OutpostStorageAmmoCap;
            }
            return OutpostStorageItemCap;
        }

        public static bool CanAcceptOutpostSlot(IReadOnlyDictionary<string, int> storage, string itemId, int maxSlots = OutpostStorageMaxSlots)
        {
            if (storage == null || string.IsNullOrEmpty(itemId) || maxSlots <= 0) return false;
            if (storage.ContainsKey(itemId)) return true;
            return storage.Count < maxSlots;
        }

        public static ForeignShelterData ParseForeignShelterData(string migratedText)
        {
            var data = new ForeignShelterData();
            if (string.IsNullOrWhiteSpace(migratedText)) return data;

            string[] lines = migratedText.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
            string section = string.Empty;
            var values = new Dictionary<string, Dictionary<string, string>>(StringComparer.OrdinalIgnoreCase);

            foreach (var rawLine in lines)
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
                if (!values.TryGetValue(section, out var sec))
                {
                    sec = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                    values[section] = sec;
                }
                sec[line.Substring(0, eq).Trim()] = line.Substring(eq + 1).Trim();
            }

            if (values.TryGetValue("Shelter", out var shelter))
            {
                if (shelter.TryGetValue("HasShelter", out var has) && bool.TryParse(has, out var h)) data.HasShelter = h;
                if (shelter.TryGetValue("Level", out var lvl) && int.TryParse(lvl, out var l)) data.Level = Math.Max(1, l);
                if (data.HasShelter && shelter.TryGetValue("Pos", out var posRaw) && ZonePolicy.TryParseCenter(posRaw, out var p))
                    data.Pos = p;
                else
                    data.HasShelter = false;

                if (shelter.TryGetValue("HasWorkbench", out var hasBench) && bool.TryParse(hasBench, out var hb) && hb
                    && shelter.TryGetValue("WorkbenchPos", out var benchRaw) && ZonePolicy.TryParseCenter(benchRaw, out var bp))
                {
                    data.HasWorkbench = true;
                    data.WorkbenchPos = bp;
                }
            }

            foreach (var entry in values)
            {
                if (entry.Key.StartsWith("Buildable.", StringComparison.OrdinalIgnoreCase))
                {
                    var sec = entry.Value;
                    if (!sec.TryGetValue("Id", out var id) || string.IsNullOrEmpty(id)) continue;
                    if (!sec.TryGetValue("Pos", out var posRaw) || !ZonePolicy.TryParseCenter(posRaw, out var pos)) continue;
                    float heading = 0f;
                    if (sec.TryGetValue("Heading", out var hRaw))
                        float.TryParse(hRaw, NumberStyles.Float, CultureInfo.InvariantCulture, out heading);
                    bool locked = true;
                    if (sec.TryGetValue("Locked", out var lRaw)) bool.TryParse(lRaw, out locked);
                    data.Buildables.Add(new ForeignBuildableData
                    {
                        BuildId = id,
                        Pos = pos,
                        Heading = heading,
                        Locked = locked
                    });
                }
                else if (data.HasShelter && entry.Key.StartsWith("Outpost.", StringComparison.OrdinalIgnoreCase))
                {
                    if (data.Outposts.Count >= MaxOutpostsForLevel(data.Level)) continue;
                    if (entry.Value.TryGetValue("Pos", out var opPosRaw) && ZonePolicy.TryParseCenter(opPosRaw, out var opPos))
                        data.Outposts.Add(opPos);
                }
            }

            return data;
        }

        /// <summary>
        /// Returns how many outposts a character can maintain at the given
        /// main shelter level (0 below Lv 3, 1 at Lv 3, 2 at Lv 4).
        /// </summary>
        public static int MaxOutpostsForLevel(int shelterLevel)
        {
            if (shelterLevel < OutpostUnlockLevel) return 0;
            if (shelterLevel == OutpostUnlockLevel) return 1;
            return 2;
        }

        public static bool CanCreateOutpost(bool hasMainShelter, int shelterLevel, int currentOutpostCount)
        {
            if (!hasMainShelter || currentOutpostCount < 0) return false;
            return currentOutpostCount < MaxOutpostsForLevel(shelterLevel);
        }

        public static float OutpostRadius(float mainBaseRadius)
        {
            if (mainBaseRadius <= 0f) return 0f;
            return Math.Max(MinOutpostRadius, mainBaseRadius * OutpostRadiusRatio);
        }

        public static bool IsFarEnoughFromExisting(
            WorldPosition candidate,
            bool hasMainShelter,
            WorldPosition mainPos,
            IReadOnlyList<WorldPosition> outpostPositions,
            float minSpacing = MinOutpostSpacingMeters)
        {
            if (minSpacing <= 0f) return true;
            if (hasMainShelter && candidate.DistanceTo(mainPos) < minSpacing) return false;
            if (outpostPositions != null)
            {
                for (int i = 0; i < outpostPositions.Count; i++)
                {
                    if (candidate.DistanceTo(outpostPositions[i]) < minSpacing) return false;
                }
            }
            return true;
        }

        public static bool IsInsideAnySafezone(
            WorldPosition pos,
            bool hasMainShelter,
            WorldPosition mainPos,
            float mainRadius,
            IReadOnlyList<WorldPosition> outpostPositions,
            float outpostRadius)
        {
            if (!hasMainShelter) return false;
            if (SafeZonePolicy.IsInTentRadius(mainPos, true, pos, mainRadius)) return true;
            if (outpostPositions != null && outpostRadius > 0f)
            {
                for (int i = 0; i < outpostPositions.Count; i++)
                {
                    if (SafeZonePolicy.IsInTentRadius(outpostPositions[i], true, pos, outpostRadius))
                        return true;
                }
            }
            return false;
        }

        public static WorldPosition NearestAnchor(
            WorldPosition target,
            WorldPosition mainPos,
            IReadOnlyList<WorldPosition> outpostPositions)
        {
            WorldPosition best = mainPos;
            float bestDist = target.DistanceTo(mainPos);
            if (outpostPositions != null)
            {
                for (int i = 0; i < outpostPositions.Count; i++)
                {
                    float d = target.DistanceTo(outpostPositions[i]);
                    if (d < bestDist)
                    {
                        bestDist = d;
                        best = outpostPositions[i];
                    }
                }
            }
            return best;
        }

        public static int FindNearestOutpostIndex(
            WorldPosition pos,
            IReadOnlyList<WorldPosition> outpostPositions,
            float maxDist)
        {
            if (outpostPositions == null || maxDist <= 0f) return -1;
            int best = -1;
            float bestDist = maxDist;
            for (int i = 0; i < outpostPositions.Count; i++)
            {
                float d = pos.DistanceTo(outpostPositions[i]);
                if (d < bestDist)
                {
                    bestDist = d;
                    best = i;
                }
            }
            return best;
        }

        public static string UpgradeUnlockMessage(int newLevel)
        {
            if (newLevel == OutpostUnlockLevel)
                return "Posto avancado desbloqueado (max 1)! Use uma Tenda.";
            if (newLevel > OutpostUnlockLevel)
                return $"Posto avancado expandido (max {MaxOutpostsForLevel(newLevel)})!";
            return string.Empty;
        }
    }
}
