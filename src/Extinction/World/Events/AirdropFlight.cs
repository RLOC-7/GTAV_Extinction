using System;
using Extinction.Core;
using GTA;
using GTA.Math;

namespace Extinction.World.Events
{
    /// <summary>
    /// Kinematic side of a supply drop: guiding the Titan along its announced
    /// route, retiring it past the far edge and stepping the crate down under
    /// gravity. Physics is never simulated outside the streaming bubble, so
    /// the aircraft is snapped by elapsed time (with terrain following) and
    /// the crate falls on its own integration. Game access goes through
    /// <see cref="ISupplyDropWorld"/>; the rules live in
    /// <see cref="AirdropPolicy"/> and <see cref="SupplyDropPolicy"/>.
    /// Drop state is read through the encapsulated
    /// <see cref="AirdropDropState"/> properties.
    /// </summary>
    internal sealed class AirdropFlight
    {
        private readonly GameContext _context;
        private readonly SupplyDropConfig _config;
        private readonly ISupplyDropWorld _world;

        public AirdropFlight(GameContext context, SupplyDropConfig config, ISupplyDropWorld world)
        {
            _context = context ?? throw new ArgumentNullException(nameof(context));
            _config = config ?? throw new ArgumentNullException(nameof(config));
            _world = world ?? throw new ArgumentNullException(nameof(world));
        }

        /// <summary>
        /// Kinematic route guidance: the Titan is snapped along its straight
        /// route by elapsed time, then given matching velocity/heading.
        /// Physics is never simulated outside the streaming bubble, so
        /// velocity-only guidance left the plane frozen at spawn.
        /// </summary>
        public void Advance(AirdropDropState drop, long nowMs)
        {
            try
            {
                Vehicle plane = drop.Vehicles.Count > 0 ? drop.Vehicles[0] : null;
                if (!_world.ExistsVehicle(plane)) return;
                float elapsedSec = Math.Max(0f, GameClock.ElapsedMs(nowMs, drop.FlyStartMs) / 1000f);
                float travel = AirdropPolicy.RouteTravel(_config.FlybySpeed, elapsedSec);
                float x = drop.RouteStartX + drop.FlyDirX * travel;
                float y = drop.RouteStartY + drop.FlyDirY * travel;
                // Terrain following: never fly below ground + clearance,
                // or the Titan crosses hillsides and releases inside rock.
                float z = drop.RouteStartZ;
                try
                {
                    var tp = _world.PlanePos(plane);
                    var tg = _world.OutdoorGround(tp.X, tp.Y, tp.Z) ?? _world.Ground(tp.X, tp.Y, tp.Z);
                    if (tg != null) z = AirdropPolicy.FlySafeZ(drop.RouteStartZ, tg.Value.Z, true, _config.FlyClearanceM);
                }
                catch { }
                if (!_world.SetEntityPos(plane, new Vector3(x, y, z))) return;
                _world.SetPlaneVelocity(plane, drop.FlyVelocity.X, drop.FlyVelocity.Y);
                _world.KeepEngineOn(plane, _config.FlybySpeed);
            }
            catch (Exception ex) { _context.Logger.Debug("Drop flyby advance failed: {0}", ex.Message); }
        }

        /// <summary>
        /// Keeps the Titan flying straight past the target after release
        /// (end-to-end dispatch route) and despawns it past the far edge
        /// or on timeout. No-op once cleaned.
        /// </summary>
        public void Exit(AirdropDropState drop, long nowMs)
        {
            try
            {
                if (drop.Pilot == null) return;
                Vehicle plane = drop.Vehicles.Count > 0 ? drop.Vehicles[0] : null;
                bool planeGone = true;
                try { planeGone = !_world.ExistsVehicle(plane); } catch { planeGone = true; }
                bool timedOut = SupplyDropPolicy.FlybyTimedOut(nowMs, drop.FlyStartMs, _config.FlybyTimeoutMs);
                if (!planeGone && !timedOut)
                {
                    Advance(drop, nowMs);
                    bool pastEdge = false;
                    try
                    {
                        var pp = _world.PlanePos(plane);
                        pastEdge = AirdropPolicy.PassedRouteLimit(
                            pp.X, pp.Y, drop.Target.X, drop.Target.Y,
                            drop.FlyVelocity.X, drop.FlyVelocity.Y, _config.FlybyDistance);
                    }
                    catch { }
                    if (!pastEdge) return;
                }
                if (plane != null && _world.ExistsVehicle(plane)) _world.DeleteVehicle(plane);
                if (drop.Pilot != null && _world.ExistsPed(drop.Pilot)) _world.DeletePed(drop.Pilot);
                drop.SetPilot(null);
                try { if (plane != null) drop.RemoveVehicle(plane); } catch { }
                _context.Logger.Debug("Event: supply drop flyby exited.");
            }
            catch (Exception ex) { _context.Logger.Debug("Drop flyby exit failed: {0}", ex.Message); }
        }

