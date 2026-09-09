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
    }
}
