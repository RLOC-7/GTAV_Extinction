using Extinction.Core;

namespace Extinction.World
{
    /// <summary>
    /// Pure airdrop rules: distance gates, flyby plane-crossing, expiry
    /// and fixed-location selection. No GTA types; unit-testable.
    /// </summary>
    public static class AirdropPolicy
    {
        /// <summary>True when the aircraft is close enough to prepare the drop.</summary>
        public static bool ShouldPrepare(float dist2D, float triggerDistance)
        {
            return triggerDistance > 0f && dist2D <= triggerDistance;
        }

        /// <summary>True when the aircraft is overhead and the crate must release.</summary>
        public static bool ShouldRelease(float dist2D, float releaseRadius)
        {
            return releaseRadius > 0f && dist2D <= releaseRadius;
        }

        /// <summary>
        /// Along-track distance of pos relative to target on fly direction
        /// (negative = before target, positive = past target).
        /// </summary>
        public static float AlongTrack(float targetX, float targetY, float posX, float posY, float dirX, float dirY)
        {
            return ((posX - targetX) * dirX) + ((posY - targetY) * dirY);
        }

        /// <summary>
        /// True when the aircraft crossed the target plane between ticks.
        /// Backstop for ShouldRelease when a 1s tick jumps over a small
        /// release radius at 60m/s.
        /// </summary>
        public static bool HasPassedTarget(float prevAlong, float currAlong)
        {
            return prevAlong < 0f && currAlong >= 0f;
        }

        /// <summary>True when the crate blip may be shown (player close).</summary>
        public static bool BlipVisible(float distToCrate, float blipRadius)
        {
            return blipRadius > 0f && distToCrate <= blipRadius;
        }

        /// <summary>
        /// True while another crate-release attempt is worthwhile: attempts
        /// remain and the retry window since the first trigger is open.
        /// Streaming often succeeds seconds later (player driving into the
        /// area), so a single-shot abort wastes the whole flyby.
        /// </summary>
        public static bool ShouldRetryRelease(int attempts, int maxAttempts, long nowMs, long triggerMs, long windowMs)
        {
            if (maxAttempts <= 0 || windowMs <= 0) return false;
            if (attempts < 0) attempts = 0;
            if (attempts >= maxAttempts) return false;
            if (triggerMs <= 0) return true;
            return GameClock.ElapsedMs(nowMs, triggerMs) < windowMs;
        }

        /// <summary>True when the next retry attempt is due (spacing gate).</summary>
        public static bool RetryDue(long nowMs, long lastAttemptMs, long intervalMs)
        {
            if (intervalMs <= 0) return true;
            if (lastAttemptMs <= 0) return true;
            return GameClock.ElapsedMs(nowMs, lastAttemptMs) >= intervalMs;
        }

        /// <summary>
        /// True when the landed crate must be snapped to the probed ground:
        /// the landing probe runs while the player (and the area collision)
        /// may still be far away, so the crate can end up floating or buried.
        /// Re-probed on approach, when collision is actually loaded.
        /// </summary>
        public static bool NeedsSettle(float crateZ, float groundZ, float toleranceM)
        {
            if (toleranceM < 0f) toleranceM = 0f;
            float d = crateZ - groundZ;
            if (d < 0f) d = -d;
            return d > toleranceM;
        }

        /// <summary>
        /// Evacuation drive target: away from the player through the crate,
        /// so the Jeep leaves the scene instead of driving toward the player.
        /// Falls back to east when crate and player overlap.
        /// </summary>
        public static void EvacDestination(float crateX, float crateY,
            float playerX, float playerY, float driveM,
            out float destX, out float destY)
        {
            float dx = crateX - playerX;
            float dy = crateY - playerY;
            float len = (float)System.Math.Sqrt(dx * dx + dy * dy);
            if (len < 0.01f) { dx = 1f; dy = 0f; len = 1f; }
            if (driveM < 0f) driveM = 0f;
            destX = crateX + (dx / len) * driveM;
            destY = crateY + (dy / len) * driveM;
        }

        /// <summary>
        /// True when the evacuation convoy is done: the Jeep got far enough
        /// from the crate or the evacuation timed out (then cleanup runs
        /// wherever the Jeep is).
        /// </summary>
        public static bool ShouldFinishEvac(float jeepDistToCrate, long nowMs, long evacUntilMs, float finishM)
        {
            if (finishM > 0f && jeepDistToCrate >= finishM) return true;
            return evacUntilMs > 0 && nowMs >= evacUntilMs;
        }

        /// <summary>Horizontal distance between two points.</summary>
        public static float Distance2D(float x1, float y1, float x2, float y2)
        {
            float dx = x2 - x1;
            float dy = y2 - y1;
            return (float)System.Math.Sqrt(dx * dx + dy * dy);
        }

