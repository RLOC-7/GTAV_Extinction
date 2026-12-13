using System;
using Extinction.Core;

namespace Extinction.World.Events
{
    /// <summary>
    /// Landing math behind the supply drop, moved verbatim from the
    /// scheduler: slope sampling, burial checks, target validation, flat
    /// search and fall probes. All game access flows through
    /// <see cref="IDropProbes"/>, so the whole set is unit-testable.
    /// </summary>
    public static class DropGround
    {
        public static float[] SlopeSamples(IDropProbes probes, float x, float y, float fallbackZ)
        {
            var samples = new float[8];
            for (int k = 0; k < 8; k++)
            {
                double a = k * Math.PI / 4.0;
                try { samples[k] = probes.GroundClamp(x + (float)Math.Cos(a) * 8f, y + (float)Math.Sin(a) * 8f, fallbackZ).Z; }
                catch { samples[k] = fallbackZ; }
            }
            return samples;
        }

        public static float SlopeSpread(float centerZ, float[] samples)
        {
            float spread = 0f;
            if (samples == null) return spread;
            foreach (var z in samples)
            {
                float dz = z - centerZ;
                if (dz < 0f) dz = -dz;
                if (dz > spread) spread = dz;
            }
            return spread;
        }

        /// <summary>
        /// True when a landing point sits inside rock: probing down from
        /// above finds real ground well above it. Unknown (no probe) is not
        /// punished — only a positive buried reading aborts.
        /// </summary>
        public static bool IsBuriedLanding(IDropProbes probes, float x, float y, float z)
        {
            try
            {
                var probe = probes.OutdoorGround(x, y, z + 50f) ?? probes.Ground(x, y, z + 50f);
                if (probe == null) return false;
                return probe.Value.Z > z + 1f;
            }
            catch { return false; }
        }

        /// <summary>
        /// Announce-time target sanity: genuinely probed ground, flat
        /// enough for crate/guards/Jeep, near the requested point and not
        /// underwater. A hillside target fails here instead of burying loot.
        /// </summary>
        public static bool IsValidDropTarget(IDropProbes probes, WorldPosition ground, WorldPosition req, float maxSlopeDz)
        {
            try
            {
                float dx = ground.X - req.X;
                float dy = ground.Y - req.Y;
                if (dx * dx + dy * dy > 60f * 60f) return false;
                if (ground.Z <= 1f || probes.IsWaterAt(ground)) return false;
                if (!AirdropPolicy.IsFlatEnough(ground.Z, SlopeSamples(probes, ground.X, ground.Y, ground.Z), maxSlopeDz)) return false;
                if (IsBuriedLanding(probes, ground.X, ground.Y, ground.Z)) return false;
                return true;
            }
            catch { return false; }
        }

        /// <summary>
        /// Flattest open landing near the fall point: the exact spot when
        /// flat, else a spiral search (10m..100m) for the first flat open
        /// ground, else the flattest candidate seen. Crates no longer settle
        /// on steep hillsides.
        /// </summary>
        public static WorldPosition FindFlatLanding(IDropProbes probes, Action<string, object[]> logInfo, Action<string, object[]> logWarn, float x, float y, float fallbackZ, float maxSlopeDz)
        {
            var first = probes.OpenLanding(x, y, fallbackZ);
            if (AirdropPolicy.IsFlatEnough(first.Z, SlopeSamples(probes, first.X, first.Y, fallbackZ), maxSlopeDz))
                return first;
            WorldPosition best = first;
            float bestSpread = SlopeSpread(first.Z, SlopeSamples(probes, first.X, first.Y, fallbackZ));
            for (float r = 10f; r <= 100f; r += 10f)
            {
                for (int k = 0; k < 8; k++)
                {
                    double a = k * Math.PI / 4.0;
                    float cx = x + (float)Math.Cos(a) * r;
                    float cy = y + (float)Math.Sin(a) * r;
                    float cdx = cx - x;
                    float cdy = cy - y;
                    if (cdx * cdx + cdy * cdy > 150f * 150f) continue;
                    WorldPosition c;
                    try { c = probes.OpenLanding(cx, cy, fallbackZ); }
                    catch { continue; }
                    var samples = SlopeSamples(probes, c.X, c.Y, fallbackZ);
                    if (AirdropPolicy.IsFlatEnough(c.Z, samples, maxSlopeDz))
                    {
                        logInfo("Event: drop landing adjusted to flat ground {0:F0}m away.", new object[] { Math.Sqrt(cdx * cdx + cdy * cdy) });
                        return c;
                    }
                    float spread = SlopeSpread(c.Z, samples);
                    if (spread < bestSpread) { bestSpread = spread; best = c; }
                }
            }
            logWarn("Event: no flat landing near fall point; using flattest (spread {0:F1}m).", new object[] { bestSpread });
            return best;
        }

        /// <summary>
        /// Validated ground probe: outdoor, else basic, else the fallback.
        /// Only a real probe counts as validated; a fallback must never
        /// guide physics (it tunnels) — only trigger landing validation.
        /// </summary>
        public static float ProbeFallGround(IDropProbes probes, float x, float y, float fallbackZ, out bool validated)
        {
            validated = false;
            try
            {
                var g = probes.OutdoorGround(x, y, fallbackZ) ?? probes.Ground(x, y, fallbackZ);
                if (g != null) { validated = true; return g.Value.Z; }
            }
            catch { }
            return fallbackZ;
        }
    }
}
