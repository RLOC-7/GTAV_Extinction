using System;
using System.Collections.Generic;
using Extinction.Core;
using GTA;

namespace Extinction.World.Events
{
    /// <summary>
    /// Convoy: a military formation driving a fixed route. The player
    /// revealing it, getting detected, or destroying the cargo turns the
    /// escort hostile on foot; the column escapes at the final waypoint.
    /// One convoy at a time. Stateful event — owns its convoys across ticks.
    /// Logic moved verbatim from the scheduler; game access flows through
    /// <see cref="IConvoyWorld"/>.
    /// </summary>
    public sealed class ConvoyEvent : ITickableWorldEvent
    {
        private static readonly VehicleSeat[] CrewSeats = new VehicleSeat[]
        {
            VehicleSeat.Driver,
            VehicleSeat.Passenger,
            VehicleSeat.LeftRear,
            VehicleSeat.RightRear
        };

        private sealed class HostileVehicleBlip
        {
            public Vehicle Vehicle;
            public Blip Blip;
        }

        private sealed class Convoy
        {
            private readonly List<Vehicle> _vehicles = new List<Vehicle>();
            private readonly List<Ped> _peds = new List<Ped>();
            private readonly List<Blip> _blips = new List<Blip>();
            private readonly List<Blip> _pedBlips = new List<Blip>();
            private readonly List<Ped> _leaders = new List<Ped>();
            private readonly List<HostileVehicleBlip> _escortBlips = new List<HostileVehicleBlip>();
            private bool _escortBlipsCreated;

            public WorldPosition Target { get; private set; }
            public IReadOnlyList<Vehicle> Vehicles => _vehicles;
            public IReadOnlyList<Ped> Peds => _peds;
            public IReadOnlyList<Blip> Blips => _blips;
            public IReadOnlyList<Blip> PedBlips => _pedBlips;
            public IReadOnlyList<Ped> Leaders => _leaders;
            public IReadOnlyList<HostileVehicleBlip> EscortBlips => _escortBlips;
            public bool EscortBlipsCreated => _escortBlipsCreated;
            public int Phase { get; private set; }
            public long ExpireMs { get; private set; }
            public long LastRetaskMs { get; private set; }
            public long LastCombatMs { get; private set; }
            public int WaypointIndex { get; private set; }
            public int RouteIndex { get; private set; }
            public bool BlipRevealed { get; private set; }

            public void SetTarget(WorldPosition target) => Target = target;

            public void AddVehicle(Vehicle veh) => _vehicles.Add(veh);
            public void AddPed(Ped ped) => _peds.Add(ped);
            public void AddBlip(Blip blip) => _blips.Add(blip);
            public void AddPedBlip(Blip blip) => _pedBlips.Add(blip);
            public void AddLeader(Ped leader) { if (leader != null) _leaders.Add(leader); }
            public bool RemoveLeader(Ped leader)
            {
                for (int i = _leaders.Count - 1; i >= 0; i--)
                {
                    if (ReferenceEquals(_leaders[i], leader)) { _leaders.RemoveAt(i); return true; }
                }
                return false;
            }
            public void AddEscortBlip(Vehicle veh, Blip blip)
            {
                if (blip == null) return;
                _escortBlips.Add(new HostileVehicleBlip { Vehicle = veh, Blip = blip });
                _blips.Add(blip);
            }
            public void MarkEscortBlipsCreated() => _escortBlipsCreated = true;

            public Blip RemovePedAt(int index)
            {
                Blip blip = null;
                if (index >= 0 && index < _pedBlips.Count)
                {
                    blip = _pedBlips[index];
                    _pedBlips.RemoveAt(index);
                }
                if (index >= 0 && index < _peds.Count) _peds.RemoveAt(index);
                return blip;
            }

            public void SetPhase(int phase) => Phase = phase;
            public void SetExpireMs(long ms) => ExpireMs = ms;
            public void SetLastRetaskMs(long ms) => LastRetaskMs = ms;
            public void SetLastCombatMs(long ms) => LastCombatMs = ms;
            public void SetWaypointIndex(int idx) => WaypointIndex = idx;
            public void SetRouteIndex(int idx) => RouteIndex = idx;
            public void SetBlipRevealed(bool revealed) => BlipRevealed = revealed;
        }

        private readonly GameContext _context;
        private readonly ConvoyConfig _config;
        private readonly Random _rng;
        private readonly IConvoyWorld _world;
        private readonly List<Convoy> _convoys = new List<Convoy>();

