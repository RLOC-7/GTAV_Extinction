using System.Collections.Generic;
using Extinction.Core;

namespace Extinction.Zombies
{
    /// <summary>
    /// Tracks the current zombie population and how many are clustered near a
    /// given point. Pure and testable; the adapter feeds spawn/despawn events.
    /// </summary>
    public sealed class ZombiePopulation
    {
        private readonly List<WorldPosition> _positions = new List<WorldPosition>();

        /// <summary>Number of zombies currently tracked.</summary>
        public int GlobalCount => _positions.Count;

        /// <summary>Registers a newly spawned zombie.</summary>
        public void RegisterSpawn(WorldPosition position)
        {
            _positions.Add(position);
        }

        /// <summary>Registers a despawn; removes the closest tracked position.</summary>
        public void RegisterDespawn(WorldPosition position)
        {
            if (_positions.Count == 0)
            {
                return;
            }

            var index = _positions.Count - 1;
            var bestSqr = float.MaxValue;
            for (var i = 0; i < _positions.Count; i++)
            {
                var sqr = _positions[i].DistanceSquaredTo(position);
                if (sqr < bestSqr)
                {
                    bestSqr = sqr;
                    index = i;
                }
            }

            _positions.RemoveAt(index);
        }

        /// <summary>Number of zombies within <paramref name="radius"/> of a point.</summary>
        public int CountWithinRadius(WorldPosition center, float radius)
        {
            if (_positions.Count == 0)
            {
                return 0;
            }

            var radiusSqr = radius * radius;
            var count = 0;
            foreach (var position in _positions)
            {
                if (position.DistanceSquaredTo(center) <= radiusSqr)
                {
                    count++;
                }
            }

            return count;
        }

        /// <summary>Clears all tracked positions.</summary>
        public void Clear()
        {
            _positions.Clear();
        }

        /// <summary>
        /// Replaces tracked positions wholesale (per-tick re-sync from live
        /// instances). Prevents stale spawn-time positions from skewing the
        /// local density cap as zombies chase and migrate.
        /// </summary>
        public void RefreshPositions(System.Collections.Generic.IList<WorldPosition> positions)
        {
            _positions.Clear();
            if (positions == null) return;
            foreach (var position in positions) _positions.Add(position);
        }
    }
}