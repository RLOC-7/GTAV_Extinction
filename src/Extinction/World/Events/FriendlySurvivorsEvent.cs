using System;
using System.Collections.Generic;
using Extinction.Core;
using Extinction.Survivors;
using Extinction.World;
using GTA;

namespace Extinction.World.Events
{
    /// <summary>
    /// Friendly survivors event: a small group of neutral survivors spawns
    /// near the player. They can be recruited as followers or left alone.
    /// Modeled after ZombiesMod.FriendlySurvivors.
    /// </summary>
    public sealed class FriendlySurvivorsEvent : ITickableWorldEvent
    {
        private readonly GameContext _context;
        private readonly Random _rng;
        private readonly ISurvivorEventWorld _world;
        private readonly List<Ped> _peds = new List<Ped>();

        private bool _started;
        private long _expireMs;

        public FriendlySurvivorsEvent(GameContext context, Random rng, ISurvivorEventWorld world)
        {
            _context = context ?? throw new ArgumentNullException(nameof(context));
            _rng = rng ?? throw new ArgumentNullException(nameof(rng));
            _world = world ?? throw new ArgumentNullException(nameof(world));
        }

        public WorldEventType Type => WorldEventType.FriendlySurvivors;

        /// <summary>Live survivors count (for status reporting).</summary>
        public int ActiveCount => _peds.Count;

        /// <summary>Seconds the event stays active before despawning.</summary>
        public float LifeSeconds { get; set; } = 300f;

        public bool Fire(Ped player, WorldPosition playerPos, long nowMs)
        {
            if (_started) return false;
            if (_peds.Count > 0) return false;

            var count = _rng.Next(2, 5); // 2-4 survivors
            var spawned = 0;
            for (int i = 0; i < count; i++)
            {
                var pos = _world.RingPoint(playerPos, 20f, 60f);
                if (pos == null) continue;
                var ped = _world.SpawnSurvivor(pos.Value);
                if (ped == null) continue;
                _world.MakeMission(ped);
                _peds.Add(ped);
                spawned++;
            }

            if (spawned == 0) return false;

            _started = true;
            _expireMs = nowMs + (long)(LifeSeconds * 1000.0);
            _context.Logger.Info("Event: friendly survivors spawned ({0}).", spawned);
            _world.Notify("Sobreviventes avistados nas proximidades!");
            return true;
        }

        public void Update(Ped player, WorldPosition playerPos, long nowMs)
        {
            if (!_started) return;

            // Despawn dead/missing peds
            for (int i = _peds.Count - 1; i >= 0; i--)
            {
                var ped = _peds[i];
                if (ped == null || !ped.Exists() || ped.IsDead)
                {
                    _peds.RemoveAt(i);
                }
            }

            // Expire
            if (_peds.Count == 0 || nowMs >= _expireMs)
            {
                _started = false;
                Release();
            }
        }

        public void Reset()
        {
            Release();
            _peds.Clear();
            _started = false;
        }

        private void Release()
        {
            foreach (var ped in _peds)
            {
                try { _world.ReleasePed(ped); } catch { }
            }
            _peds.Clear();
        }
    }
}
