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
        Stealth = 5,
        Shooting = 6,
        Driving = 7,
        Flying = 8,
        LungCapacity = 9,
        Senses = 10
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

        public void Reset()
        {
            TotalXp = 0;
            Level = 1;
            XpIntoLevel = 0;
            FreePoints = 0;
            Skills.Clear();
            Achievements.Clear();
            DiscoveredZones.Clear();
            Kills = 0;
            Loots = 0;
            Crafts = 0;
            ZonesDiscovered = 0;
            Rescues = 0;
        }
    }
}
