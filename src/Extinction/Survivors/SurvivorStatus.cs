using Extinction.Core;

namespace Extinction.Survivors
{
    public sealed class SurvivorStatus
    {
        public int Id { get; }

        public SurvivorType Type { get; }

        public SurvivorFaction Faction { get; set; }

        public WorldPosition Position { get; set; }

        public float Health { get; set; }

        public float MaxHealth { get; set; }

        public SurvivorState State { get; set; } = SurvivorState.Idle;

        public bool IsFollower { get; set; }

        public bool HoldPosition { get; set; }

        public bool AttackRequested { get; set; }

        public WorldPosition GuardPoint { get; set; }

        public WorldPosition LastKnownThreat { get; set; }

        public int TargetPedHandle { get; set; } = -1;

        public string ModelName { get; set; } = string.Empty;

        public string WeaponName { get; set; } = string.Empty;

        public long SpawnTimeMs { get; }

        public long LastUpdateMs { get; set; }

        public long LastDriveMs { get; set; }

        public long DeathTimeMs { get; set; }

        public SurvivorStatus(int id, SurvivorType type, SurvivorFaction faction, WorldPosition position, long spawnTimeMs)
        {
            Id = id;
            Type = type;
            Faction = faction;
            Position = position;
            GuardPoint = position;
            SpawnTimeMs = spawnTimeMs;
        }
    }
}
