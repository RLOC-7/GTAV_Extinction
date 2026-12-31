namespace Extinction.World.Events
{
    /// <summary>
    /// Live tuning for the shared hostile motorized behavior (blips, range
    /// cleanup and PedGroup). Defaults are all off so event tests that build
    /// tuning-less fakes keep the legacy behavior.
    /// </summary>
    public struct HostileMotorizedTuning
    {
        public bool BlipEnabled;
        public float DeleteRangeM;
        public int PedGroupMax;
    }
}
