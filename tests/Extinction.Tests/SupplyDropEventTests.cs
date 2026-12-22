using System.Collections.Generic;
using Extinction.Core;
using Extinction.Noise;
using Extinction.World;
using Extinction.World.Events;
using GTA;
using GTA.Math;
using Xunit;

namespace Extinction.Tests
{
    public class SupplyDropEventTests
    {
        private sealed class FakeWorld : ISupplyDropWorld
        {
            private static T Token<T>() where T : class
            {
                return (T)System.Runtime.Serialization.FormatterServices
                    .GetUninitializedObject(typeof(T));
            }

            public bool HasLoot = true;
            public List<AirdropLocation> Locations = new List<AirdropLocation>();
            public WorldPosition? RingResult = new WorldPosition(100f, 200f, 30f);
            public WorldPosition? RandomResult;
            public bool PlaneSpawnFails;
            public bool PilotSpawnFails;
            public bool CrateSpawnFails;
            public bool CrateGone;
            public bool Looted;
            public double HostilesChanceValue;
            public int GuardTokens = 2;
            public int HostileTokens = 2;
            public bool JeepSpawnFails;
            public Vector3 PlanePosValue = new Vector3(0f, 0f, 0f);
            public Vector3 PlaneVelValue = new Vector3(0f, 0f, 0f);
            public Vector3 CratePosValue = new Vector3(100f, 200f, 90f);
            public Vector3 ChutePosValue = new Vector3(100f, 200f, 93f);
            public Prop CrateToken;
            public Prop ChuteToken;
            public int GuardsSpawned;
            public int HostilesSpawned;
            public int VehiclesDeleted;
            public int PedsDeleted;
            public int PedsReleased;
            public int PropsDeleted;
            public int BlipsDeleted;
            public int Renames;
            public int Refunds;
            public int Noises;
            public int SmokesStarted;
            public int SmokesStopped;
            public int FlaresThrown;
            public int Toasts;
            public int Moves;
            public readonly Dictionary<string, string> Spots = new Dictionary<string, string>();
            public readonly List<string> Notified = new List<string>();
            public readonly List<string> Cues = new List<string>();

            WorldPosition IDropProbes.OpenLanding(float x, float y, float z) => new WorldPosition(x, y, 30f);
            WorldPosition? IDropProbes.Ground(float x, float y, float z) => new WorldPosition(x, y, 30f);
            WorldPosition? IDropProbes.OutdoorGround(float x, float y, float z) => new WorldPosition(x, y, 30f);
            WorldPosition IDropProbes.GroundClamp(float x, float y, float z) => new WorldPosition(x, y, 30f);
            bool IDropProbes.IsWaterAt(WorldPosition pos) => false;

            bool ISupplyDropWorld.HasLoot() => HasLoot;
            IReadOnlyList<AirdropLocation> ISupplyDropWorld.FixedLocations() => Locations;
            WorldPosition? ISupplyDropWorld.RingPoint(WorldPosition center, float minD, float maxD) => RingResult;
            WorldPosition? ISupplyDropWorld.RandomMapPoint() => RandomResult;
            string ISupplyDropWorld.NextSpotName(string prefix, long nowMs) => "test-spot";
            string ISupplyDropWorld.RegionName(WorldPosition pos) => "Zone";
            void ISupplyDropWorld.PreloadModels(string tierTable) { }

            Vehicle ISupplyDropWorld.SpawnPlane(WorldPosition start)
            {
                if (PlaneSpawnFails) return null;
                PlanePosValue = new Vector3(start.X, start.Y, start.Z);
                return Token<Vehicle>();
            }

            Ped ISupplyDropWorld.SpawnPilot(WorldPosition start)
            {
                if (PilotSpawnFails) return null;
                return Token<Ped>();
            }

            void ISupplyDropWorld.MakeMission(Entity entity) { }
            void ISupplyDropWorld.SeatPilot(Ped pilot, Vehicle plane) { }

            void ISupplyDropWorld.SetPlaneVelocity(Vehicle plane, float vx, float vy)
            {
                PlaneVelValue = new Vector3(vx, vy, 0f);
            }

            void ISupplyDropWorld.SetPlaneHeading(Vehicle plane, float heading) { }

            bool ISupplyDropWorld.SetEntityPos(Entity entity, Vector3 pos)
            {
                PlanePosValue = pos;
                return true;
            }

