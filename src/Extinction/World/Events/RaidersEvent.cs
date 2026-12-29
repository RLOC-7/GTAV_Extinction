using System;
using System.Collections.Generic;
using Extinction.Core;
using Extinction.Zones;
using GTA;

namespace Extinction.World.Events
{
    /// <summary>
    /// Raiders: a persistent Merryweather HQ (garrison + restocking supply
    /// crates) plus motorized raids against the player — or their shelter —
    /// that dismount and assault on arrival and end when wiped. The raid
    /// follows the uniform event contract; the HQ follows the scheduler
    /// lifecycle (StartBase/TickBase/StopBase). Logic moved verbatim from
    /// the scheduler; game access flows through <see cref="IRaidersWorld"/>.
    /// </summary>
    public sealed class RaidersEvent : ITickableWorldEvent
    {
        private static readonly VehicleSeat[] CrewSeats = new VehicleSeat[]
        {
            VehicleSeat.Driver,
            VehicleSeat.Passenger,
            VehicleSeat.LeftRear,
            VehicleSeat.RightRear
        };

        private sealed class Raid
        {
            private readonly List<Vehicle> _vehicles = new List<Vehicle>();
            private readonly List<Ped> _peds = new List<Ped>();
            private readonly List<Blip> _blips = new List<Blip>();
            private readonly List<Blip> _pedBlips = new List<Blip>();

            public WorldPosition Target { get; private set; }
            public IReadOnlyList<Vehicle> Vehicles => _vehicles;
            public IReadOnlyList<Ped> Peds => _peds;
            public IReadOnlyList<Blip> Blips => _blips;
            public IReadOnlyList<Blip> PedBlips => _pedBlips;
            public int Phase { get; private set; }
            public long ExpireMs { get; private set; }
            public long LastCombatMs { get; private set; }
            public long LastRetaskMs { get; private set; }
            public Blip VehicleBlip { get; private set; }
            public Ped Leader { get; private set; }

            public void SetTarget(WorldPosition target) => Target = target;

            public void AddVehicle(Vehicle veh) => _vehicles.Add(veh);
            public void AddPed(Ped ped) => _peds.Add(ped);
            public void SetVehicleBlip(Blip blip) { VehicleBlip = blip; if (blip != null) _blips.Add(blip); }
            public void AddPedBlip(Blip blip) => _pedBlips.Add(blip);
            public void SetLeader(Ped leader) => Leader = leader;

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
            public void SetLastCombatMs(long ms) => LastCombatMs = ms;
            public void SetLastRetaskMs(long ms) => LastRetaskMs = ms;
        }

        private sealed class BaseCrate
        {
            public string SpotName;
            public string Table;
            public Prop Prop;
        }

        private readonly GameContext _context;
        private readonly RaidersConfig _config;
        private readonly Random _rng;
        private readonly IRaidersWorld _world;
        private readonly List<Raid> _raids = new List<Raid>();

        private WorldPosition? _base;
        private readonly List<Ped> _garrison = new List<Ped>();
        private readonly List<BaseCrate> _crates = new List<BaseCrate>();
        private readonly List<Blip> _baseBlips = new List<Blip>();
        private readonly Dictionary<string, Blip> _crateBlips =
            new Dictionary<string, Blip>(StringComparer.OrdinalIgnoreCase);
        private long _checkMs;

        public RaidersEvent(GameContext context, RaidersConfig config, Random rng, IRaidersWorld world)
        {
            _context = context ?? throw new ArgumentNullException(nameof(context));
            _config = config ?? throw new ArgumentNullException(nameof(config));
            _rng = rng ?? throw new ArgumentNullException(nameof(rng));
            _world = world ?? throw new ArgumentNullException(nameof(world));
        }

        public WorldEventType Type => WorldEventType.Raiders;

        /// <summary>Live raids (for status reporting; at most one).</summary>
        public int ActiveCount => _raids.Count;