        public ConvoyEvent(GameContext context, ConvoyConfig config, Random rng, IConvoyWorld world)
        {
            _context = context ?? throw new ArgumentNullException(nameof(context));
            _config = config ?? throw new ArgumentNullException(nameof(config));
            _rng = rng ?? throw new ArgumentNullException(nameof(rng));
            _world = world ?? throw new ArgumentNullException(nameof(world));
        }

        public WorldEventType Type => WorldEventType.Convoy;

        /// <summary>Live convoys (for status reporting; at most one).</summary>
        public int ActiveCount => _convoys.Count;

        public bool Fire(Ped player, WorldPosition playerPos, long nowMs)
        {
            if (_convoys.Count > 0)
            {
                _context.Logger.Debug("Convoy skipped: convoy already active.");
                return false;
            }
            long lifeMs = _world.GetLifeMs();
            var routes = ConvoyRoutePolicy.Routes();
            int routeIdx = ConvoyRoutePolicy.PickRouteFrom(_rng.NextDouble(), _config.Routes, routes.Length);
            if (routeIdx < 0) return false;
            var route = routes[routeIdx];
            var start = route[0];
            var first = route.Length > 1 ? route[1] : start;
            float dirX = first.X - start.X;
            float dirY = first.Y - start.Y;
            var convoy = new Convoy();
            convoy.SetExpireMs(nowMs + lifeMs);
            convoy.SetTarget(first);
            convoy.SetPhase(0);
            convoy.SetWaypointIndex(1);
            convoy.SetRouteIndex(routeIdx);
            convoy.SetLastRetaskMs(nowMs);
            var hostile = _world.GetHostileTuning();
            string[] models = _config.Models.Length > 0 ? _config.Models : new[] { "CRUSADER" };
            int crewIndex = 0;
            for (int i = 0; i < models.Length; i++)
            {
                var slot = ConvoyRoutePolicy.FormationSlot(start, dirX, dirY, i, _config.FormationSpacing);
                var ground = _world.FormationGround(slot);
                var veh = _world.SpawnVehicle(models[i], ground, _world.PickHeading());
                if (veh == null) continue;
                _world.MakeMission(veh);
                convoy.AddVehicle(veh);
                Ped driver = null;
                var vehiclePeds = new List<Ped>();
                for (int s = 0; s < _config.CrewPerVehicle && s < CrewSeats.Length; s++)
                {
                    var seat = CrewSeats[s];
                    if (!_world.IsSeatFree(veh, seat)) continue;
                    var trooper = _world.SpawnTrooper(ground);
                    if (trooper == null) continue;
                    _world.MakeMission(trooper);
                    convoy.AddPed(trooper);
                    vehiclePeds.Add(trooper);
                    try
                    {
                        if (_world.ArmTrooper(trooper, _world.PickGun(crewIndex))) crewIndex++;
                    }
                    catch (Exception ex) { _context.Logger.Debug("Convoy arm failed: {0}", ex.Message); }
                    if (_world.SeatPed(trooper, veh, seat) && seat == VehicleSeat.Driver) driver = trooper;
                }
                if (hostile.BlipEnabled)
                {
                    for (int p = 0; p < vehiclePeds.Count; p++)
                    {
                        var pedBlip = _world.CreatePedBlip(vehiclePeds[p]);
                        convoy.AddPedBlip(pedBlip);
                        // Stealth: hide every crew blip until the convoy is revealed.
                        if (pedBlip != null) _world.SetBlipAlpha(pedBlip, 0);
                    }
                }
                if (driver == null) driver = _world.GetDriver(veh);
                if (driver == null) continue;
                convoy.AddLeader(driver);
                int groupMax = HostileMotorizedPolicy.ClampPedGroupMax(hostile.PedGroupMax);
                if (groupMax > 0) _world.BindHostileGroup(driver, vehiclePeds, groupMax);
                _world.DriveTo(driver, veh, first, _config.Speed);
            }
            if (convoy.Vehicles.Count == 0 && convoy.Peds.Count == 0) return false;
            _convoys.Add(convoy);
            string region = _world.RegionName(start);
            _context.Logger.Info("Event: military convoy on route {0} near {1}.", routeIdx, region);
            _world.Notify(EventText.SafeFormat(_config.NotifySighted, "Comboio militar avistado na região: {0}", region));
            return true;
        }

        /// <summary>Advances all convoys along their routes and combats.</summary>
        public void Update(Ped player, WorldPosition playerPos, long nowMs)
        {
            for (int i = _convoys.Count - 1; i >= 0; i--)
            {
                var convoy = _convoys[i];
                if (EventPolicy.IsExpired(nowMs, convoy.ExpireMs))
                {
                    ReleaseConvoy(convoy);
                    _convoys.RemoveAt(i);
                    continue;
                }
                if (UpdateConvoy(convoy, playerPos, nowMs))
                {
                    ReleaseConvoy(convoy);
                    _convoys.RemoveAt(i);
                }
            }
        }