            Vector3 ISupplyDropWorld.PlanePos(Vehicle plane) => PlanePosValue;
            Vector3 ISupplyDropWorld.PlaneVel(Vehicle plane) => PlaneVelValue;
            void ISupplyDropWorld.KeepEngineOn(Vehicle plane, float speed) { }

            bool ISupplyDropWorld.ExistsVehicle(Vehicle veh) => veh != null;
            void ISupplyDropWorld.DeleteVehicle(Vehicle veh) => VehiclesDeleted++;
            void ISupplyDropWorld.DeletePed(Ped ped) => PedsDeleted++;
            bool ISupplyDropWorld.ExistsPed(Ped ped) => ped != null;

            List<Ped> ISupplyDropWorld.SpawnGuards(WorldPosition target)
            {
                var list = new List<Ped>();
                for (int i = 0; i < GuardTokens; i++) list.Add(Token<Ped>());
                GuardsSpawned += list.Count;
                return list;
            }

            Vehicle ISupplyDropWorld.SpawnJeep(WorldPosition target)
            {
                if (JeepSpawnFails) return null;
                return Token<Vehicle>();
            }

            double ISupplyDropWorld.HostilesChance() => HostilesChanceValue;

            List<Ped> ISupplyDropWorld.SpawnHostiles(WorldPosition target, int count)
            {
                var list = new List<Ped>();
                for (int i = 0; i < HostileTokens; i++) list.Add(Token<Ped>());
                HostilesSpawned += list.Count;
                return list;
            }

            Prop ISupplyDropWorld.SpawnCrateAt(WorldPosition pos, string[] models)
            {
                if (CrateSpawnFails) return null;
                CratePosValue = new Vector3(pos.X, pos.Y, pos.Z);
                if (CrateToken == null) CrateToken = Token<Prop>();
                return CrateToken;
            }

            bool ISupplyDropWorld.ExistsProp(Prop prop) => prop != null && !CrateGone;

            Vector3 ISupplyDropWorld.PropPos(Prop prop)
            {
                if (ChuteToken != null && ReferenceEquals(prop, ChuteToken)) return ChutePosValue;
                return CratePosValue;
            }

            void ISupplyDropWorld.SetPropPos(Prop prop, Vector3 pos)
            {
                if (ChuteToken != null && ReferenceEquals(prop, ChuteToken)) ChutePosValue = pos;
                else CratePosValue = pos;
            }

            void ISupplyDropWorld.SetCrateFrozen(Prop crate, bool frozen) { }
            void ISupplyDropWorld.SetLodDist(Prop crate, int dist) { }
            void ISupplyDropWorld.ReleaseCrateModel(Prop crate) { }

            Prop ISupplyDropWorld.SpawnChute(WorldPosition pos)
            {
                if (ChuteToken == null) ChuteToken = Token<Prop>();
                ChutePosValue = new Vector3(pos.X, pos.Y, pos.Z);
                return ChuteToken;
            }
            Prop ISupplyDropWorld.SpawnFlare(Prop crate, WorldPosition cratePos) => Token<Prop>();
            void ISupplyDropWorld.DeleteProp(Prop prop) => PropsDeleted++;

            int ISupplyDropWorld.StartSmoke(Prop crate)
            {
                SmokesStarted++;
                return 7;
            }

            void ISupplyDropWorld.StopSmoke(Prop crate, int handle) => SmokesStopped++;
            void ISupplyDropWorld.RestartFire(Prop crate) { }

            void ISupplyDropWorld.ThrowFlare(Ped player, WorldPosition target) => FlaresThrown++;

            Blip ISupplyDropWorld.CreateAreaBlip(WorldPosition ground) => Token<Blip>();
            Blip ISupplyDropWorld.AttachDropBlip(WorldPosition ground) => Token<Blip>();
            Blip ISupplyDropWorld.AttachCrateBlip(Prop crate) => Token<Blip>();
            Blip ISupplyDropWorld.AttachGuardBlip(Ped ped) => Token<Blip>();
            void ISupplyDropWorld.DeleteBlip(Blip blip) => BlipsDeleted++;

            void ISupplyDropWorld.RenameBlip(Blip blip, string name) => Renames++;

            void ISupplyDropWorld.ReleasePed(Ped ped) => PedsReleased++;

