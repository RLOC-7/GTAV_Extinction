using System;
using System.Collections.Generic;
using Extinction.Core;
using GTA;

namespace Extinction.World.Events
{
    /// <summary>
    /// Hunters: a motorized bandit squad that drives to the player, dismounts
    /// on arrival and assaults on foot, dissolving when wiped or outrun. One
    /// squad at a time. Stateful event — owns its squads (car + crew + blip +
    /// phase + expiry) across ticks. Logic moved verbatim from the scheduler;
    /// game access flows through <see cref="IHuntersWorld"/>.
    /// </summary>
    public sealed class HuntersEvent : ITickableWorldEvent
    {
        private static readonly VehicleSeat[] CrewSeats = new VehicleSeat[]
        {
            VehicleSeat.Driver,
            VehicleSeat.Passenger,
            VehicleSeat.LeftRear,
            VehicleSeat.RightRear
        };

        private sealed class Squad
        {
            public WorldPosition Target { get; private set; }
            private readonly List<Vehicle> _vehicles = new List<Vehicle>();
            private readonly List<Ped> _peds = new List<Ped>();
            private readonly List<Blip> _blips = new List<Blip>();
            private readonly List<Blip> _pedBlips = new List<Blip>();
            public int Phase { get; private set; }
            public long ExpireMs { get; private set; }
            public long LastRetaskMs { get; private set; }
            public Blip VehicleBlip { get; private set; }
            public Ped Leader { get; private set; }

            public IReadOnlyList<Vehicle> Vehicles => _vehicles;
            public IReadOnlyList<Ped> Peds => _peds;
            public IReadOnlyList<Blip> Blips => _blips;
            public IReadOnlyList<Blip> PedBlips => _pedBlips;

            public void SetTarget(WorldPosition target) => Target = target;
            public void SetPhase(int phase) => Phase = phase;
            public void SetExpireMs(long ms) => ExpireMs = ms;
            public void SetLastRetaskMs(long ms) => LastRetaskMs = ms;
            public void SetLeader(Ped leader) => Leader = leader;
            public void SetVehicleBlip(Blip blip) { VehicleBlip = blip; if (blip != null) _blips.Add(blip); }
            public void AddVehicle(Vehicle veh) => _vehicles.Add(veh);
            public void AddPed(Ped ped) => _peds.Add(ped);
            public void AddPedBlip(Blip blip) => _pedBlips.Add(blip);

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
        }

        private readonly GameContext _context;
        private readonly HuntersConfig _config;
        private readonly Random _rng;
        private readonly IHuntersWorld _world;
        private readonly List<Squad> _squads = new List<Squad>();

        public HuntersEvent(GameContext context, HuntersConfig config, Random rng, IHuntersWorld world)
        {
            _context = context ?? throw new ArgumentNullException(nameof(context));
            _config = config ?? throw new ArgumentNullException(nameof(config));
            _rng = rng ?? throw new ArgumentNullException(nameof(rng));
            _world = world ?? throw new ArgumentNullException(nameof(world));
        }

        public WorldEventType Type => WorldEventType.Hunters;

        /// <summary>Live squads (for status reporting; at most one).</summary>
        public int ActiveCount => _squads.Count;

