namespace Extinction.World.Events
{
    /// <summary>Live [Events] Convoy* knobs read per update tick.</summary>
    public struct ConvoyUpdateTuning
    {
        public float DetectM;
        public float RevealM;
        public long RetaskMs;
        public float WaypointRadius;
        public float EscapeRadius;
    }
}