            void ISupplyDropWorld.AddSpot(string name, WorldPosition target, float radius, string table, long lifeMs, int rolls, bool oneShot, int bonusWeapons, double moddedChance)
            {
                Spots[name] = table;
            }

            void ISupplyDropWorld.MoveSpot(string name, WorldPosition target, float radius, string table, long lifeMs, int rolls, bool oneShot, int bonusWeapons, double moddedChance)
            {
                Moves++;
                Spots[name] = table;
            }

            void ISupplyDropWorld.RemoveSpot(string name) => Spots.Remove(name);

            bool ISupplyDropWorld.IsSpotAvailable(string name, long nowMs)
            {
                return Spots.ContainsKey(name) && !Looted;
            }

            void ISupplyDropWorld.EmitNoise(NoiseType type, WorldPosition pos, float radius) => Noises++;
            WorldPosition ISupplyDropWorld.PlayerPos(Ped player) => new WorldPosition(0f, 0f, 30f);
            bool ISupplyDropWorld.IsAlivePed(Ped ped) => ped != null;
            bool ISupplyDropWorld.IsAliveVehicle(Vehicle veh) => veh != null;
            public bool DroveEvac;
            public readonly Dictionary<Ped, Vehicle> Boarded = new Dictionary<Ped, Vehicle>();

            WorldPosition ISupplyDropWorld.VehiclePos(Vehicle veh)
            {
                if (DroveEvac) return new WorldPosition(1000f, 2000f, 30f);
                return new WorldPosition(100f, 200f, 30f);
            }
            Vehicle ISupplyDropWorld.CurrentVehicle(Ped ped)
            {
                Vehicle veh = null;
                if (ped != null) Boarded.TryGetValue(ped, out veh);
                return veh;
            }

            void ISupplyDropWorld.EnterVehicle(Ped ped, Vehicle veh, VehicleSeat seat)
            {
                if (ped != null && veh != null) Boarded[ped] = veh;
            }
            void ISupplyDropWorld.DriveTo(Ped driver, Vehicle veh, WorldPosition dest, float speed)
            {
                DroveEvac = true;
            }
            void ISupplyDropWorld.RefundCooldown() => Refunds++;
            void ISupplyDropWorld.Notify(string text) => Notified.Add(text);
            void ISupplyDropWorld.Cue(string sound, string soundSet) => Cues.Add(sound + "@" + soundSet);
            void ISupplyDropWorld.ShowToast(string text) => Toasts++;
            void ISupplyDropWorld.PlayPlaneEngineSound(Vehicle plane) => EngineSounds++;
            public int EngineSounds;
        }

        private static GameContext CreateContext()
        {
            var logger = new Logger(null, null, logToFile: false);
            var config = new Configuration();
            return new GameContext(logger, config);
        }

        private static SupplyDropConfig FlightConfig()
        {
            return new SupplyDropConfig
            {
                FlybyEnabled = true,
                FlybyDistance = 100f,
                FlybySpeed = 60f,
                FlybyAltitude = 30f,
                ReleaseRadius = 40f,
                ReleaseClampM = 0f,
                SkyHeight = 60f,
                SpotLifeMs = 60000,
                FlybyTimeoutMs = 300000,
                StreamGraceMs = 5000,
                Gravity = 9.8f,
                TerminalVelocity = 8f,
                ChuteDelayMs = 1500,
                MaxFallStepM = 4f,
                GuardCount = 2,
                MaxSlopeDz = 3f,
                CrateBlipRadius = 50f,
                ZoneRadius = 200f,
                FlareIntervalMs = 60000,
                WarnBeforeMs = 60000,
                EvacDriveM = 400f,
                EvacFinishM = 350f,
                EvacTimeoutMs = 60000,
                NotifyExpired = "expired!",
                NotifyPlaced = "placed!",
                NotifyLanded = "landed!",
                NotifyLaunched = "launched!",
                NotifyAnnounced = "announced!",
                NotifyFailed = "failed!",
                NotifyNoSite = "nosite!",
                NotifyEmptied = "emptied!",
                NotifyExpiring = "expiring!"
            };
        }

        private static SupplyDropEvent Create(FakeWorld world, SupplyDropConfig config = null)
        {
            return new SupplyDropEvent(CreateContext(), config ?? FlightConfig(), new System.Random(1), world);
        }

