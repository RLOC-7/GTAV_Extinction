using GTA;

namespace Extinction.Zombies
{
    internal sealed class ZombieInstance
    {
        public ZombieInstance(ZombieEntity entity, ZombieAI ai, ZombieTypeConfig typeConfig)
        {
            Entity = entity;
            AI = ai;
            TypeConfig = typeConfig;
        }

        public ZombieEntity Entity { get; }

        public ZombieAI AI { get; }

        public ZombieTypeConfig TypeConfig { get; }

        public bool ClipSetApplied { get; set; }

        /// <summary>Currently hunted ped, resolved by the target scanner.</summary>
        public Ped Target { get; set; }

        /// <summary>AI state the movement clip set was last applied for.</summary>
        public ZombieState LastClipState { get; set; } = ZombieState.Idle;
    }
}