        /// <summary>Releases every convoy (scheduler shutdown).</summary>
        public void Reset()
        {
            foreach (var convoy in _convoys) ReleaseConvoy(convoy);
            _convoys.Clear();
        }

        /// <summary>Drives the route and fights; true when the convoy ends.</summary>
        private bool UpdateConvoy(Convoy convoy, WorldPosition playerPos, long nowMs)
        {
            var tuning = _world.GetUpdateTuning();
            var hostile = _world.GetHostileTuning();
            ApplyDeleteRange(convoy, hostile, playerPos);
            bool anyAlive = false;
            foreach (var ped in convoy.Peds)
            {
                if (_world.IsAlivePed(ped)) { anyAlive = true; break; }
            }
            if (!anyAlive) return true;
            Vehicle cargo = null;
            if (convoy.Vehicles.Count > 1)
            {
                var c = convoy.Vehicles[1];
                if (_world.ExistsVehicle(c)) cargo = c;
            }
            if (cargo == null)
            {
                foreach (var veh in convoy.Vehicles)
                {
                    if (_world.IsAliveVehicle(veh)) { cargo = veh; break; }
                }
            }
            var anchor = cargo != null ? _world.VehiclePos(cargo) : convoy.Target;
            float playerDist = (float)anchor.DistanceTo(playerPos);
            if (!convoy.BlipRevealed && ConvoyEventPolicy.ShouldRevealBlip(playerDist, tuning.RevealM))
            {
                convoy.SetBlipRevealed(true);
                var revealed = _world.CreateCargoBlip(cargo);
                if (revealed != null) convoy.AddBlip(revealed);
            }
            if (hostile.BlipEnabled && convoy.BlipRevealed) EnsureEscortBlips(convoy, cargo);
            UpdateHostileBlips(convoy, hostile);
            if (convoy.Phase == 0)
            {
                if (ConvoyEventPolicy.ShouldAlert(playerDist, tuning.DetectM))
                {
                    convoy.SetPhase(1);
                    if (!convoy.BlipRevealed)
                    {
                        convoy.SetBlipRevealed(true);
                        var alerted = _world.CreateCargoBlip(cargo);
                        if (alerted != null) convoy.AddBlip(alerted);
                    }
                    foreach (var ped in convoy.Peds) _world.DismountPed(ped);
                    _world.Notify(_config.NotifyAlert);
                    _world.Cue("ERROR", GameAudio.FrontendSet);
                    _context.Logger.Info("Event: convoy alerted by player.");
                }
                else
                {
                    var routes = ConvoyRoutePolicy.Routes();
                    int routeIdx = convoy.RouteIndex;
                    if (routeIdx >= 0 && routeIdx < routes.Length)
                    {
                        var route = routes[routeIdx];
                        if (convoy.WaypointIndex < 0 || convoy.WaypointIndex >= route.Length)
                        {
                            _context.Logger.Info("Event: convoy escaped at route end.");
                            _world.Notify(_config.NotifyEscaped);
                            return true;
                        }
                        var wp = route[convoy.WaypointIndex];
                        var cp = cargo != null ? _world.VehiclePos(cargo) : convoy.Target;
                        bool arrived = cargo != null && ConvoyRoutePolicy.HasArrived(
                            cp.X - wp.X, cp.Y - wp.Y, tuning.WaypointRadius);
                        if (arrived)
                        {
                            int next = ConvoyRoutePolicy.Advance(convoy.WaypointIndex, route.Length);
                            if (next < 0)
                            {
                                _context.Logger.Info("Event: convoy escaped at route end.");
                                _world.Notify(_config.NotifyEscaped);
                                return true;
                            }
                            convoy.SetWaypointIndex(next);
                            wp = route[next];
                        }
                        convoy.SetTarget(wp);
                        if (ConvoyEventPolicy.IsRetaskDue(nowMs, convoy.LastRetaskMs, tuning.RetaskMs))
                        {
                            convoy.SetLastRetaskMs(nowMs);
                            RetaskDrivers(convoy, wp);
                        }
                    }
                    return false;
                }
            }
            if (_world.IsVehicleGone(cargo))
            {
                if (convoy.Phase == 1)
                {
                    convoy.SetPhase(2);
                    if (_config.CargoBlastNoiseRadius > 0) _world.BlastNoise(anchor, _config.CargoBlastNoiseRadius);
                    _world.Notify(_config.NotifyCargo);
                    _context.Logger.Info("Event: convoy cargo destroyed, zombies may converge.");
                }
            }
            if (GameClock.ElapsedMs(nowMs, convoy.LastCombatMs) < _config.CombatRetaskMs) return false;
            convoy.SetLastCombatMs(nowMs);
            var target = _world.GetPlayerPed();
            if (target == null) return false;
            foreach (var ped in convoy.Peds)
            {
                if (!_world.IsAlivePed(ped)) continue;
                if (_world.IsInVehicle(ped)) continue;
                _world.CombatPed(ped, target);
            }
            return false;
        }

