using Extinction.Core;

namespace Extinction.Zombies
{
    public struct ZombieSpawnRequest
    {
        public ZombieSpawnRequest(ZombieTypeConfig config, WorldPosition position, bool isHordeMember, int hordeId)
        {
            Config = config;
            Position = position;
            IsHordeMember = isHordeMember;
            HordeId = hordeId;
        }

        public ZombieTypeConfig Config { get; }

        public WorldPosition Position { get; }

        public bool IsHordeMember { get; }

        public int HordeId { get; }
    }
}