        /// <summary>Builds the HQ once (scheduler init).</summary>
        public void StartBase()
        {
            try
            {
                var raw = _world.BaseConfigRaw();
                WorldPosition center;
                if (!ZonePolicy.TryParseCenter(raw ?? string.Empty, out center))
                {
                    _context.Logger.Warning("Raiders base position invalid; HQ disabled.");
                    _base = null;
                    return;
                }
                var ground = _world.OpenLanding(center.X, center.Y, center.Z);
                _base = ground;
                _context.Logger.Info("Raiders base at {0}.", ground);
                var blip = _world.CreateBaseBlip(ground);
                if (blip != null) _baseBlips.Add(blip);
                SpawnGarrison(_config.Garrison);
                foreach (var table in _config.CrateTables)
                {
                    var spotName = "RaidersBase-" + table;
                    if (!HasCrateForTable(table)) SpawnCrate(spotName, table);
                }
            }
            catch (Exception ex) { _context.Logger.Debug("Raider base failed: {0}", ex.Message); }
        }

        /// <summary>Prunes and restocks the HQ (scheduler tick).</summary>
        public void TickBase(Ped player, WorldPosition playerPos, long nowMs)
        {
            try
            {
                if (!_base.HasValue) return;
                if (!GameClock.HasElapsed(nowMs, _checkMs, _config.BaseCheckMs)) return;
                _checkMs = nowMs;
                for (int i = _garrison.Count - 1; i >= 0; i--)
                {
                    if (!_world.IsAlivePed(_garrison[i])) _garrison.RemoveAt(i);
                }
                for (int i = _crates.Count - 1; i >= 0; i--)
                {
                    var crate = _crates[i];
                    if (_world.ExistsProp(crate.Prop)) continue;
                    _crates.RemoveAt(i);
                    RemoveCrateBlip(crate.SpotName);
                    try { _world.RemoveSpot(crate.SpotName); }
                    catch (Exception ex) { _context.Logger.Debug("Raider crate spot cleanup failed: {0}", ex.Message); }
                }
                foreach (var table in _config.CrateTables)
                {
                    var spotName = "RaidersBase-" + table;
                    if (HasCrateForTable(table)) continue;
                    SpawnCrate(spotName, table);
                    break;
                }
                if (_garrison.Count >= _config.Garrison) return;
                if (!_world.ExistsPed(player)) return;
                var b = _base.Value;
                float dx = playerPos.X - b.X;
                float dy = playerPos.Y - b.Y;
                if (dx * dx + dy * dy < _config.GarrisonRespawnM * _config.GarrisonRespawnM) return;
                int missingGuards = _config.Garrison - _garrison.Count;
                SpawnGarrison(missingGuards);
                _context.Logger.Info("Event: raider base garrison restored ({0}/{1}).", _garrison.Count, _config.Garrison);
            }
            catch (Exception ex) { _context.Logger.Debug("Raider base tick failed: {0}", ex.Message); }
        }

        /// <summary>Tears the HQ down (scheduler shutdown).</summary>
        public void StopBase()
        {
            try
            {
                foreach (var p in _garrison)
                {
                    try { _world.DeletePed(p); } catch { }
                }
                _garrison.Clear();
                foreach (var c in _crates)
                {
                    try { _world.DeleteProp(c.Prop); } catch { }
                }
                _crates.Clear();
                foreach (var b in _baseBlips)
                {
                    try { _world.DeleteBlip(b); } catch { }
                }
                _baseBlips.Clear();
                foreach (var kv in _crateBlips)
                {
                    try { _world.DeleteBlip(kv.Value); } catch { }
                }
                _crateBlips.Clear();
                foreach (var table in _config.CrateTables)
                {
                    try { _world.RemoveSpot("RaidersBase-" + table); } catch { }
                }
            }
            catch { }
            _context.Logger.Debug("Raider base shut down.");
        }

