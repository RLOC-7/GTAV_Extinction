using System;
using System.Collections.Generic;
using Extinction.Core;
using GTA;

namespace Extinction.World.Events
{
    /// <summary>
    /// Looters: NPCs that walk to a nearby loot spot and strip it, attacking
    /// the player on close contact. Stateful event — owns its parties
    /// (anchor + peds + phase + expiry) across ticks. Logic moved verbatim
    /// from the scheduler; game access flows through
    /// <see cref="ILootersWorld"/>.
    /// </summary>
    public sealed class LootersEvent : ITickableWorldEvent
    {
        private const long RetaskMs = 5000;

        private sealed class Party
        {
            public WorldPosition Target;
            public readonly List<Ped> Peds = new List<Ped>();
            public int Phase;
            public long ExpireMs;
            public long LastRetaskMs;
        }

        private readonly GameContext _context;
        private readonly LootersConfig _config;
        private readonly ILootersWorld _world;
        private readonly List<Party> _parties = new List<Party>();

        public LootersEvent(GameContext context, LootersConfig config, ILootersWorld world)
        {
            _context = context ?? throw new ArgumentNullException(nameof(context));
            _config = config ?? throw new ArgumentNullException(nameof(config));
            _world = world ?? throw new ArgumentNullException(nameof(world));
        }

        public WorldEventType Type => WorldEventType.Looters;

        /// <summary>Live parties (for status reporting).</summary>
        public int ActiveCount => _parties.Count;

        public bool Fire(Ped player, WorldPosition playerPos, long nowMs)
        {
            WorldPosition anchor = playerPos;
            var spot = _world.NearestSpot(playerPos, _config.SpotSearchRadius);
            if (spot != null) anchor = spot.Value;
            if (_config.Count <= 0) return false;
            var party = new Party { Target = anchor, ExpireMs = nowMs + _config.LifeMs };
            for (int i = 0; i < _config.Count; i++)
            {
                string modelName = LootersPolicy.ModelForSlot(_config.Models, i, "A_M_M_HILLBILLY_01");
                var p = _world.RingPoint(anchor, _config.RingMin, _config.RingMax) ?? anchor;
                var ped = _world.SpawnPed(modelName, p);
                if (ped == null) continue;
                _world.MakeMission(ped);
                party.Peds.Add(ped);
            }
            if (party.Peds.Count == 0) return false;
            _parties.Add(party);
            _context.Logger.Info("Event: looters near {0}.", anchor);
            _world.Notify(_config.NotifyAlert);
            return true;
        }

        /// <summary>
        /// Advances all parties: expires the old, walks the rest to the
        /// anchor (or into combat when the player gets close).
        /// </summary>
        public void Update(Ped player, WorldPosition playerPos, long nowMs)
        {
            for (int i = _parties.Count - 1; i >= 0; i--)
            {
                var party = _parties[i];
                if (EventPolicy.IsExpired(nowMs, party.ExpireMs))
                {
                    ReleaseParty(party);
                    _parties.RemoveAt(i);
                    continue;
                }
                UpdateParty(party, player, playerPos, nowMs);
            }
        }

        /// <summary>Releases every party (scheduler shutdown).</summary>
        public void Reset()
        {
            foreach (var party in _parties) ReleaseParty(party);
            _parties.Clear();
        }

        private void UpdateParty(Party party, Ped player, WorldPosition playerPos, long nowMs)
        {
            // Task spam freezes peds: re-issue orders at most every 5s
            // (arrival checks stay per-tick; they are cheap position reads).
            bool retaskDue = GameClock.HasElapsed(nowMs, party.LastRetaskMs, RetaskMs);
            foreach (var ped in party.Peds)
            {
                if (!_world.IsAlive(ped)) continue;
                float distPlayer = _world.PedPos(ped).DistanceTo(playerPos);
                if (LootersPolicy.ShouldAttack(distPlayer, _config.AggroM))
                {
                    if (retaskDue) _world.OrderCombat(ped, player);
                    continue;
                }
                if (party.Phase == 0)
                {
                    if (retaskDue) _world.OrderGo(ped, party.Target, _config.WalkSpeed);
                    var pp = _world.PedPos(ped);
                    if (LootersPolicy.HasArrived(
                        pp.X - party.Target.X, pp.Y - party.Target.Y, pp.Z - party.Target.Z, _config.ArriveM))
                    {
                        party.Phase = 1;
                        if (_config.StripRadiusM > 0
                            && _world.StripSpot(party.Target, nowMs, _config.StripRadiusM))
                        {
                            _world.Notify(_config.NotifyStrip);
                            _context.Logger.Info("Event: looters stripped a loot spot.");
                        }
                        _world.Wander(ped);
                    }
                }
            }
            if (retaskDue) party.LastRetaskMs = nowMs;
        }

        private void ReleaseParty(Party party)
        {
            foreach (var ped in party.Peds)
            {
                try { _world.Release(ped); }
                catch { }
            }
        }
    }
}
