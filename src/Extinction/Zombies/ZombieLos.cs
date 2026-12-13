using GTA;
using GTA.Math;
using GTA.Native;

namespace Extinction.Zombies
{
    internal static class ZombieLos
    {
        internal static bool HasClearSight(Ped from, Ped target)
        {
            try
            {
                if (from == null || !from.Exists() || target == null || !target.Exists()) return false;
                var start = from.Position;
                start.Z += 1.0f;
                var end = target.Position;
                end.Z += 1.0f;
                var flags = IntersectFlags.Everything
                    & ~IntersectFlags.Vehicles
                    & ~IntersectFlags.Peds
                    & ~IntersectFlags.Ragdolls
                    & ~IntersectFlags.PedCapsules;
                RaycastResult ray = GTA.World.Raycast(start, end, flags, null);
                if (!ray.DidHit) return true;
                if (ray.HitEntity != null && ray.HitEntity.Handle == target.Handle) return true;
                return ray.HitPosition.DistanceTo(end) < 3f;
            }
            catch { return false; }
        }
    }
}