        public bool Fire(Ped player, WorldPosition playerPos, long nowMs)
        {
            if (_raids.Count > 0)
            {
                _context.Logger.Debug("Raiders skipped: raid already active.");
                return false;
            }
            if (!_base.HasValue) return false;
            var home = _base.Value;
            WorldPosition dest = playerPos;
            bool invading = false;
            try
            {
                var shelter = _world.ShelterTarget();
                if (shelter != null)
                {
                    dest = shelter.Value;
                    invading = true;
                }
            }
            catch { }
            var hostile = _world.GetHostileTuning();
            var raid = new Raid();
            raid.SetExpireMs(nowMs + _config.RaidLifeMs);
            raid.SetTarget(dest);
            raid.SetPhase(0);
            raid.SetLastRetaskMs(nowMs);
            var veh = _world.SpawnVehicle(_config.Vehicle, home);
            if (veh == null) return false;
            _world.MakeMission(veh);
            raid.AddVehicle(veh);
            var vblip = _world.CreateRaidBlip(veh);
            if (vblip != null) raid.SetVehicleBlip(vblip);
            Ped driver = null;
            int boarded = 0;
            int want = RaidersPolicy.SquadSize(_rng.NextDouble(), _config.SquadMin, _config.SquadMax);
            foreach (var seat in CrewSeats)
            {
                if (boarded >= want) break;
                if (!_world.IsSeatFree(veh, seat)) continue;
                var soldier = _world.SpawnRaider(home, 0f, boarded);
                if (soldier == null) continue;
                raid.AddPed(soldier);
                if (_world.BoardPed(soldier, veh, seat))
                {
                    if (seat == VehicleSeat.Driver) driver = soldier;
                }
                boarded++;
            }
            if (driver == null) driver = _world.GetDriver(veh);
            if (driver == null)
            {
                ReleaseRaid(raid);
                return false;
            }
            raid.SetLeader(driver);
            int groupMax = HostileMotorizedPolicy.ClampPedGroupMax(hostile.PedGroupMax);
            if (groupMax > 0) _world.BindHostileGroup(driver, raid.Peds, groupMax);
            if (hostile.BlipEnabled)
            {
                for (int i = 0; i < raid.Peds.Count; i++)
                    raid.AddPedBlip(_world.CreatePedBlip(raid.Peds[i]));
                UpdateHostileBlips(raid, hostile, veh);
            }
            _world.DriveTo(driver, veh, dest, _config.RaidSpeed);
            _raids.Add(raid);
            _context.Logger.Info("Event: raiders raid from {0} to {1} ({2} boarded).", home, dest, boarded);
            _world.Notify(invading ? _config.NotifyBaseRaid : _config.NotifyRaid);
            return true;
        }

        /// <summary>Advances live raids.</summary>
        public void Update(Ped player, WorldPosition playerPos, long nowMs)
        {
            for (int i = _raids.Count - 1; i >= 0; i--)
            {
                var raid = _raids[i];
                if (EventPolicy.IsExpired(nowMs, raid.ExpireMs))
                {
                    ReleaseRaid(raid);
                    _raids.RemoveAt(i);
                    continue;
                }
                if (UpdateRaid(raid, playerPos, nowMs))
                {
                    ReleaseRaid(raid);
                    _raids.RemoveAt(i);
                }
            }
        }

        /// <summary>Releases every raid (scheduler shutdown).</summary>
        public void Reset()
        {
            foreach (var raid in _raids) ReleaseRaid(raid);
            _raids.Clear();
        }

