using System;
using Extinction.Core;
using GTA;
using GTA.Math;

namespace Extinction
{
    /// <summary>
    /// Shared world-probing helpers for the spawners. Kept in one place so the
    /// ambient and horde paths apply the same ground sanity rule instead of
    /// planting zombies underground or on top of nothing (Z=0).
    /// </summary>
    public static class WorldGeometry
    {
        private const float MinPlausibleZ = 1f;
        private const float MaxGroundDelta = 150f;

        /// <summary>
        /// Resolves a plausible ground point at the given longitude/latitude.
        /// Returns null when the ground cannot be probed or is implausible, so
        /// the caller can try another spot.
        /// </summary>
        public static WorldPosition? TryGetGround(float x, float y, float fallbackZ)
        {
            try
            {
                var z = GTA.World.GetGroundHeight(new Vector3(x, y, fallbackZ));
                if (z < MinPlausibleZ || Math.Abs(z - fallbackZ) > MaxGroundDelta)
                {
                    return null;
                }

                return new WorldPosition(x, y, z);
            }
            catch (Exception)
            {
                return null;
            }
        }

        /// <summary>
        /// Best-effort ground clamp: returns the probed ground when valid,
        /// otherwise falls back to the supplied height.
        /// </summary>
        public static WorldPosition GroundClamp(float x, float y, float fallbackZ)
        {
            return TryGetGround(x, y, fallbackZ) ?? new WorldPosition(x, y, fallbackZ);
        }
    }
}