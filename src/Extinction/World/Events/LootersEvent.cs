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
        private const float PartySpawnSpreadM = 8f;

        /// <summary>Maximum attempts to find a valid spawn point before aborting.</summary>
        private const int MaxSpawnAttempts = 12;

        private sealed class Party
        {
            public WorldPosition Target { get; private set; }
            private readonly List<Ped> _peds = new List<Ped>();
            public int Phase { get; private set; }
            public long ExpireMs { get; private set; }
            public long LastRetaskMs { get; private set; }

            public IReadOnlyList<Ped> Peds => _peds;

            public void SetTarget(WorldPosition target) => Target = target;
            public void SetPhase(int phase) => Phase = phase;
            public void SetExpireMs(long ms) => ExpireMs = ms;
            public void SetLastRetaskMs(long ms) => LastRetaskMs = ms;
            public void AddPed(Ped ped) => _peds.Add(ped);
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
            ValidateConfig(_config);
        }

        public WorldEventType Type => WorldEventType.Looters;

        /// <summary>Live parties (for status reporting).</summary>
        public int ActiveCount => _parties.Count;

        public bool Fire(Ped player, WorldPosition playerPos, long nowMs)
        {
            if (_config.Count <= 0) return false;

            var anchor = SelectAnchor(playerPos);
            var spawnPoint = SelectSpawnPoint(anchor, playerPos, _config.RingMin, _config.RingMax);
            if (spawnPoint == null)
            {
                _context.Logger.Debug("Event: looters aborted - no valid spawn point after {0} attempts.", MaxSpawnAttempts);
                return false;
            }

            var party = SpawnLooterParty(spawnPoint.Value, anchor, playerPos, nowMs);
            if (party.Peds.Count == 0) return false;

            _parties.Add(party);
            _context.Logger.Info("Event: looters near {0}.", spawnPoint);
            _world.Notify(_config.NotifyAlert);
            return true;
        }

        /// <summary>
        /// Selects the anchor point: nearest loot spot within search radius,
        /// or the player position as fallback. If the player is inside a safe
        /// zone, the anchor is clamped outside the safe zone so looters must
        /// invade the base.
        /// </summary>
        private WorldPosition SelectAnchor(WorldPosition playerPos)
        {
            WorldPosition anchor = playerPos;
            var spot = _world.NearestSpot(playerPos, _config.SpotSearchRadius);
            if (spot != null) anchor = spot.Value;

            if (_world.IsSafePosition(playerPos))
            {
                // Player is inside a safe zone: force looters to spawn outside
                // the safe zone radius so they must invade the base.
                var dirX = anchor.X - playerPos.X;
                var dirY = anchor.Y - playerPos.Y;
                float dist = (float)System.Math.Sqrt(dirX * dirX + dirY * dirY);
                if (dist < _config.RingMin || dist < 1f)
                {
                    dirX = 1f;
                    dirY = 0f;
                    dist = 1f;
                }
                float scale = (_config.RingMin + 10f) / dist;
                anchor = new WorldPosition(
                    playerPos.X + dirX * scale,
                    playerPos.Y + dirY * scale,
                    playerPos.Z);
            }

            return anchor;
        }

        /// <summary>
        /// Selects a valid spawn point within the ring around the anchor,
        /// outside the player's line of sight and outside the ring minimum.
        /// Retries up to MaxSpawnAttempts times.
        /// </summary>
        private WorldPosition? SelectSpawnPoint(
            WorldPosition anchor, WorldPosition playerPos, float minDistance, float maxDistance)
        {
            for (int i = 0; i < MaxSpawnAttempts; i++)
            {
                var p = _world.RingPoint(anchor, minDistance, maxDistance) ?? anchor;

                // Must be outside the minimum ring from the player.
                float distToPlayer = p.DistanceTo(playerPos);
                if (distToPlayer < _config.RingMin) continue;

                // Must not be in the player's line of sight.
                if (_world.HasLineOfSight(playerPos, p)) continue;

                // Must not be inside a safe zone.
                if (_world.IsSafePosition(p)) continue;

                return p;
            }

            return null;
        }

        /// <summary>
        /// Spawns the looter party at the given point.
        /// </summary>
        private Party SpawnLooterParty(
            WorldPosition spawnAnchor, WorldPosition target, WorldPosition playerPos, long nowMs)
        {
            var party = new Party();
            party.SetTarget(target);
            party.SetExpireMs(nowMs + _config.LifeMs);
            for (int i = 0; i < _config.Count; i++)
            {
                string modelName = LootersPolicy.ModelForSlot(_config.Models, i, "A_M_M_HILLBILLY_01");
                var spawnPoint = SelectSpawnPoint(spawnAnchor, playerPos, 0f, PartySpawnSpreadM);
                if (spawnPoint == null) continue;
                var ped = _world.SpawnPed(modelName, spawnPoint.Value);
                if (ped == null) continue;
                _world.MakeMission(ped);
                party.AddPed(ped);
            }
            return party;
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
                        party.SetPhase(1);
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
            if (retaskDue) party.SetLastRetaskMs(nowMs);
        }

        private void ReleaseParty(Party party)
        {
            foreach (var ped in party.Peds)
            {
                try { _world.Release(ped); } catch { }
            }
        }

        /// <summary>
        /// Validates critical config values in the constructor to fail fast
        /// with a clear message instead of failing silently during the event.
        /// </summary>
        private static void ValidateConfig(LootersConfig config)
        {
            if (config.RingMin <= 0f)
                throw new ArgumentOutOfRangeException(nameof(config.RingMin), config.RingMin, "RingMin deve ser > 0.");
            if (config.RingMax <= config.RingMin)
                throw new ArgumentOutOfRangeException(nameof(config.RingMax), config.RingMax, "RingMax deve ser > RingMin.");
            if (config.Count < 0)
                throw new ArgumentOutOfRangeException(nameof(config.Count), config.Count, "Count deve ser >= 0.");
            if (config.SpotSearchRadius <= 0f)
                throw new ArgumentOutOfRangeException(nameof(config.SpotSearchRadius), config.SpotSearchRadius, "SpotSearchRadius deve ser > 0.");
            if (config.AggroM < 0f)
                throw new ArgumentOutOfRangeException(nameof(config.AggroM), config.AggroM, "AggroM deve ser >= 0.");
            if (config.ArriveM < 0f)
                throw new ArgumentOutOfRangeException(nameof(config.ArriveM), config.ArriveM, "ArriveM deve ser >= 0.");
            if (config.StripRadiusM < 0f)
                throw new ArgumentOutOfRangeException(nameof(config.StripRadiusM), config.StripRadiusM, "StripRadiusM deve ser >= 0.");
            if (config.WalkSpeed <= 0f)
                throw new ArgumentOutOfRangeException(nameof(config.WalkSpeed), config.WalkSpeed, "WalkSpeed deve ser > 0.");
            if (config.LifeMs <= 0)
                throw new ArgumentOutOfRangeException(nameof(config.LifeMs), config.LifeMs, "LifeMs deve ser > 0.");
        }
    }
}