        private void RetaskDrivers(Convoy convoy, WorldPosition dest)
        {
            foreach (var veh in convoy.Vehicles)
            {
                if (!_world.IsAliveVehicle(veh)) continue;
                var driver = _world.GetDriver(veh);
                if (!_world.IsAlivePed(driver)) continue;
                if (!HostileMotorizedPolicy.ShouldDrive(true, _world.IsInCombat(driver))) continue;
                _world.DriveTo(driver, veh, dest, _config.Speed);
            }
        }

        private void ApplyDeleteRange(Convoy convoy, HostileMotorizedTuning hostile, WorldPosition playerPos)
        {
            float maxRange = HostileMotorizedPolicy.ClampDeleteRangeM(hostile.DeleteRangeM);
            if (maxRange <= 0f) return;
            for (int i = convoy.Peds.Count - 1; i >= 0; i--)
            {
                var ped = convoy.Peds[i];
                if (!_world.IsAlivePed(ped)) continue;
                if (_world.IsInVehicle(ped)) continue;
                float dist = (float)_world.PedPos(ped).DistanceTo(playerPos);
                if (!HostileMotorizedPolicy.ShouldDeleteByRange(dist, maxRange)) continue;
                convoy.RemoveLeader(ped);
                _world.ReleaseHostileGroup(ped);
                var blip = convoy.RemovePedAt(i);
                if (blip != null) _world.DeleteBlip(blip);
                _world.ReleasePed(ped);
            }
        }

        private void EnsureEscortBlips(Convoy convoy, Vehicle cargo)
        {
            if (convoy.EscortBlipsCreated) return;
            convoy.MarkEscortBlipsCreated();
            foreach (var veh in convoy.Vehicles)
            {
                if (ReferenceEquals(veh, cargo)) continue;
                if (!_world.IsAliveVehicle(veh)) continue;
                var blip = _world.CreateHostileVehicleBlip(veh);
                if (blip != null) convoy.AddEscortBlip(veh, blip);
            }
        }

        private void UpdateHostileBlips(Convoy convoy, HostileMotorizedTuning hostile)
        {
            if (!hostile.BlipEnabled) return;
            foreach (var entry in convoy.EscortBlips)
            {
                if (entry == null || entry.Blip == null) continue;
                Vehicle veh = entry.Vehicle;
                var driver = _world.IsAliveVehicle(veh) ? _world.GetDriver(veh) : null;
                _world.SetBlipAlpha(entry.Blip,
                    HostileMotorizedPolicy.VehicleBlipAlpha(_world.IsAlivePed(driver)));
            }
            int count = Math.Min(convoy.Peds.Count, convoy.PedBlips.Count);
            for (int i = 0; i < count; i++)
            {
                var blip = convoy.PedBlips[i];
                if (blip == null) continue;
                var ped = convoy.Peds[i];
                int alpha = convoy.BlipRevealed
                    ? HostileMotorizedPolicy.PedBlipAlpha(_world.IsInVehicle(ped), !_world.IsAlivePed(ped))
                    : 0;
                _world.SetBlipAlpha(blip, alpha);
            }
        }

        private void ReleaseConvoy(Convoy convoy)
        {
            foreach (var leader in convoy.Leaders)
            {
                try { _world.ReleaseHostileGroup(leader); }
                catch { }
            }
            foreach (var blip in convoy.Blips)
            {
                try { _world.DeleteBlip(blip); }
                catch { }
            }
            foreach (var blip in convoy.PedBlips)
            {
                if (blip == null) continue;
                try { _world.DeleteBlip(blip); }
                catch { }
            }
            foreach (var ped in convoy.Peds)
            {
                try { _world.ReleasePed(ped); }
                catch { }
            }
            foreach (var veh in convoy.Vehicles)
            {
                try { _world.DeleteVehicle(veh); }
                catch { }
            }
        }
    }
}
