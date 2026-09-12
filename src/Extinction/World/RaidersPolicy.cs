namespace Extinction.World
{
    /// <summary>
    /// Pure rules for the base-raiders event. No game API; unit-testable.
    /// </summary>
    public static class RaidersPolicy
    {
        /// <summary>Whether the raid force reached its target (2D distance).</summary>
        public static bool HasArrived(float dx, float dy, float radiusM)
        {
            if (radiusM <= 0) return false;
            return dx * dx + dy * dy <= radiusM * radiusM;
        }
    }
}