        private static readonly WorldPosition PlayerPos = new WorldPosition(0f, 0f, 30f);

        [Fact]
        public void TypeIsSupplyDrop()
        {
            Assert.Equal(WorldEventType.SupplyDrop, Create(new FakeWorld()).Type);
        }

        [Fact]
        public void SecondFireBlockedWhileActive()
        {
            var world = new FakeWorld();
            var ev = Create(world);
            Assert.True(ev.Fire(null, PlayerPos, 0));
            Assert.False(ev.Fire(null, PlayerPos, 0));
            Assert.Equal(1, ev.ActiveCount);
        }

        [Fact]
        public void NoLootReturnsFalse()
        {
            var world = new FakeWorld { HasLoot = false };
            Assert.False(Create(world).Fire(null, PlayerPos, 0));
        }

        [Fact]
        public void NoSiteReturnsFalse()
        {
            var world = new FakeWorld { RingResult = null, RandomResult = null };
            var ev = Create(world);
            Assert.False(ev.Fire(null, PlayerPos, 0));
            Assert.Equal("nosite!", world.Notified[0]);
        }

        [Fact]
        public void FlybyNoPlaneAbortsWithRefund()
        {
            var world = new FakeWorld { PlaneSpawnFails = true };
            var ev = Create(world);
            Assert.False(ev.Fire(null, PlayerPos, 0));
            Assert.Equal(0, ev.ActiveCount);
            Assert.Equal(1, world.Refunds);
            Assert.Equal("failed!", world.Notified[world.Notified.Count - 1]);
        }

        [Fact]
        public void RepeatedStartupAbortsBurnCooldownOnlyAfterBackoffThreshold()
        {
            var world = new FakeWorld { PlaneSpawnFails = true };
            var ev = Create(world);

            Assert.False(ev.Fire(null, PlayerPos, 0));
            Assert.False(ev.Fire(null, PlayerPos, 1000));
            Assert.True(ev.Fire(null, PlayerPos, 2000));

            Assert.Equal(2, world.Refunds);
            Assert.Equal(0, ev.ActiveCount);
        }

        [Fact]
        public void LegacyPlacementRegistersSpotGuardsAndNotify()
        {
            var world = new FakeWorld { GuardTokens = 2 };
            var config = FlightConfig();
            config.FlybyEnabled = false;
            var ev = Create(world, config);
            Assert.True(ev.Fire(null, PlayerPos, 0));
            Assert.Equal(1, ev.ActiveCount);
            Assert.True(world.Spots.ContainsKey("test-spot"));
            Assert.Equal(2, world.GuardsSpawned);
            Assert.Equal("placed!", world.Notified[world.Notified.Count - 1]);
            Assert.Equal(1, world.Toasts);
        }

        [Fact]
        public void LegacyCrateFailAbortsWithRefund()
        {
            var world = new FakeWorld { CrateSpawnFails = true };
            var config = FlightConfig();
            config.FlybyEnabled = false;
            var ev = Create(world, config);
            Assert.False(ev.Fire(null, PlayerPos, 0));
            Assert.Equal(0, ev.ActiveCount);
            Assert.Equal(1, world.Refunds);
        }

        [Fact]
        public void FullFlightToLootedExpiry()
        {
            var world = new FakeWorld();
            var ev = Create(world, FlightConfig());
            Assert.True(ev.Fire(null, PlayerPos, 0));

            long now = 0;
            for (int i = 0; i < 5 && ev.ActiveCount == 1; i++)
            {
                now += 1000;
                ev.Update(null, PlayerPos, now);
            }
            Assert.Equal("launched!", world.Notified[world.Notified.Count - 1]);

            for (int i = 0; i < 40 && world.Spots.Count == 0; i++)
            {
                now += 500;
                ev.Update(null, PlayerPos, now);
            }
            Assert.True(world.Spots.ContainsKey("test-spot"));
            Assert.Equal("landed!", world.Notified[world.Notified.Count - 1]);

            world.Looted = true;
            now += 1000;
            ev.Update(null, PlayerPos, now);
            Assert.Equal("emptied!", world.Notified[world.Notified.Count - 1]);

            for (int i = 0; i < 70 && ev.ActiveCount == 1; i++)
            {
                now += 1000;
                ev.Update(null, PlayerPos, now);
            }
            Assert.Equal(0, ev.ActiveCount);
            Assert.Equal(2, world.VehiclesDeleted);
            Assert.Equal(1, world.PedsDeleted);
            Assert.Equal(2, world.PedsReleased);
            Assert.Equal(3, world.PropsDeleted);
            Assert.True(world.Spots.Count == 0);
        }