        /// <summary>Drives the raid to its target and assaults; true when wiped.</summary>
        private bool UpdateRaid(Raid raid, WorldPosition playerPos, long nowMs)
        {
            try
            {
                var hostile = _world.GetHostileTuning();
                ApplyDeleteRange(raid, hostile, playerPos);
                bool anyAlive = false;
                foreach (var ped in raid.Peds)
                {
                    if (_world.IsAlivePed(ped)) { anyAlive = true; break; }
                }
                if (!anyAlive) return true;
                Vehicle liveVeh = null;
                foreach (var v in raid.Vehicles)
                {
                    if (_world.IsAliveVehicle(v)) { liveVeh = v; break; }
                }
                UpdateHostileBlips(raid, hostile, liveVeh);
                if (raid.Phase == 0)
                {
                    bool arrived = false;
                    bool anyVehicle = false;
                    foreach (var veh in raid.Vehicles)
                    {
                        try
                        {
                            if (!_world.IsAliveVehicle(veh)) continue;
                            anyVehicle = true;
                            var p = _world.VehiclePos(veh);
                            if (RaidersPolicy.HasArrived(p.X - raid.Target.X, p.Y - raid.Target.Y, _config.ArriveM)) { arrived = true; break; }
                        }
                        catch { }
                    }
                    // Truck lost en route: assault on foot instead of idling
                    // until expiry holding the single-raid slot.
                    if (!arrived && !anyVehicle)
                    {
                        arrived = true;
                        _context.Logger.Info("Event: raiders ride lost; assaulting on foot.");
                    }
                    if (!arrived)
                    {
                        if (liveVeh != null && GameClock.ElapsedMs(nowMs, raid.LastRetaskMs) >= _config.RetaskMs)
                        {
                            raid.SetLastRetaskMs(nowMs);
                            var driver = _world.GetDriver(liveVeh);
                            if (_world.IsAlivePed(driver)
                                && HostileMotorizedPolicy.ShouldDrive(true, _world.IsInCombat(driver)))
                            {
                                _world.DriveTo(driver, liveVeh, raid.Target, _config.RaidSpeed);
                            }
                        }
                        return false;
                    }
                    raid.SetPhase(1);
                    foreach (var ped in raid.Peds) _world.LeaveVehicle(ped);
                    _world.Notify(_config.NotifyArrived);
                    _world.Cue("ERROR", GameAudio.FrontendSet);
                    _context.Logger.Info("Event: raiders arrived, assaulting.");
                }
                if (GameClock.ElapsedMs(nowMs, raid.LastCombatMs) < _config.RetaskMs) return false;
                raid.SetLastCombatMs(nowMs);
                var target = _world.GetPlayerPed();
                if (target == null) return false;
                foreach (var ped in raid.Peds)
                {
                    if (!_world.IsAlivePed(ped)) continue;
                    if (_world.IsInVehicle(ped)) continue;
                    _world.CombatPed(ped, target);
                }
                return false;
            }
            catch (Exception ex) { _context.Logger.Debug("Raiders update failed: {0}", ex.Message); return false; }
        }

        private void ApplyDeleteRange(Raid raid, HostileMotorizedTuning hostile, WorldPosition playerPos)
        {
            float maxRange = HostileMotorizedPolicy.ClampDeleteRangeM(hostile.DeleteRangeM);
            if (maxRange <= 0f) return;
            for (int i = raid.Peds.Count - 1; i >= 0; i--)
            {
                var ped = raid.Peds[i];
                if (!_world.IsAlivePed(ped)) continue;
                if (_world.IsInVehicle(ped)) continue;
                float dist = (float)_world.PedPos(ped).DistanceTo(playerPos);
                if (!HostileMotorizedPolicy.ShouldDeleteByRange(dist, maxRange)) continue;
                if (ReferenceEquals(ped, raid.Leader)) raid.SetLeader(null);
                _world.ReleaseHostileGroup(ped);
                var blip = raid.RemovePedAt(i);
                if (blip != null) _world.DeleteBlip(blip);
                _world.ReleasePed(ped);
            }
        }

        private void UpdateHostileBlips(Raid raid, HostileMotorizedTuning hostile, Vehicle veh)
        {
            if (!hostile.BlipEnabled) return;
            if (raid.VehicleBlip != null)
            {
                var driver = veh != null ? _world.GetDriver(veh) : null;
                _world.SetBlipAlpha(raid.VehicleBlip,
                    HostileMotorizedPolicy.VehicleBlipAlpha(_world.IsAlivePed(driver)));
            }
            int count = Math.Min(raid.Peds.Count, raid.PedBlips.Count);
            for (int i = 0; i < count; i++)
            {
                var blip = raid.PedBlips[i];
                if (blip == null) continue;
                var ped = raid.Peds[i];
                _world.SetBlipAlpha(blip, HostileMotorizedPolicy.PedBlipAlpha(
                    _world.IsInVehicle(ped), !_world.IsAlivePed(ped)));
            }
        }

