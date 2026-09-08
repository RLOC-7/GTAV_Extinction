using Extinction.Core;

namespace Extinction.Survivors
{
    public sealed class SurvivorPerception
    {
        public bool HasThreat;

        public WorldPosition ThreatPosition;

        public float ThreatDistance;

        public bool CanSeeThreat;

        public bool HasLeader;

        public WorldPosition LeaderPosition;

        public float LeaderDistance;
    }
}