        public bool Fire(Ped player, WorldPosition playerPos, long nowMs)
        {
            if (_squads.Count > 0)
            {
                _context.Logger.Debug("Hunters skipped: squad already active.");
                return false;
            }
            if (!_world.HasSurvivors) return false;
            var tuning = _world.GetFireTuning();
            var hostile = _world.GetHostileTuning();
            var ring = _world.RingPoint(playerPos, tuning.RingMin, tuning.RingMax);
            if (ring == null) return false;
            var ground = _world.SnapForVehicle(ring.Value, playerPos.Z);
            string[] carModels = _config.CarModels.Length > 0 ? _config.CarModels : new[] { "BLISTA" };
            var veh = _world.SpawnVehicle(_world.PickCarModel(carModels), ground, _world.PickHeading());
            if (veh == null) return false;
            _world.MakeMission(veh);
            var squad = new Squad();
            squad.SetTarget(playerPos);
            squad.SetExpireMs(nowMs + tuning.LifeMs);
            squad.SetLastRetaskMs(nowMs);
            squad.AddVehicle(veh);
            var blip = _world.CreateVehicleBlip(veh);
            if (blip != null) squad.SetVehicleBlip(blip);
            int want = HuntersPolicy.SquadSize(_rng.NextDouble(), tuning.SquadMin, tuning.SquadMax);
            int boarded = 0;
            foreach (var seat in CrewSeats)
            {
                if (boarded >= want) break;
                if (!_world.IsSeatFree(veh, seat)) continue;
                var p = _world.RingPoint(ground, 2f, 5f) ?? ground;
                var hunter = _world.SpawnHunter(p);
                if (hunter == null) continue;
                _world.MakeMission(hunter);
                squad.AddPed(hunter);
                if (_world.BoardPed(hunter, veh, seat)) boarded++;
            }
            var driver = _world.GetDriver(veh);
            if (driver == null)
            {
                ReleaseSquad(squad);
                return false;
            }
            squad.SetLeader(driver);
            int groupMax = HostileMotorizedPolicy.ClampPedGroupMax(hostile.PedGroupMax);
            if (groupMax > 0) _world.BindHostileGroup(driver, squad.Peds, groupMax);
            if (hostile.BlipEnabled)
            {
                for (int i = 0; i < squad.Peds.Count; i++)
                    squad.AddPedBlip(_world.CreatePedBlip(squad.Peds[i]));
                UpdateHostileBlips(squad, hostile, veh);
            }
            _world.DriveTo(driver, veh, playerPos, _config.Speed);
            _squads.Add(squad);
            _context.Logger.Info("Event: hunters squad ({0} boarded) converging on player.", boarded);
            _world.Notify(_config.NotifyAlert);
            return true;
        }

        /// <summary>
        /// Advances all squads: expires the old, dissolves the wiped/outrun,
        /// drives the rest at the player until they arrive and dismount.
        /// </summary>
        public void Update(Ped player, WorldPosition playerPos, long nowMs)
        {
            for (int i = _squads.Count - 1; i >= 0; i--)
            {
                var squad = _squads[i];
                if (EventPolicy.IsExpired(nowMs, squad.ExpireMs))
                {
                    ReleaseSquad(squad);
                    _squads.RemoveAt(i);
                    continue;
                }
                if (UpdateSquad(squad, player, playerPos, nowMs))
                {
                    ReleaseSquad(squad);
                    _squads.RemoveAt(i);
                }
            }
        }

        /// <summary>Releases every squad (scheduler shutdown).</summary>
        public void Reset()
        {
            foreach (var squad in _squads) ReleaseSquad(squad);
            _squads.Clear();
        }

