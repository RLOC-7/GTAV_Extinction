using System;
using System.Collections.Generic;
using Extinction.Core;

namespace Extinction.Noise
{
    /// <summary>
    /// Pure, bounded store of recent <see cref="NoiseEvent"/>s. Events expire
    /// after a configured lifetime and the bus never grows past its capacity,
    /// so the "hottest" noises are always the freshest. Testable without any
    /// game API.
    /// </summary>
    public sealed class NoiseEventBus
    {
        private readonly int _capacity;
        private readonly long _lifetimeMs;
        private readonly List<NoiseEvent> _events = new List<NoiseEvent>();

        /// <summary>
        /// Initializes a bus that keeps at most <paramref name="capacity"/>
        /// events and drops events older than <paramref name="lifetimeMs"/>.
        /// </summary>
        public NoiseEventBus(int capacity, long lifetimeMs)
        {
            _capacity = capacity < 1 ? 1 : capacity;
            _lifetimeMs = lifetimeMs < 0 ? 0 : lifetimeMs;
        }

        /// <summary>Number of events currently held.</summary>
        public int Count => _events.Count;

        /// <summary>Maximum number of events held before the oldest are dropped.</summary>
        public int Capacity => _capacity;

        /// <summary>Lifetime (ms) before an event is considered stale.</summary>
        public long LifetimeMs => _lifetimeMs;

        /// <summary>Adds a noise event, dropping the oldest when over capacity.</summary>
        public void Add(NoiseEvent noise)
        {
            if (_events.Count >= _capacity)
            {
                var oldestIndex = 0;
                long oldestTime = _events[0].TimestampMs;
                for (var i = 1; i < _events.Count; i++)
                {
                    if (_events[i].TimestampMs < oldestTime)
                    {
                        oldestTime = _events[i].TimestampMs;
                        oldestIndex = i;
                    }
                }

                _events.RemoveAt(oldestIndex);
            }

            _events.Add(noise);
        }

        /// <summary>Removes all events older than the configured lifetime.</summary>
        public void Expire(long nowMs)
        {
            for (var i = _events.Count - 1; i >= 0; i--)
            {
                if (GameClock.ElapsedMs(nowMs, _events[i].TimestampMs) > _lifetimeMs)
                {
                    _events.RemoveAt(i);
                }
            }
        }

        /// <summary>
        /// Returns the loudest event a listener can currently hear. An event is
        /// heard when the listener lies within both the event's radius and
        /// <paramref name="maxHearingDistance"/>. Loudness is scored as
        /// radius/distance so closer, larger events win; ties go to the freshest.
        /// </summary>
        public bool TryHearLoudest(
            WorldPosition listener,
            long nowMs,
            float maxHearingDistance,
            out NoiseEvent heard,
            out float distance)
        {
            heard = default;
            distance = float.MaxValue;

            var found = false;
            var bestScore = float.MinValue;
            var bestTime = long.MinValue;

            for (var i = 0; i < _events.Count; i++)
            {
                var candidate = _events[i];

                if (GameClock.ElapsedMs(nowMs, candidate.TimestampMs) > _lifetimeMs)
                {
                    continue;
                }

                var candidateDistance = listener.DistanceTo(candidate.Position);
                var reach = Math.Min(candidate.Radius, maxHearingDistance);
                if (candidateDistance > reach)
                {
                    continue;
                }

                var score = candidate.Radius / (candidateDistance + 1f);
                if (score > bestScore ||
                    Math.Abs(score - bestScore) < 1e-6 && candidate.TimestampMs > bestTime)
                {
                    found = true;
                    bestScore = score;
                    bestTime = candidate.TimestampMs;
                    heard = candidate;
                    distance = candidateDistance;
                }
            }

            return found;
        }

        /// <summary>Removes all events.</summary>
        public void Clear()
        {
            _events.Clear();
        }
    }
}