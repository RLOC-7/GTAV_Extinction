using System;
using System.Collections.Generic;
using Extinction.Core;
using Extinction.Noise;
using GTA;

namespace Extinction.World.Events
{
    /// <summary>
    /// Helicopter: a recon flight that drones around leaking noise until it
    /// is shot down (or wanders off and despawns). The wreck becomes a
    /// guarded loot site with a global blip until it expires. Stateful event
    /// — owns its flights across ticks. Logic moved verbatim from the
    /// scheduler; game access flows through <see cref="IHelicopterWorld"/>.
    /// </summary>
    public sealed class HelicopterEvent : ITickableWorldEvent
    {
        private sealed class Flight
        {
            public WorldPosition Target { get; private set; }
            public Vehicle Heli { get; private set; }
            private readonly List<Ped> _peds = new List<Ped>();
            private readonly List<Blip> _blips = new List<Blip>();
            public Prop WreckCrate { get; private set; }
            public string SpotName { get; private set; }
            public int Phase { get; private set; }
            public long ExpireMs { get; private set; }
            public long FallStartMs { get; private set; }
            public long LastNoiseMs { get; private set; }

            public IReadOnlyList<Ped> Peds => _peds;
            public IReadOnlyList<Blip> Blips => _blips;

            public void SetTarget(WorldPosition target) => Target = target;
            public void SetHeli(Vehicle heli) => Heli = heli;
            public void SetPhase(int phase) => Phase = phase;
            public void SetExpireMs(long ms) => ExpireMs = ms;
            public void SetFallStartMs(long ms) => FallStartMs = ms;
            public void SetLastNoiseMs(long ms) => LastNoiseMs = ms;
            public void SetWreckCrate(Prop crate) => WreckCrate = crate;
            public void SetSpotName(string name) => SpotName = name;
            public void AddPed(Ped ped) => _peds.Add(ped);
            public void AddBlip(Blip blip) => _blips.Add(blip);
        }

        private readonly GameContext _context;
        private readonly HelicopterConfig _config;
        private readonly IHelicopterWorld _world;
        private readonly List<Flight> _flights = new List<Flight>();

        public HelicopterEvent(GameContext context, HelicopterConfig config, IHelicopterWorld world)
        {
            _context = context ?? throw new ArgumentNullException(nameof(context));
            _config = config ?? throw new ArgumentNullException(nameof(config));
            _world = world ?? throw new ArgumentNullException(nameof(world));
        }

        public WorldEventType Type => WorldEventType.Helicopter;

        /// <summary>Live flights (for status reporting).</summary>
        public int ActiveCount => _flights.Count;

        public bool Fire(Ped player, WorldPosition playerPos, long nowMs)
        {
            var pos = _world.RingPoint(playerPos, _config.RingMin, _config.RingMax);
            if (pos == null) return false;
            var skyPos = new WorldPosition(pos.Value.X, pos.Value.Y, playerPos.Z + _config.Altitude);
            var heli = _world.SpawnVehicle(_config.Model, skyPos);
            if (heli == null) return false;
            var pilot = _world.SpawnPilot(skyPos);
            if (pilot == null)
            {
                _world.DeleteVehicle(heli);
                return false;
            }
            _world.MakeMission(heli);
            _world.MakeMission(pilot);
            _world.SeatPilot(pilot, heli);
            _world.FlyToward(heli, skyPos, playerPos, _config.Speed);
            var flight = new Flight();
            flight.SetTarget(playerPos);
            flight.SetHeli(heli);
            flight.SetExpireMs(nowMs + _config.LifeMs);
            flight.AddPed(pilot);
            _flights.Add(flight);
            _context.Logger.Info("Event: recon helicopter overhead.");
            _world.Notify(_config.NotifyRecon);
            return true;
        }

