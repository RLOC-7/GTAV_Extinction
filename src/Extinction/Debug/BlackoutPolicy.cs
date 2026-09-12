namespace Extinction.Debug
{
    public static class BlackoutPolicy
    {
        /// <summary>
        /// Maps the blackout toggle to SET_ARTIFICIAL_LIGHTS_STATE.
        /// Per R* docs (old name _SET_BLACKOUT): true turns OFF all
        /// artificial lights (city dark), false turns them back on.
        /// </summary>
        public static bool ToNativeState(bool blackoutOn)
        {
            return blackoutOn;
        }

        /// <summary>
        /// Maps the blackout toggle to SET_ARTIFICIAL_VEHICLE_LIGHTS_STATE.
        /// Per docs it lets vehicles ignore an active blackout, so during
        /// blackout vehicles are exempt (false) and headlights/sirens work
        /// normally; with blackout off they follow the global state (true).
        /// </summary>
        public static bool ToVehicleState(bool blackoutOn)
        {
            return !blackoutOn;
        }
    }
}
