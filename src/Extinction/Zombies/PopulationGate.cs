using System;

namespace Extinction.Zombies
{
    /// <summary>
    /// Pure decision helper for the effective ambient spawn ceiling. The
    /// director's desired population wins when it is positive; otherwise the
    /// hard global cap applies so ambient spawning never dies because a
    /// director reports 0 or is absent.
    /// </summary>
    public static class PopulationGate
    {
        /// <summary>
        /// Resolves the effective spawn ceiling given the director's desired
        /// population and the configured global cap.
        /// </summary>
        public static int ResolveCeiling(int directorDesired, int maxGlobal)
        {
            if (directorDesired <= 0)
            {
                return maxGlobal;
            }

            return Math.Min(directorDesired, maxGlobal);
        }
    }
}