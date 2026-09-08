using Extinction.Core;

namespace Extinction.Loot
{
    public sealed class LootSpot
    {
        public string Name { get; }

        public WorldPosition Position { get; }

        public float Radius { get; }

        public string Table { get; }

        public long CooldownMs { get; }

        public LootSpot(string name, WorldPosition position, float radius, string table, long cooldownMs)
        {
            Name = name;
            Position = position;
            Radius = radius;
            Table = table;
            CooldownMs = cooldownMs;
        }
    }
}
