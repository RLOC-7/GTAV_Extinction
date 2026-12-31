namespace Extinction.Noise
{
    /// <summary>
    /// Tuning for the noise system. Populated from the <c>[Noise]</c>
    /// configuration section and consumed by <see cref="NoiseManager"/>.
    /// </summary>
    public sealed class NoiseConfig
    {
        /// <summary>Master switch for emitting and hearing noises.</summary>
        public bool Enabled = true;

        /// <summary>How far a gunshot carries (meters).</summary>
        public float GunshotRadius = 90f;

        /// <summary>How far a suppressed gunshot carries (meters).</summary>
        public float SilencerRadius = 15f;

        /// <summary>Minimum milliseconds between two emitted gunshot noises.</summary>
        public long GunshotCooldownMs = 150;

        /// <summary>How far running footsteps carry (meters).</summary>
        public float FootstepRadius = 25f;

        /// <summary>Minimum milliseconds between two footstep noises.</summary>
        public long FootstepCooldownMs = 1000;

        /// <summary>How far a moving engine carries (meters).</summary>
        public float VehicleRadius = 45f;

        /// <summary>Minimum milliseconds between two vehicle noises.</summary>
        public long VehicleCooldownMs = 1000;

        /// <summary>How far engine idle carries (meters).</summary>
        public float VehicleIdleRadius = 20f;

        /// <summary>Minimum milliseconds between two idle engine noises.</summary>
        public long VehicleIdleCooldownMs = 2000;

        /// <summary>How far engine acceleration carries (meters).</summary>
        public float VehicleAccelRadius = 60f;

        /// <summary>Minimum milliseconds between two acceleration noises.</summary>
        public long VehicleAccelCooldownMs = 1500;

        /// <summary>How far high-speed engine noise carries (meters).</summary>
        public float VehicleSpeedRadius = 80f;

        /// <summary>Minimum milliseconds between two high-speed noises.</summary>
        public long VehicleSpeedCooldownMs = 1000;

        /// <summary>How far horn honk carries (meters).</summary>
        public float VehicleHonkRadius = 50f;

        /// <summary>Minimum milliseconds between two horn noises.</summary>
        public long VehicleHonkCooldownMs = 3000;

        /// <summary>How far a crash/collision carries (meters).</summary>
        public float VehicleCrashRadius = 100f;

        /// <summary>Minimum milliseconds between two crash noises.</summary>
        public long VehicleCrashCooldownMs = 5000;

        /// <summary>Max distance at which a zombie can pick up a noise.</summary>
        public float HearingDistance = 80f;

        /// <summary>How long a noise event stays hearable (milliseconds).</summary>
        public long EventLifetimeMs = 4000;

        /// <summary>How far a burning player flare carries (meters).</summary>
        public float FlareRadius = 60f;

        /// <summary>How long a player flare keeps burning (milliseconds).</summary>
        public long FlareLifetimeMs = 30000;

        /// <summary>Re-emit cadence while a flare burns (must stay under EventLifetimeMs).</summary>
        public long FlareRefreshMs = 3000;

        /// <summary>Estimated throw distance ahead of the player (meters).</summary>
        public float FlareThrowDistance = 20f;
    }
}