        private void SpawnGarrison(int count)
        {
            try
            {
                if (!_base.HasValue) return;
                var home = _base.Value;
                for (int i = 0; i < count; i++)
                {
                    try
                    {
                        var p = _world.RingPoint(home, _config.GarrisonRingMin, _config.GarrisonRingMax) ?? home;
                        var guard = _world.SpawnRaider(p, _world.PickHeading(), _garrison.Count);
                        if (guard != null) _garrison.Add(guard);
                    }
                    catch (Exception ex) { _context.Logger.Debug("Raider guard failed: {0}", ex.Message); }
                }
                _context.Logger.Info("Event: raider garrison posted ({0}).", _garrison.Count);
            }
            catch (Exception ex) { _context.Logger.Debug("Raider garrison failed: {0}", ex.Message); }
        }

        private void SpawnCrate(string spotName, string table)
        {
            try
            {
                if (!_base.HasValue) return;
                var home = _base.Value;
                RemoveCrateBlip(spotName);
                var pos = FindCrateSpot(home);
                if (pos == null)
                {
                    _context.Logger.Warning("Raider crate ({0}) aborted: no ground near base.", table);
                    return;
                }
                var crate = _world.SpawnCrate(pos.Value, _config.CrateModel);
                if (crate == null || !_world.ExistsProp(crate)) return;
                _world.SettleCrate(crate, pos.Value);
                _world.AddCrateSpot(spotName, pos.Value, _config.CrateSpotRadius, table, _world.CrateRestockMs());
                var blip = _world.AttachCrateBlip(crate, table);
                if (blip != null) _crateBlips[spotName] = blip;
                _crates.Add(new BaseCrate { SpotName = spotName, Table = table, Prop = crate });
                _context.Logger.Info("Event: raider supply crate ({0}) at {1}.", table, pos.Value);
            }
            catch (Exception ex) { _context.Logger.Debug("Raider crate failed: {0}", ex.Message); }
        }

        private WorldPosition? FindCrateSpot(WorldPosition home)
        {
            WorldPosition? best = null;
            float bestSpread = float.MaxValue;
            int tries = RaidersPolicy.ClampSettleTries(_config.CrateSettleTries);
            for (int i = 0; i < tries; i++)
            {
                WorldPosition cand;
                try { cand = _world.RingPoint(home, _config.CrateRingMin, _config.CrateRingMax) ?? home; }
                catch { cand = home; }
                var samples = DropGround.SlopeSamples(_world, cand.X, cand.Y, cand.Z);
                if (RaidersPolicy.CrateSpotValid(cand.Z, samples, _config.CrateMaxSlopeDz))
                    return cand;
                float spread = DropGround.SlopeSpread(cand.Z, samples);
                if (spread < bestSpread) { bestSpread = spread; best = cand; }
            }
            if (best != null)
                _context.Logger.Warning("Raider crate spot not flat; using flattest (spread {0:F1}m).", bestSpread);
            return best;
        }

        private void RemoveCrateBlip(string spotName)
        {
            try
            {
                Blip old;
                if (_crateBlips.TryGetValue(spotName, out old))
                {
                    _world.DeleteBlip(old);
                }
                _crateBlips.Remove(spotName);
            }
            catch { }
        }

        private bool HasCrateForTable(string table)
        {
            foreach (var crate in _crates)
            {
                if (string.Equals(crate.Table, table, StringComparison.OrdinalIgnoreCase)) return true;
            }
            return false;
        }

        private void ReleaseRaid(Raid raid)
        {
            if (raid.Leader != null)
            {
                try { _world.ReleaseHostileGroup(raid.Leader); }
                catch { }
            }
            foreach (var blip in raid.Blips)
            {
                try { _world.DeleteBlip(blip); }
                catch { }
            }
            foreach (var blip in raid.PedBlips)
            {
                if (blip == null) continue;
                try { _world.DeleteBlip(blip); }
                catch { }
            }
            foreach (var ped in raid.Peds)
            {
                try { _world.ReleasePed(ped); }
                catch { }
            }
            foreach (var veh in raid.Vehicles)
            {
                try { _world.DeleteVehicle(veh); }
                catch { }
            }
        }
    }
}
