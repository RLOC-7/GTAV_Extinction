using Extinction.Core;
using Extinction.Noise;
using Extinction.Zombies;

namespace Extinction.World.Events.Adapters
{
    internal sealed class OutbreakSpawnAdapter : IOutbreakSpawns
    {
        private readonly EventManager _manager;

        public OutbreakSpawnAdapter(EventManager manager) { _manager = manager; }

        public bool HasZombies => _manager.Zombies() != null;

        public int Headroom
        {
            get
            {
                var zombies = _manager.Zombies();
                if (zombies == null) return 0;
                return zombies.MaxGlobal - zombies.ZombieCount - zombies.QueuedSpawnCount;
            }
        }

        public ZombieType PickThreatType() => _manager.Zombies().PickThreatType();

        public bool QueueSpawn(ZombieType type, WorldPosition position)
        {
            return _manager.Zombies().QueueSpawn(type, position, isHordeMember: false);
        }

        public void Scream(WorldPosition position, float radius)
        {
            _manager.Noise()?.Emit(NoiseType.Scream, position, radius);
        }
    }
}
