using System;
using Extinction.Core;
using GTA;
using GTA.Math;
using GTA.Native;

namespace Extinction.World
{
    /// <summary>
    /// Creates and configures the aircraft used by the supply-drop flyby.
    /// Route state is written to ActiveEvent so the existing update flow
    /// continues to own the aircraft lifecycle.
    /// </summary>
    internal sealed class AirdropAircraftSpawner
    {
        private const string PilotModel = "S_M_M_PILOT_01";

        private readonly Func<SupplyDropConfig> _getConfig;
        private readonly Random _rng;
        private readonly Func<string, WorldPosition, float, Vehicle> _spawnVehicle;
        private readonly Func<string, WorldPosition, float, Ped> _spawnPed;
        private readonly Action<string> _logFailure;

        public AirdropAircraftSpawner(
            Func<SupplyDropConfig> getConfig,
            Random rng,
            Func<string, WorldPosition, float, Vehicle> spawnVehicle,
            Func<string, WorldPosition, float, Ped> spawnPed,
            Action<string> logFailure)
        {
            _getConfig = getConfig ?? throw new ArgumentNullException(nameof(getConfig));
            _rng = rng ?? throw new ArgumentNullException(nameof(rng));
            _spawnVehicle = spawnVehicle ?? throw new ArgumentNullException(nameof(spawnVehicle));
            _spawnPed = spawnPed ?? throw new ArgumentNullException(nameof(spawnPed));
            _logFailure = logFailure;
        }

        public bool SpawnFlyby(ActiveEvent active, WorldPosition target, float? aircraftHeading)
        {
            if (active == null) throw new ArgumentNullException(nameof(active));

            try
            {
                var config = _getConfig();
                if (config == null) throw new InvalidOperationException("Airdrop configuration is unavailable.");

                float dx;
                float dy;
                if (aircraftHeading.HasValue)
                {
                    double rad = aircraftHeading.Value * Math.PI / 180.0;
                    dx = (float)Math.Sin(rad);
                    dy = (float)Math.Cos(rad);
                    if (dx * dx + dy * dy < 0.01f) { dx = 1f; dy = 0f; }
                }
                else
                {
                    double angle = _rng.NextDouble() * Math.PI * 2.0;
                    dx = (float)Math.Cos(angle);
                    dy = (float)Math.Sin(angle);
                }

                var start = new WorldPosition(
                    target.X - dx * config.FlybyDistance,
                    target.Y - dy * config.FlybyDistance,
                    target.Z + config.FlybyAltitude);

                var plane = _spawnVehicle(config.PlaneModel, start, 0f);
                if (plane == null) return false;

                var pilot = _spawnPed(PilotModel, start, 0f);
                if (pilot == null)
                {
                    try { plane.Delete(); } catch { }
                    return false;
                }

                try { Function.Call(Hash.SET_ENTITY_AS_MISSION_ENTITY, plane, true, true); } catch { }
                try { pilot.SetIntoVehicle(plane, VehicleSeat.Driver); } catch { }

                var fly = new Vector3(dx * config.FlybySpeed, dy * config.FlybySpeed, 0f);
                try { plane.Velocity = fly; } catch { }
                try { plane.Heading = (float)(Math.Atan2(dy, dx) * 180.0 / Math.PI); } catch { }

                active.Vehicles.Add(plane);
                active.Pilot = pilot;
                active.FlyVelocity = fly;
                active.FlyDirX = dx;
                active.FlyDirY = dy;
                active.RouteStartX = start.X;
                active.RouteStartY = start.Y;
                active.RouteStartZ = start.Z;
                active.PrevAlong = -config.FlybyDistance;
                active.PrevAlongValid = true;
                active.Prepared = false;
                return true;
            }
            catch (Exception ex)
            {
                _logFailure?.Invoke(ex.Message);
                return false;
            }
        }
    }
}
