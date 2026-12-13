using System;
using Extinction.Core;
using GTA;

namespace Extinction.World.Events
{
    /// <summary>
    /// Staged expiry for a supply drop: the signal dies immediately (smoke,
    /// blips, crate and loot spot are removed as "recovered"), but the
    /// surviving escort boards the Jeep and drives off instead of being
    /// deleted in front of the player. All game access goes through
    /// <see cref="ISupplyDropWorld"/>.
    /// </summary>
    internal sealed class AirdropEvac
    {
        /// <summary>Re-task period: survivor AI may reclaim the crew near the player.</summary>
        private const long RetaskEveryMs = 20000;

        private static readonly VehicleSeat[] Seats = new VehicleSeat[]
        {
            VehicleSeat.Driver,
            VehicleSeat.Passenger,
            VehicleSeat.LeftRear,
            VehicleSeat.RightRear
        };

        private readonly GameContext _context;
        private readonly SupplyDropConfig _config;
        private readonly ISupplyDropWorld _world;

        public AirdropEvac(GameContext context, SupplyDropConfig config, ISupplyDropWorld world)
        {
            _context = context ?? throw new ArgumentNullException(nameof(context));
            _config = config ?? throw new ArgumentNullException(nameof(config));
            _world = world ?? throw new ArgumentNullException(nameof(world));
        }

        /// <summary>
        /// Stages the evacuation. Returns false when there is no escort left,
        /// so the caller falls back to instant cleanup.
        /// </summary>
        public bool Start(AirdropDropState drop, WorldPosition playerPos, long nowMs)
        {
            try
            {
                Ped firstAlive = null;
                foreach (var ped in drop.Peds)
                {
                    if (_world.IsAlivePed(ped)) { firstAlive = ped; break; }
                }
                Vehicle jeep = null;
                foreach (var veh in drop.Vehicles)
                {
                    if (_world.IsAliveVehicle(veh)) { jeep = veh; break; }
                }
                _world.Notify(_config.NotifyExpired);
                if (firstAlive == null || jeep == null)
                {
                    _context.Logger.Info("Event: supply drop expired with no escort to stage.");
                    return false;
                }
                _world.StopSmoke(drop.Crate, drop.SmokeHandle);
                drop.SmokeHandle = -1;
                if (drop.Crate != null)
                {
                    if (_world.ExistsProp(drop.Crate)) _world.DeleteProp(drop.Crate);
                    drop.Crate = null;
                }
                if (drop.Chute != null)
                {
                    if (_world.ExistsProp(drop.Chute)) _world.DeleteProp(drop.Chute);
                    drop.Chute = null;
                }
                if (drop.FlareProp != null)
                {
                    if (_world.ExistsProp(drop.FlareProp)) _world.DeleteProp(drop.FlareProp);
                    drop.FlareProp = null;
                }
                if (drop.Blip != null)
                {
                    _world.DeleteBlip(drop.Blip);
                    drop.Blip = null;
                }
                foreach (var blip in drop.ExtraBlips)
                {
                    _world.DeleteBlip(blip);
                }
                drop.ExtraBlips.Clear();
                try { if (!string.IsNullOrEmpty(drop.SpotName)) _world.RemoveSpot(drop.SpotName); } catch { }
                AirdropPolicy.EvacDestination(drop.Target.X, drop.Target.Y,
                    playerPos.X, playerPos.Y, _config.EvacDriveM,
                    out float dx, out float dy);
                drop.EvacDestX = dx;
                drop.EvacDestY = dy;
                drop.EvacUntilMs = nowMs + _config.EvacTimeoutMs;
                drop.ExpireMs = drop.EvacUntilMs;
                drop.LastRetaskMs = 0;
                drop.Phase = AirdropPhase.Evac;
                Board(drop, jeep);
                _context.Logger.Info("Event: supply drop expired; escort evacuating to ({0:F0},{1:F0}).", dx, dy);
                return true;
            }
            catch (Exception ex) { _context.Logger.Debug("Drop evac start failed: {0}", ex.Message); return false; }
        }

        /// <summary>
        /// Drives the escort until the Jeep is far enough from the crate or the
        /// evacuation times out. Returns true when the event must be cleaned up.
        /// </summary>
        public bool Update(AirdropDropState drop, long nowMs)
        {
            try
            {
                Vehicle jeep = null;
                foreach (var veh in drop.Vehicles)
                {
                    if (_world.IsAliveVehicle(veh)) { jeep = veh; break; }
                }
                if (jeep == null)
                {
                    _context.Logger.Info("Event: evacuation ride lost; cleaning up.");
                    return true;
                }
                var jp = _world.VehiclePos(jeep);
                float jdist = AirdropPolicy.Distance2D(jp.X, jp.Y, drop.Target.X, drop.Target.Y);
                if (AirdropPolicy.ShouldFinishEvac(jdist, nowMs, drop.EvacUntilMs, _config.EvacFinishM))
                {
                    _context.Logger.Info("Event: escort evacuated ({0:F0}m out); cleaning up.", jdist);
                    return true;
                }
                if (GameClock.HasElapsed(nowMs, drop.LastRetaskMs, RetaskEveryMs))
                {
                    drop.LastRetaskMs = nowMs;
                    float destZ = drop.Target.Z;
                    try { destZ = _world.GroundClamp(drop.EvacDestX, drop.EvacDestY, drop.Target.Z).Z; } catch { }
                    var dest = new WorldPosition(drop.EvacDestX, drop.EvacDestY, destZ);
                    bool driving = false;
                    foreach (var ped in drop.Peds)
                    {
                        try
                        {
                            if (!_world.IsAlivePed(ped)) continue;
                            Vehicle cur = _world.CurrentVehicle(ped);
                            if (cur != null && _world.ExistsVehicle(cur) && cur == jeep)
                            {
                                if (!driving)
                                {
                                    driving = true;
                                    _world.DriveTo(ped, jeep, dest, 25f);
                                }
                                continue;
                            }
                            if (cur != null && _world.ExistsVehicle(cur)) continue;
                            _world.EnterVehicle(ped, jeep, VehicleSeat.Any);
                        }
                        catch { }
                    }
                }
                return false;
            }
            catch (Exception ex) { _context.Logger.Debug("Drop evac update failed: {0}", ex.Message); return false; }
        }

        private void Board(AirdropDropState drop, Vehicle jeep)
        {
            int seat = 0;
            foreach (var ped in drop.Peds)
            {
                try
                {
                    if (!_world.IsAlivePed(ped)) continue;
                    Vehicle cur = _world.CurrentVehicle(ped);
                    if (cur != null && _world.ExistsVehicle(cur)) continue;
                    var target = seat < Seats.Length ? Seats[seat] : VehicleSeat.Any;
                    seat++;
                    _world.EnterVehicle(ped, jeep, target);
                }
                catch { }
            }
        }
    }
}
