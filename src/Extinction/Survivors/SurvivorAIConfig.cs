namespace Extinction.Survivors
{
    public sealed class SurvivorAIConfig
    {
        public float FollowRange = 6f;

        public float GuardRange = 3f;

        /// <summary>Distance (meters) that counts as reaching a patrol waypoint.</summary>
        public float PatrolArriveRadius = 3f;

        public float AttackRange = 2.2f;

        public float LoseThreatDistance = 40f;

        public float FleeHealthFraction = 0.25f;

        public long AttackCooldownMs = 1600;

        public float WalkSpeed = 1.4f;

        public float RunSpeed = 4.5f;
    }
}
