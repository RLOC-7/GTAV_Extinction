namespace Extinction.Zombies
{
    /// <summary>
    /// Pure rules for zombie hunter blips (GTA-free so xUnit can cover it).
    /// Hunter blips are off by default: only hostile humans get map blips.
    /// </summary>
    public static class ZombieBlipPolicy
    {
        public static bool ShouldShowHunterBlip(bool enabled, bool hunting)
        {
            return enabled && hunting;
        }
    }
}
