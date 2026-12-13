using Extinction.Core;

namespace Extinction.Zombies
{
    public struct ZombieSnapshot
    {
        public int Id;
        public string Type;
        public bool IsDead;
        public long SpawnTimeMs;
        public WorldPosition Position;
        /// <summary>Dead with no revive scheduled (the only death that pays XP).</summary>
        public bool FinalDeath;
        /// <summary>Debug-spawned: excluded from kill XP by policy.</summary>
        public bool IsDebugSpawn;
    }
}