        [Fact]
        public void LostCrateDuringFallAborts()
        {
            var world = new FakeWorld();
            var ev = Create(world, FlightConfig());
            Assert.True(ev.Fire(null, PlayerPos, 0));

            ev.Update(null, PlayerPos, 1000);
            ev.Update(null, PlayerPos, 2000);
            Assert.Contains("launched!", world.Notified);
            world.CrateGone = true;
            ev.Update(null, PlayerPos, 2500);
            Assert.Equal(0, ev.ActiveCount);
            Assert.Equal(0, world.Refunds);
            Assert.DoesNotContain("failed!", world.Notified);
        }

        [Fact]
        public void ExpiredLandedDropEvacuatesWhenEscorted()
        {
            var world = new FakeWorld { GuardTokens = 2 };
            var config = FlightConfig();
            config.FlybyEnabled = false;
            config.SpotLifeMs = 1000;
            var ev = Create(world, config);
            Assert.True(ev.Fire(null, PlayerPos, 0));

            ev.Update(null, PlayerPos, 5000);
            Assert.Equal(1, ev.ActiveCount);
            Assert.Equal("expired!", world.Notified[world.Notified.Count - 1]);

            for (int i = 0; i < 70 && ev.ActiveCount == 1; i++)
            {
                ev.Update(null, PlayerPos, 5000 + (i + 1) * 1000);
            }
            Assert.Equal(0, ev.ActiveCount);
            Assert.Equal(1, world.VehiclesDeleted);
            Assert.Equal(2, world.PedsReleased);
        }

        [Fact]
        public void ResetReleasesAll()
        {
            var world = new FakeWorld();
            var config = FlightConfig();
            config.FlybyEnabled = false;
            var ev = Create(world, config);
            Assert.True(ev.Fire(null, PlayerPos, 0));

            ev.Reset();
            Assert.Equal(0, ev.ActiveCount);
            Assert.Equal(2, world.PropsDeleted);
            Assert.True(world.Spots.Count == 0);
            Assert.Equal(2, world.PedsReleased);
        }

        [Fact]
        public void FlybyPilotFailAbortsWithRefund()
        {
            var world = new FakeWorld { PilotSpawnFails = true };
            var ev = Create(world, FlightConfig());
            Assert.False(ev.Fire(null, PlayerPos, 0));
            Assert.Equal(0, ev.ActiveCount);
            Assert.Equal(1, world.Refunds);
            Assert.Equal(1, world.VehiclesDeleted);
        }

        [Fact]
        public void LegacyJeepFailStillLands()
        {
            var world = new FakeWorld { JeepSpawnFails = true };
            var config = FlightConfig();
            config.FlybyEnabled = false;
            var ev = Create(world, config);
            Assert.True(ev.Fire(null, PlayerPos, 0));

            ev.Reset();
            Assert.Equal(0, world.VehiclesDeleted);
            Assert.Equal(2, world.PedsReleased);
        }

        [Fact]
        public void LegacyHostilesJoinAndRelease()
        {
            var world = new FakeWorld { HostilesChanceValue = 1.0, HostileTokens = 2 };
            var config = FlightConfig();
            config.FlybyEnabled = false;
            var ev = Create(world, config);
            Assert.True(ev.Fire(null, PlayerPos, 0));
            Assert.Equal(2, world.HostilesSpawned);

            ev.Reset();
            Assert.Equal(4, world.PedsReleased);
        }

        [Fact]
        public void ConstructorRejectsNulls()
        {
            var context = CreateContext();
            var config = FlightConfig();
            var rng = new System.Random(1);
            var world = new FakeWorld();
            Assert.Throws<System.ArgumentNullException>(() => new SupplyDropEvent(null, config, rng, world));
            Assert.Throws<System.ArgumentNullException>(() => new SupplyDropEvent(context, null, rng, world));
            Assert.Throws<System.ArgumentNullException>(() => new SupplyDropEvent(context, config, null, world));
            Assert.Throws<System.ArgumentNullException>(() => new SupplyDropEvent(context, config, rng, null));
        }
    }
}