        /// <summary>Advances all flights: recon drones, wrecks decay.</summary>
        public void Update(Ped player, WorldPosition playerPos, long nowMs)
        {
            for (int i = _flights.Count - 1; i >= 0; i--)
            {
                var flight = _flights[i];
                if (EventPolicy.IsExpired(nowMs, flight.ExpireMs))
                {
                    ReleaseFlight(flight);
                    _flights.RemoveAt(i);
                    continue;
                }
                if (UpdateFlight(flight, playerPos, nowMs))
                {
                    ReleaseFlight(flight);
                    _flights.RemoveAt(i);
                }
            }
        }

        /// <summary>Releases every flight (scheduler shutdown).</summary>
        public void Reset()
        {
            foreach (var flight in _flights) ReleaseFlight(flight);
            _flights.Clear();
        }

        /// <summary>Flies the recon pattern and registers wrecks; true when done.</summary>
        private bool UpdateFlight(Flight flight, WorldPosition playerPos, long nowMs)
        {
            var heli = flight.Heli;
            if (flight.Phase == 0)
            {
                if (!_world.ExistsVehicle(heli)) return true;
                if (GameClock.ElapsedMs(nowMs, flight.LastNoiseMs) > _config.NoiseIntervalMs)
                {
                    flight.SetLastNoiseMs(nowMs);
                    _world.EmitNoise(NoiseType.Vehicle, _world.VehiclePos(heli), _config.NoiseRadius);
                }
                var state = _world.GetCrashState(heli);
                if (HelicopterPolicy.IsCrashed(state.Exists, state.Dead, state.Driveable, state.Health))
                {
                    return !RegisterCrashSite(flight, heli, nowMs);
                }
                if (_world.VehiclePos(heli).DistanceTo(playerPos) > _config.DespawnDistance) return true;
                return false;
            }
            if (HelicopterPolicy.WreckExpired(nowMs, flight.FallStartMs, _config.WreckLifeMs)) return true;
            return false;
        }

        private bool RegisterCrashSite(Flight flight, Vehicle heli, long nowMs)
        {
            flight.SetPhase(1);
            var ground = _world.CrashGround(heli, flight.Target);
            flight.SetTarget(ground);
            flight.SetFallStartMs(nowMs);
            flight.SetExpireMs(nowMs + _config.WreckLifeMs);
            var crate = _world.SpawnCrate(ground);
            if (crate == null)
            {
                _context.Logger.Warning("Heli wreck aborted: no crate model available.");
                return false;
            }
            flight.SetWreckCrate(crate);
            flight.SetSpotName(_world.RegisterWreckSpot(ground, nowMs));
            int want = HelicopterPolicy.ClampGuards(_config.GuardCount);
            if (want > 0)
            {
                var guards = _world.SpawnGuards(ground);
                if (guards != null)
                {
                    foreach (var guard in guards) flight.AddPed(guard);
                    _context.Logger.Info("Event: {0} guards at heli wreck.", want);
                }
            }
            var blip = _world.AttachCrashBlip(ground);
            if (blip != null) flight.AddBlip(blip);
            if (_config.CrashNoiseRadius > 0) _world.EmitNoise(NoiseType.Gunshot, ground, _config.CrashNoiseRadius);
            _context.Logger.Info(
                "Event: helicopter crashed at {0} ({1} loot, {2} guards).",
                ground, _config.WreckLootTable, flight.Peds.Count);
            _world.Notify(_config.NotifyCrash);
            _world.Cue("ERROR", GameAudio.FrontendSet);
            return true;
        }

        private void ReleaseFlight(Flight flight)
        {
            foreach (var blip in flight.Blips)
            {
                try { _world.DeleteBlip(blip); }
                catch { }
            }
            foreach (var ped in flight.Peds)
            {
                try { _world.ReleasePed(ped); }
                catch { }
            }
            if (flight.WreckCrate != null)
            {
                try { _world.DeleteCrate(flight.WreckCrate); }
                catch { }
            }
            if (!string.IsNullOrEmpty(flight.SpotName))
            {
                try { _world.RemoveSpot(flight.SpotName); }
                catch { }
            }
            if (flight.Heli != null)
            {
                try { _world.DeleteVehicle(flight.Heli); }
                catch { }
            }
        }
    }
}
