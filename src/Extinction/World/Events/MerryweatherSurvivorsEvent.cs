using System;
using System.Collections.Generic;
using Extinction.Core;
using Extinction.Survivors;
using Extinction.World;
using GTA;

namespace Extinction.World.Events
{
    /// <summary>
    /// Merryweather survivors event: a hostile military squad spawns near the
    /// player with a timeout. Modeled after ZombiesMod.MerryweatherSurvivors.
    /// </summary>
    public sealed class MerryweatherSurvivorsEvent : ITickableWorldEvent
    {
        private readonly GameContext _context;
        private readonly Random _rng;
        private readonly ISurvivorEventWorld _world;
        private readonly List<Ped> _peds = new List<Ped>();

        private bool _started;
        private long _expireMs;
        private readonly int _timeoutSeconds;

        public MerryweatherSurvivorsEvent(GameContext context, Random rng, ISurvivorEventWorld world, int timeoutSeconds)
        {
            _context = context ?? throw new ArgumentNullException(nameof(context));
            _rng = rng ?? throw new ArgumentNullException(nameof(rng));
            _world = world ?? throw new ArgumentNullException(nameof(world));
            _timeoutSeconds = timeoutSeconds;
        }

        public WorldEventType Type => WorldEventType.Merryweather;

        public int ActiveCount => _peds.Count;

        public bool Fire(Ped player, WorldPosition playerPos, long nowMs)
        {
            if (_started) return false;
            if (_peds.Count > 0) return false;

            var count = _rng.Next(3, 6); // 3-5 merryweather troops
            var spawned = 0;
            for (int i = 0; i < count; i++)
            {
                var pos = _world.RingPoint(playerPos, 40f, 100f);
                if (pos == null) continue;
                var ped = _world.SpawnMerryweather(pos.Value);
                if (ped == null) continue;
                _world.MakeMission(ped);
                _peds.Add(ped);
                spawned++;
            }

            if (spawned == 0) return false;

            _started = true;
            _expireMs = nowMs + _timeoutSeconds * 1000L;
            _context.Logger.Info("Event: merryweather squad spawned ({0}, timeout {1}s).", spawned, _timeoutSeconds);
            _world.Notify("Militares avistados na região!");
            return true;
        }

        public void Update(Ped player, WorldPosition playerPos, long nowMs)
        {
            if (!_started) return;

            for (int i = _peds.Count - 1; i >= 0; i--)
            {
                var ped = _peds[i];
                if (ped == null || !ped.Exists() || ped.IsDead)
                {
                    _peds.RemoveAt(i);
                }
            }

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
