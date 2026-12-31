using System;

namespace Extinction.Core
{
    /// <summary>
    /// Immutable 3D world position in meters. Kept as a small value type so the
    /// game-independent core never depends on GTA-specific math types.
    /// </summary>
    public readonly struct WorldPosition : IEquatable<WorldPosition>
    {
        /// <summary>World X coordinate (meters).</summary>
        public readonly float X;

        /// <summary>World Y coordinate (meters).</summary>
        public readonly float Y;

        /// <summary>World Z coordinate (meters).</summary>
        public readonly float Z;

        /// <summary>Initializes a world position.</summary>
        public WorldPosition(float x, float y, float z)
        {
            X = x;
            Y = y;
            Z = z;
        }

        /// <summary>Origin position (0, 0, 0).</summary>
        public static WorldPosition Zero => new WorldPosition(0f, 0f, 0f);

        /// <summary>Squared planar-horizontal distance to another position.</summary>
        public float DistanceSquaredTo(WorldPosition other)
        {
            var dx = X - other.X;
            var dy = Y - other.Y;
            var dz = Z - other.Z;
            return (dx * dx) + (dy * dy) + (dz * dz);
        }

        /// <summary>Distance to another position.</summary>
        public float DistanceTo(WorldPosition other)
        {
            return (float)Math.Sqrt(DistanceSquaredTo(other));
        }

        /// <inheritdoc />
        public bool Equals(WorldPosition other)
        {
            return X.Equals(other.X) && Y.Equals(other.Y) && Z.Equals(other.Z);
        }

        /// <inheritdoc />
        public override bool Equals(object obj)
        {
            return obj is WorldPosition other && Equals(other);
        }

        /// <inheritdoc />
        public override int GetHashCode()
        {
            unchecked
            {
                var hash = X.GetHashCode();
                hash = (hash * 397) ^ Y.GetHashCode();
                hash = (hash * 397) ^ Z.GetHashCode();
                return hash;
            }
        }

        /// <summary>Formats the position for logs.</summary>
        public override string ToString()
        {
            return $"({X:F1}, {Y:F1}, {Z:F1})";
        }
    }
}