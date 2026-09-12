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
        private const float MaxRooftopHeightDelta = 15.0f;

        /// <summary>
        /// Resolves a plausible ground point at the given longitude/latitude.
        /// Returns null when the ground cannot be probed or is implausible.
        /// </summary>
        public static WorldPosition? TryGetGround(float x, float y, float fallbackZ)
        {
            return TryGetOutdoorGround(x, y, fallbackZ, false);
        }

        /// <summary>
        /// Resolves an accessible outdoor ground point (rejecting rooftops and covered interiors).
        /// </summary>
        public static WorldPosition? TryGetOutdoorGround(float x, float y, float fallbackZ, bool requireOutdoorSky = true)
        {
            try
            {
                var z = GTA.World.GetGroundHeight(new Vector3(x, y, fallbackZ));
                if (z < MinPlausibleZ || Math.Abs(z - fallbackZ) > MaxGroundDelta)
                {
                    return null;
                }

                if (requireOutdoorSky)
                {
                    try
                    {
                        var origin = new Vector3(x, y, z + 0.5f);
                        var target = new Vector3(x, y, z + 40f);
                        var flags = IntersectFlags.Everything
                            & ~IntersectFlags.Vehicles
                            & ~IntersectFlags.Peds
                            & ~IntersectFlags.Ragdolls
                            & ~IntersectFlags.PedCapsules;
                        var ray = GTA.World.Raycast(origin, target, flags);
                        if (ray.DidHit)
                        {
                            return null;
                        }

                        Vector3 street = GTA.World.GetNextPositionOnStreet(origin);
                        if (street != Vector3.Zero && (z - street.Z) > MaxRooftopHeightDelta)
                        {
                            return null;
                        }
                    }
                    catch { }
                }

                return new WorldPosition(x, y, z);
            }
            catch (Exception)
            {
                return null;
            }
        }

        /// <summary>
        /// Best-effort ground clamp: returns the probed outdoor ground when valid,
        /// otherwise falls back to basic ground or supplied height.
        /// </summary>
        public static WorldPosition GroundClamp(float x, float y, float fallbackZ)
        {
            return TryGetOutdoorGround(x, y, fallbackZ, true) ?? TryGetGround(x, y, fallbackZ) ?? new WorldPosition(x, y, fallbackZ);
        }

        /// <summary>
        /// Open-sky landing point: the exact spot when it has clear sky,
        /// otherwise a spiral search (8 headings, 5m..40m) for the nearest
        /// open ground, else the plain clamp. Used by the airdrop so crates
        /// never land stuck inside buildings.
        /// </summary>
        public static WorldPosition TryGetOpenLanding(float x, float y, float fallbackZ)
        {
            try
            {
                var exact = TryGetOutdoorGround(x, y, fallbackZ, true);
                if (exact != null) return exact.Value;
                for (float r = 5f; r <= 40f; r += 5f)
                {
                    for (int k = 0; k < 8; k++)
                    {
                        double a = k * Math.PI / 4.0;
                        var c = TryGetOutdoorGround(
                            x + (float)Math.Cos(a) * r,
                            y + (float)Math.Sin(a) * r,
                            fallbackZ, true);
                        if (c != null) return c.Value;
                    }
                }
            }
            catch { }
            return GroundClamp(x, y, fallbackZ);
        }
    }
}