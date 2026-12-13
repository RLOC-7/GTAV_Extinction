namespace Extinction.World.Events
{
    /// <summary>
    /// Live [Events] Hunters* knobs read per fire (clamped at load time by
    /// the production implementation, mirroring the legacy inline reads).
    /// </summary>
    public struct HuntersFireTuning
    {
        public float RingMin;
        public float RingMax;
        public int SquadMin;
        public int SquadMax;
        public long LifeMs;
    }

    /// <summary>Live [Events] Hunters* knobs read per update tick.</summary>
    public struct HuntersUpdateTuning
    {
        public float DissolveDistance;
        public float ArriveRadius;
        public long RetaskMs;
    }
}
