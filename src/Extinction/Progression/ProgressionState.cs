using System;
using System.Collections.Generic;

namespace Extinction.Progression
{
    public enum SkillId
    {
        Combat = 0,
        Survival = 1,
        Scavenging = 2,
        Medical = 3,
        Engineering = 4,
        Stealth = 5
    }

    public sealed class ProgressionState
    {
        public int TotalXp;
        public int Level = 1;
        public int XpIntoLevel;
        public int FreePoints;
        public Dictionary<string, int> Skills = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        public Dictionary<string, long> Achievements = new Dictionary<string, long>(StringComparer.OrdinalIgnoreCase);
        public HashSet<string> DiscoveredZones = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        public int Kills;
        public int Loots;
        public int Crafts;
        public int ZonesDiscovered;
        public int Rescues;
    }
}
