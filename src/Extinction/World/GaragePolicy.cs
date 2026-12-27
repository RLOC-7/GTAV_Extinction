using System.Collections.Generic;
using GTA;

namespace Extinction.World
{
    /// <summary>
    /// Vehicle kind buckets used by the garage: land vehicles spawn on
    /// clamped ground near the player, air vehicles the same, water
    /// vehicles respawn at their saved position (never ground-clamped,
    /// which would sink boats).
    /// </summary>
    public enum GarageVehicleKind
    {
        Land,
        Air,
        Water
    }

    /// <summary>
    /// Pure mappings for the garage system: vehicle type to map icon and
    /// to spawn kind. No game API; unit-testable.
    /// </summary>
    public static class GaragePolicy
    {
        public static GarageVehicleKind KindFor(VehicleType type)
        {
            switch (type)
            {
                case VehicleType.Boat:
                case VehicleType.Submarine:
                case VehicleType.SubmarineCar:
                    return GarageVehicleKind.Water;
                case VehicleType.Plane:
                case VehicleType.Helicopter:
                case VehicleType.Blimp:
                case VehicleType.Autogyro:
                    return GarageVehicleKind.Air;
                default:
                    return GarageVehicleKind.Land;
            }
        }

        public static BlipSprite IconFor(VehicleType type)
        {
            switch (type)
            {
                case VehicleType.Boat:
                case VehicleType.Submarine:
                case VehicleType.SubmarineCar:
                    return BlipSprite.Boat;
                case VehicleType.Plane:
                case VehicleType.Blimp:
                case VehicleType.Autogyro:
                    return BlipSprite.Plane;
                case VehicleType.Helicopter:
                    return BlipSprite.Helicopter;
                case VehicleType.Motorcycle:
                case VehicleType.Bicycle:
                case VehicleType.QuadBike:
                case VehicleType.AmphibiousQuadBike:
                    return BlipSprite.PersonalVehicleBike;
                default:
                    return BlipSprite.PersonalVehicleCar;
            }
        }

        public static bool TryParseKind(string raw, out GarageVehicleKind kind)
        {
            kind = GarageVehicleKind.Land;
            if (string.IsNullOrWhiteSpace(raw)) return false;
            foreach (GarageVehicleKind value in System.Enum.GetValues(typeof(GarageVehicleKind)))
            {
                if (value.ToString().Equals(raw.Trim(), System.StringComparison.OrdinalIgnoreCase))
                {
                    kind = value;
                    return true;
                }
            }
            return false;
        }

        /// <summary>Snapshot of a world vehicle for garage re-attach matching.</summary>
        public sealed class GarageWorldVehicle
        {
            public int Handle;
            public uint ModelHash;
            public string Plate = string.Empty;
            public float X;
            public float Y;
            public float Z;
            public bool IsMission;
            public bool IsDead;
        }

        /// <summary>
        /// Chooses which world vehicle re-attaches to a slot on load (script
        /// reload with a live world). Only mission-flagged model matches
        /// qualify (our orphans, never traffic); plate must match when the
        /// slot has one; nearest to the saved position wins. Returns the
        /// handle, or -1 when nothing matches and a fresh respawn is needed.
        /// The caller must remove the returned handle from the pool so twin
        /// models never share a vehicle.
        /// </summary>
        public static int ChooseReattach(
            IReadOnlyList<GarageWorldVehicle> candidates,
            uint modelHash,
            string plate,
            float savedX, float savedY, float savedZ)
        {
            if (candidates == null || modelHash == 0) return -1;
            bool wantPlate = !string.IsNullOrEmpty(plate);
            int best = -1;
            double bestDistSq = double.MaxValue;
            foreach (var c in candidates)
            {
                if (c == null || c.IsDead) continue;
                if (!c.IsMission) continue;
                if (c.ModelHash != modelHash) continue;
                if (wantPlate && !string.Equals((c.Plate ?? string.Empty).Trim(), plate.Trim(), System.StringComparison.OrdinalIgnoreCase)) continue;
                double dx = c.X - savedX, dy = c.Y - savedY, dz = c.Z - savedZ;
                double d = dx * dx + dy * dy + dz * dz;
                if (d < bestDistSq) { bestDistSq = d; best = c.Handle; }
            }
            return best;
        }

        /// <summary>
        /// Fallback re-attach for vehicles (e.g. trainer-spawned helicopters)
        /// whose mission flag was cleared or missing after a script reload.
        /// Matches only live vehicles of the exact same model sitting right at
        /// the saved coordinates so random passing traffic is never adopted.
        /// For Land vehicles, a non-empty plate must also match (trimmed).
        /// </summary>
        public static int ChooseParkedFallback(
            IReadOnlyList<GarageWorldVehicle> candidates,
            uint modelHash,
            string plate,
            GarageVehicleKind kind,
            float savedX, float savedY, float savedZ)
        {
            if (candidates == null || modelHash == 0) return -1;
            float maxRadius = kind == GarageVehicleKind.Land ? 5f : 10f;
            double maxDistSq = maxRadius * maxRadius;
            bool requirePlate = kind == GarageVehicleKind.Land && !string.IsNullOrWhiteSpace(plate);
            string trimmedPlate = (plate ?? string.Empty).Trim();

            int best = -1;
            double bestDistSq = maxDistSq;
            foreach (var c in candidates)
            {
                if (c == null || c.IsDead) continue;
                if (c.ModelHash != modelHash) continue;
                if (requirePlate && !string.Equals((c.Plate ?? string.Empty).Trim(), trimmedPlate, System.StringComparison.OrdinalIgnoreCase)) continue;
                double dx = c.X - savedX, dy = c.Y - savedY, dz = c.Z - savedZ;
                double d = dx * dx + dy * dy + dz * dz;
                if (d <= bestDistSq) { bestDistSq = d; best = c.Handle; }
            }
            return best;
        }
    }
}
