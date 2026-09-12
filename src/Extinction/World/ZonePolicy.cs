using System.Collections.Generic;
using Extinction.Core;

namespace Extinction.Zones
{
    public static class ZonePolicy
    {
        public static Zone ResolveCurrentZone(WorldPosition playerPos, IReadOnlyList<Zone> zones)
        {
            if (zones == null || zones.Count == 0) return null;

            Zone best = null;
            float bestDist = float.MaxValue;

            foreach (var z in zones)
            {
                if (!z.Contains(playerPos)) continue;
                float dist = z.Center.DistanceTo(playerPos);
                if (best == null || z.Threat > best.Threat || (z.Threat == best.Threat && dist < bestDist))
                {
                    best = z;
                    bestDist = dist;
                }
            }

            return best;
        }

        public static bool IsSafePosition(WorldPosition pos, IReadOnlyList<Zone> zones)
        {
            if (zones == null) return false;
            foreach (var z in zones)
            {
                if (z.Threat == ZoneThreat.Safe && z.Contains(pos)) return true;
            }
            return false;
        }

        public static bool IsBlockedPosition(WorldPosition pos, IReadOnlyList<Zone> blocks)
        {
            if (blocks == null) return false;
            foreach (var z in blocks)
            {
                if (z.Contains(pos)) return true;
            }
            return false;
        }

        public static bool TryParseCenter(string raw, out WorldPosition pos)
        {
            pos = default;
            if (string.IsNullOrWhiteSpace(raw)) return false;
            var parts = raw.Split(new[] { ',', ';' }, System.StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length < 3) return false;
            if (!float.TryParse(parts[0].Trim(), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var x)) return false;
            if (!float.TryParse(parts[1].Trim(), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var y)) return false;
            if (!float.TryParse(parts[2].Trim(), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var z)) return false;
            pos = new WorldPosition(x, y, z);
            return true;
        }
    }
}