        /// <summary>Three-dimensional distance between two points.</summary>
        public static float Distance3D(float x1, float y1, float z1, float x2, float y2, float z2)
        {
            float dx = x2 - x1;
            float dy = y2 - y1;
            float dz = z2 - z1;
            return (float)System.Math.Sqrt(dx * dx + dy * dy + dz * dz);
        }

        /// <summary>
        /// True when both points fall inside <paramref name="radius"/>
        /// (squared comparison, so callers on the tick path avoid a sqrt).
        /// </summary>
        public static bool Within2D(float x1, float y1, float x2, float y2, float radius)
        {
            float dx = x2 - x1;
            float dy = y2 - y1;
            return dx * dx + dy * dy <= radius * radius;
        }

        /// <summary>
        /// True when the flyby plane is more than <paramref name="limitM"/>
        /// past the target along its own heading (end-of-route cleanup).
        /// </summary>
        public static bool PassedRouteLimit(float posX, float posY, float targetX, float targetY,
            float dirX, float dirY, float limitM)
        {
            float len = (float)System.Math.Sqrt(dirX * dirX + dirY * dirY);
            if (len <= 0.01f) return false;
            float projection = (posX - targetX) * dirX + (posY - targetY) * dirY;
            return projection / len > limitM;
        }

        /// <summary>Player distance at which terrain probes can be trusted (collision streamed).</summary>
        public const float CollisionReadyRadiusM = 350f;

        /// <summary>Player distance at which a landed crate is re-probed and snapped to ground.</summary>
        public const float SettleApproachRadiusM = 200f;

        /// <summary>
        /// Distance traveled along a straight route. The flyby is guided
        /// kinematically (pos = start + dir * travel) because physics is
        /// never simulated for entities outside the streaming bubble.
        /// </summary>
        public static float RouteTravel(float speedMps, float elapsedSec)
        {
            if (speedMps < 0f) speedMps = 0f;
            if (elapsedSec < 0f) elapsedSec = 0f;
            return speedMps * elapsedSec;
        }

        /// <summary>
        /// True when the release must ignore the plane and drop over the
        /// target instead (plane lost/stalled far away). Guarantees the
        /// crate never lands kilometers from the announced point.
        /// </summary>
        public static bool ClampReleaseOrigin(float planeDist2D, float maxDist)
        {
            return maxDist > 0f && planeDist2D > maxDist;
        }

        /// <summary>
        /// Indices of fixed locations inside the distance band around the
        /// drop requester. Keeps plane/crate/guards near the streaming
        /// bubble; empty means "use the legacy ring near the player".
        /// </summary>
        public static System.Collections.Generic.List<int> FilterLocationsByBand(
            System.Collections.Generic.IReadOnlyList<AirdropLocation> locations,
            WorldPosition from, float minD, float maxD)
        {
            var result = new System.Collections.Generic.List<int>();
            if (locations == null) return result;
            if (maxD < minD) maxD = minD;
            for (int i = 0; i < locations.Count; i++)
            {
                float d = locations[i].Position.DistanceTo(from);
                if (d >= minD && d <= maxD) result.Add(i);
            }
            return result;
        }

        /// <summary>
        /// True when every height sample is within maxDz of the center
        /// (flat enough for a crate, guards and the Jeep).
        /// </summary>
        public static bool IsFlatEnough(float centerZ, float[] sampleZ, float maxDz)
        {
            if (maxDz < 0f) return true;
            if (sampleZ == null || sampleZ.Length == 0) return true;
            foreach (var z in sampleZ)
            {
                float dz = z - centerZ;
                if (dz < 0f) dz = -dz;
                if (dz > maxDz) return false;
            }
            return true;
        }

        /// <summary>
        /// Safe flyby altitude: never below terrain + clearance, so the
        /// Titan cannot fly through hillsides (release inside rock lands
        /// the crate in limbo). Non-positive clearance disables the lift.
        /// </summary>
        public static float FlySafeZ(float routeZ, float terrainZ, bool terrainValid, float clearanceM)
        {
            if (clearanceM <= 0f || !terrainValid) return routeZ;
            float floor = terrainZ + clearanceM;
            return floor > routeZ ? floor : routeZ;
        }

        /// <summary>
        /// True when the plane is too low over the terrain to release from
        /// its own position (inside/near rock): drop over the announced
        /// point instead, mirroring the horizontal clamp.
        /// </summary>
        public static bool ReleaseAltUnsafe(float planeZ, float terrainZ, bool terrainValid, float marginM)
        {
            if (!terrainValid || marginM < 0f) return false;
            return planeZ < terrainZ + marginM;
        }

        /// <summary>
        /// Picks a fixed-location index from a 0..1 roll. Returns -1 when
        /// the list is empty.
        /// </summary>
        public static int SelectLocationIndex(double roll, int count)
        {
            if (count <= 0) return -1;
            if (roll < 0.0) roll = 0.0;
            if (roll >= 1.0) roll = 0.999999;
            int index = (int)(roll * count);
            if (index < 0) return 0;
            if (index >= count) return count - 1;
            return index;
        }
    }
}
