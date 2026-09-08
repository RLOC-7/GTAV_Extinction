using Extinction.Core;

namespace Extinction.Zones
{
    public sealed class Zone
    {
        public string Name { get; }
        public WorldPosition Center { get; }
        public float Radius { get; }
        public ZoneThreat Threat { get; }
        public double ZombieDensity { get; }
        public double LootMultiplier { get; }
        public double HordeChance { get; }
        public double SurvivorChance { get; }

        public Zone(string name, WorldPosition center, float radius, ZoneThreat threat,
            double zombieDensity, double lootMultiplier, double hordeChance, double survivorChance)
        {
            Name = name;
            Center = center;
            Radius = radius;
            Threat = threat;
            ZombieDensity = zombieDensity;
            LootMultiplier = lootMultiplier;
            HordeChance = hordeChance;
            SurvivorChance = survivorChance;
        }

        public bool Contains(WorldPosition pos)
        {
            return Center.DistanceTo(pos) <= Radius;
        }
    }
}