        /// <summary>
        /// Steps the crate down one frame. Returns true when it reached the
        /// ground (or must stop for landing validation).
        /// </summary>
        public bool Fall(AirdropDropState drop, Ped player, long nowMs)
        {
            if (drop.Crate == null || !_world.ExistsProp(drop.Crate))
            {
                return false;
            }
            // Blind probes are only trustworthy with collision loaded
            // (player near); far away the area may not be streamed, so the
            // descent continues on the legacy fallback instead of aborting.
            bool collisionLoaded = false;
            try
            {
                if (_world.IsAlivePed(player) && drop.Crate != null && _world.ExistsProp(drop.Crate))
                {
                    var pp = _world.PlayerPos(player);
                    var cp = _world.PropPos(drop.Crate);
                    collisionLoaded = AirdropPolicy.Within2D(pp.X, pp.Y, cp.X, cp.Y, AirdropPolicy.CollisionReadyRadiusM);
                }
            }
            catch { }
            float dt = Math.Max(0.05f, Math.Min(2f, GameClock.ElapsedMs(nowMs, drop.LastPhysMs) / 1000f));
            drop.SetLastPhysMs(nowMs);
            if (_config.Smoke && drop.SmokeHandle == -2)
            {
                _world.RestartFire(drop.Crate);
            }
            Vector3 pos;
            try { pos = _world.PropPos(drop.Crate); } catch { return false; }
            Vector3 vel = drop.CrateVelocity;
            long elapsed = GameClock.ElapsedMs(nowMs, drop.FallStartMs);
            // Swept ground: probe at step start AND end, using the crate's
            // current height as the probe reference (not the target Z).
            // Hillsides rise between probes, and a blind probe must stop the
            // descent for validation instead of tunneling through rock.
            float startGround = DropGround.ProbeFallGround(_world, pos.X, pos.Y, pos.Z, out _);
            float stepDt = SupplyDropPolicy.ClampFallDt(dt, -vel.Z, pos.Z - startGround, _config.MaxFallStepM);
            bool landed;
            SupplyDropPolicy.FallStep(ref pos, ref vel, stepDt, elapsed,
                _config.Gravity, _config.TerminalVelocity, _config.ChuteDelayMs,
                _config.WindX, _config.WindY, startGround, out landed);
            float endGround = DropGround.ProbeFallGround(_world, pos.X, pos.Y, pos.Z, out bool endValid);
            if (!endValid && collisionLoaded)
            {
                // Unprobable terrain under loaded collision: stop here and
                // let landing validation decide instead of tunneling.
                landed = true;
            }
            else
            {
                float swept = SupplyDropPolicy.SweptGroundZ(startGround, endGround);
                if (pos.Z <= swept)
                {
                    pos.Z = swept;
                    landed = true;
                }
            }
            // Safety: never trust a blind "landed" when the ground under the
            // crate couldn't be probed and collision isn't loaded — the crate
            // would end up in limbo (floating or buried). Fall back to let
            // LandPackage validate on the next pass when the player is near.
            if (landed && !endValid && !collisionLoaded)
            {
                float probeGround = DropGround.ProbeFallGround(_world, pos.X, pos.Y, pos.Z, out bool probeValid);
                if (!probeValid || Math.Abs(pos.Z - probeGround) > 2f)
                {
                    landed = false;
                }
            }
            drop.SetCrateVelocity(vel);
            _world.SetPropPos(drop.Crate, pos);
            if (drop.Chute != null && _world.ExistsProp(drop.Chute))
            {
                _world.SetPropPos(drop.Chute, new Vector3(pos.X, pos.Y, pos.Z + 3f));
            }
            return landed;
        }
    }
}
