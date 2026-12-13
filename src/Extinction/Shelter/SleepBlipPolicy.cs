namespace Extinction.Shelter
{
    /// <summary>
    /// Pure rules for sleep warning blips (GTA-free so xUnit can cover it).
    /// Warn blips persist until the area is cleared or sleep succeeds.
    /// </summary>
    public static class SleepBlipPolicy
    {
        public static bool ShouldWarnBlip(bool enabled, int foes)
        {
            return enabled && foes > 0;
        }
    }
}
