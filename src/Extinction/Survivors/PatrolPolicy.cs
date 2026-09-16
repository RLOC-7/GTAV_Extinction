using System;
using Extinction.Core;

namespace Extinction.Survivors
{
    /// <summary>
    /// Pure rules for hostile foot patrols: waypoint picking around an
    /// anchor, arrival checks and spawn gating. No game API; unit-testable.
    /// </summary>
    public static class PatrolPolicy
    {
        /// <summary>Next waypoint around the anchor from two 0..1 rolls.</summary>
        public static WorldPosition NextWaypoint(WorldPosition anchor, float radius, double rollAngle, double rollDist)
        {
            if (radius < 0f) radius = 0f;
            if (rollAngle < 0) rollAngle = 0;
            if (rollAngle >= 1) rollAngle = 0.999999;
            if (rollDist < 0) rollDist = 0;
            if (rollDist > 1) rollDist = 1;
            double angle = rollAngle * Math.PI * 2.0;
            float dist = radius * (float)(0.3 + 0.7 * rollDist);
            return new WorldPosition(
                anchor.X + (float)(Math.Cos(angle) * dist),
                anchor.Y + (float)(Math.Sin(angle) * dist),
                anchor.Z);
        }

        /// <summary>Whether the patroller reached its waypoint.</summary>
        public static bool Arrived(float distance, float arriveRadius)
        {
            if (arriveRadius <= 0f) return false;
            return distance <= arriveRadius;
        }

        /// <summary>Whether a patrol group spawns on this tick.</summary>
        public static bool ShouldSpawnPatrol(double roll, double chance, int ambientCount, int maxAmbient)
        {
            if (chance <= 0.0 || roll < 0.0 || roll >= 1.0) return false;
            if (maxAmbient <= 0 || ambientCount >= maxAmbient) return false;
            return roll < chance;
        }

        /// <summary>Patrol group size from a 0..1 roll within [min, max].</summary>
        public static int GroupSize(double roll, int min, int max)
        {
            if (max < min) max = min;
            if (min < 1) min = 1;
            if (roll < 0) roll = 0;
            if (roll >= 1) roll = 0.999999;
            return min + (int)Math.Floor(roll * (max - min + 1));
        }
    }
}