        /// <summary>Drives the squad at the player; true when the hunt ends.</summary>
        private bool UpdateSquad(Squad squad, Ped player, WorldPosition playerPos, long nowMs)
        {
            var tuning = _world.GetUpdateTuning();
            var hostile = _world.GetHostileTuning();
            ApplyDeleteRange(squad, hostile, playerPos);
            int alive = 0;
            foreach (var ped in squad.Peds)
            {
                if (_world.IsAlivePed(ped)) alive++;
            }
            Vehicle veh = null;
            foreach (var v in squad.Vehicles)
            {
                if (_world.IsAliveVehicle(v)) { veh = v; break; }
            }
            var anchor = veh != null ? _world.VehiclePos(veh) : playerPos;
            if (HuntersPolicy.ShouldDissolve((float)anchor.DistanceTo(playerPos), tuning.DissolveDistance, alive))
            {
                _context.Logger.Info("Event: hunters dissolved (alive={0}).", alive);
                return true;
            }
            UpdateHostileBlips(squad, hostile, veh);
            if (squad.Phase == 0)
            {
                var vp = veh != null ? _world.VehiclePos(veh) : playerPos;
                bool arrived = veh == null
                    || HuntersPolicy.HasArrived(vp.X - playerPos.X, vp.Y - playerPos.Y, tuning.ArriveRadius);
                if (arrived)
                {
                    squad.SetPhase(1);
                    foreach (var ped in squad.Peds) _world.LeaveVehicle(ped);
                    _world.Notify(_config.NotifyArrived);
                    _context.Logger.Info("Event: hunters arrived, assaulting on foot.");
                }
                else if (HuntersPolicy.RetaskDue(nowMs, squad.LastRetaskMs, tuning.RetaskMs))
                {
                    squad.SetLastRetaskMs(nowMs);
                    var driver = veh != null ? _world.GetDriver(veh) : null;
                    if (!_world.IsAlivePed(driver))
                    {
                        squad.SetPhase(1);
                    }
                    else if (HostileMotorizedPolicy.ShouldDrive(true, _world.IsInCombat(driver)))
                    {
                        _world.DriveTo(driver, veh, playerPos, _config.Speed);
                    }
                }
            }
            return false;
        }

        private void ApplyDeleteRange(Squad squad, HostileMotorizedTuning hostile, WorldPosition playerPos)
        {
            float maxRange = HostileMotorizedPolicy.ClampDeleteRangeM(hostile.DeleteRangeM);
            if (maxRange <= 0f) return;
            for (int i = squad.Peds.Count - 1; i >= 0; i--)
            {
                var ped = squad.Peds[i];
                if (!_world.IsAlivePed(ped)) continue;
                if (_world.IsInVehicle(ped)) continue;
                float dist = (float)_world.PedPos(ped).DistanceTo(playerPos);
                if (!HostileMotorizedPolicy.ShouldDeleteByRange(dist, maxRange)) continue;
                if (ReferenceEquals(ped, squad.Leader)) squad.SetLeader(null);
                _world.ReleaseHostileGroup(ped);
                var blip = squad.RemovePedAt(i);
                if (blip != null) _world.DeleteBlip(blip);
                _world.ReleasePed(ped);
            }
        }

        private void UpdateHostileBlips(Squad squad, HostileMotorizedTuning hostile, Vehicle veh)
        {
            if (!hostile.BlipEnabled) return;
            if (squad.VehicleBlip != null)
            {
                var driver = veh != null ? _world.GetDriver(veh) : null;
                _world.SetBlipAlpha(squad.VehicleBlip,
                    HostileMotorizedPolicy.VehicleBlipAlpha(_world.IsAlivePed(driver)));
            }
            int count = Math.Min(squad.Peds.Count, squad.PedBlips.Count);
            for (int i = 0; i < count; i++)
            {
                var blip = squad.PedBlips[i];
                if (blip == null) continue;
                var ped = squad.Peds[i];
                _world.SetBlipAlpha(blip, HostileMotorizedPolicy.PedBlipAlpha(
                    _world.IsInVehicle(ped), !_world.IsAlivePed(ped)));
            }
        }

        private void ReleaseSquad(Squad squad)
        {
            if (squad.Leader != null)
            {
                try { _world.ReleaseHostileGroup(squad.Leader); }
                catch { }
            }
            foreach (var blip in squad.Blips)
            {
                try { _world.DeleteBlip(blip); }
                catch { }
            }
            foreach (var blip in squad.PedBlips)
            {
                if (blip == null) continue;
                try { _world.DeleteBlip(blip); }
                catch { }
            }
            foreach (var ped in squad.Peds)
            {
                try { _world.ReleasePed(ped); }
                catch { }
            }
            foreach (var veh in squad.Vehicles)
            {
                try { _world.DeleteVehicle(veh); }
                catch { }
            }
        }
    }
}
