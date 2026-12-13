using System.Collections.Generic;
using Extinction.Core;
using Extinction.Noise;
using Extinction.World;
using Extinction.World.Events;
using GTA;
using Xunit;

namespace Extinction.Tests
{
    public class HelicopterEventTests
    {
        private sealed class FakeWorld : IHelicopterWorld
        {
            private static T Token<T>() where T : class
            {
                return (T)System.Runtime.Serialization.FormatterServices
                    .GetUninitializedObject(typeof(T));
            }

            public WorldPosition? RingResult = new WorldPosition(200f, 0f, 30f);
            public bool VehicleSpawnFails;
            public bool PilotSpawnFails;
            public bool VehicleExists = true;
            public WorldPosition VehiclePosResult = new WorldPosition(200f, 0f, 150f);
            public HeliCrashState CrashState = new HeliCrashState
            {
                Exists = true, Dead = false, Driveable = true, Health = 1000f
            };
            public bool CrateSpawnFails;
            public List<Ped> GuardResult;
            public int Missions;
            public int Seats;
            public int FlyTos;
            public int Deletes;
            public int NoiseEmits;
            public int CratesDeleted;
            public int BlipsDeleted;
            public int PedsReleased;
            public readonly List<string> SpotsRegistered = new List<string>();
            public readonly List<string> SpotsRemoved = new List<string>();
            public readonly List<string> Notified = new List<string>();
            public readonly List<string> Cues = new List<string>();

            public FakeWorld()
            {
                GuardResult = new List<Ped> { Token<Ped>(), Token<Ped>(), Token<Ped>() };
            }

            WorldPosition? IHelicopterWorld.RingPoint(WorldPosition center, float minD, float maxD) => RingResult;

            Vehicle IHelicopterWorld.SpawnVehicle(string model, WorldPosition pos)
            {
                if (VehicleSpawnFails) return null;
                return Token<Vehicle>();
            }

            Ped IHelicopterWorld.SpawnPilot(WorldPosition pos)
            {
                if (PilotSpawnFails) return null;
                return Token<Ped>();
            }

            void IHelicopterWorld.DeleteVehicle(Vehicle heli) => Deletes++;
            void IHelicopterWorld.MakeMission(Entity entity) => Missions++;
            void IHelicopterWorld.SeatPilot(Ped pilot, Vehicle heli) => Seats++;

            void IHelicopterWorld.FlyToward(Vehicle heli, WorldPosition from, WorldPosition dest, float speed) => FlyTos++;

            bool IHelicopterWorld.ExistsVehicle(Vehicle heli) => VehicleExists;
            WorldPosition IHelicopterWorld.VehiclePos(Vehicle heli) => VehiclePosResult;

            void IHelicopterWorld.EmitNoise(NoiseType type, WorldPosition pos, float radius) => NoiseEmits++;

            HeliCrashState IHelicopterWorld.GetCrashState(Vehicle heli) => CrashState;

            WorldPosition IHelicopterWorld.CrashGround(Vehicle heli, WorldPosition fallback) => VehiclePosResult;

            Prop IHelicopterWorld.SpawnCrate(WorldPosition ground)
            {
                if (CrateSpawnFails) return null;
                return Token<Prop>();
            }

            void IHelicopterWorld.DeleteCrate(Prop crate) => CratesDeleted++;

            string IHelicopterWorld.RegisterWreckSpot(WorldPosition ground, long nowMs)
            {
                string name = "wreck-test";
                SpotsRegistered.Add(name);
                return name;
            }

            void IHelicopterWorld.RemoveSpot(string spotName) => SpotsRemoved.Add(spotName);

            List<Ped> IHelicopterWorld.SpawnGuards(WorldPosition target) => GuardResult;

            Blip IHelicopterWorld.AttachCrashBlip(WorldPosition ground) => Token<Blip>();

            void IHelicopterWorld.DeleteBlip(Blip blip) => BlipsDeleted++;
            void IHelicopterWorld.ReleasePed(Ped ped) => PedsReleased++;
            void IHelicopterWorld.Notify(string text) => Notified.Add(text);
            void IHelicopterWorld.Cue(string sound, string soundSet) => Cues.Add(sound + "@" + soundSet);
        }

        private static GameContext CreateContext()
        {
            var logger = new Logger(null, null, logToFile: false);
            var config = new Configuration();
            return new GameContext(logger, config);
        }

        private static HelicopterConfig TestConfig()
        {
            return new HelicopterConfig
            {
                RingMin = 200f,
                RingMax = 300f,
                Altitude = 120f,
                Speed = 25f,
                LifeMs = 90000,
                NoiseIntervalMs = 5000,
                NoiseRadius = 120f,
                DespawnDistance = 2000f,
                WreckLifeMs = 60000,
                WreckSpotRadius = 4f,
                WreckLootTable = "Military",
                GuardCount = 3,
                CrashNoiseRadius = 150f,
                NotifyRecon = "recon!",
                NotifyCrash = "crashed!"
            };
        }

        private static HelicopterEvent Create(FakeWorld world, HelicopterConfig config = null)
        {
            return new HelicopterEvent(CreateContext(), config ?? TestConfig(), world);
        }

        private static readonly WorldPosition PlayerPos = new WorldPosition(0f, 0f, 0f);

        [Fact]
        public void TypeIsHelicopter()
        {
            Assert.Equal(WorldEventType.Helicopter, Create(new FakeWorld()).Type);
        }

        [Fact]
        public void NullRingReturnsFalse()
        {
            var world = new FakeWorld { RingResult = null };
            Assert.False(Create(world).Fire(null, PlayerPos, 0));
        }

        [Fact]
        public void VehicleNullReturnsFalse()
        {
            var world = new FakeWorld { VehicleSpawnFails = true };
            Assert.False(Create(world).Fire(null, PlayerPos, 0));
        }

        [Fact]
        public void PilotNullDeletesHeliAndReturnsFalse()
        {
            var world = new FakeWorld { PilotSpawnFails = true };
            Assert.False(Create(world).Fire(null, PlayerPos, 0));
            Assert.Equal(1, world.Deletes);
        }

        [Fact]
        public void FiresReconAndNotifies()
        {
            var world = new FakeWorld();
            var ev = Create(world, TestConfig());
            Assert.True(ev.Fire(null, PlayerPos, 1000));
            Assert.Equal(1, ev.ActiveCount);
            Assert.Equal(2, world.Missions);
            Assert.Equal(1, world.Seats);
            Assert.Equal(1, world.FlyTos);
            Assert.Equal("recon!", world.Notified[0]);
        }

        [Fact]
        public void MissingHeliIsRemoved()
        {
            var world = new FakeWorld { VehicleExists = false };
            var ev = Create(world);
            Assert.True(ev.Fire(null, PlayerPos, 0));

            ev.Update(null, PlayerPos, 6000);
            Assert.Equal(0, ev.ActiveCount);
            Assert.Equal(1, world.Deletes);
        }

        [Fact]
        public void NoiseEmitsOnInterval()
        {
            var world = new FakeWorld();
            var ev = Create(world);
            Assert.True(ev.Fire(null, PlayerPos, 0));

            ev.Update(null, PlayerPos, 6000);
            Assert.Equal(1, world.NoiseEmits);
            ev.Update(null, PlayerPos, 7000);
            Assert.Equal(1, world.NoiseEmits);
            ev.Update(null, PlayerPos, 12000);
            Assert.Equal(2, world.NoiseEmits);
        }

        [Fact]
        public void DespawnWhenFar()
        {
            var world = new FakeWorld { VehiclePosResult = new WorldPosition(5000f, 0f, 150f) };
            var ev = Create(world);
            Assert.True(ev.Fire(null, PlayerPos, 0));

            ev.Update(null, PlayerPos, 1000);
            Assert.Equal(0, ev.ActiveCount);
        }

        [Fact]
        public void CrashRegistersGuardedSite()
        {
            var world = new FakeWorld
            {
                CrashState = new HeliCrashState { Exists = true, Dead = true, Driveable = false, Health = 0f }
            };
            var config = TestConfig();
            var ev = Create(world, config);
            Assert.True(ev.Fire(null, PlayerPos, 0));

            ev.Update(null, PlayerPos, 6000);
            Assert.Equal(1, ev.ActiveCount);
            Assert.Single(world.SpotsRegistered);
            Assert.Equal("crashed!", world.Notified[1]);
            Assert.Contains("ERROR@", world.Cues[0]);

            ev.Update(null, PlayerPos, 7000);
            Assert.Equal(1, ev.ActiveCount);
        }

        [Fact]
        public void CrashAbortedWithoutCrate()
        {
            var world = new FakeWorld
            {
                CrashState = new HeliCrashState { Exists = true, Dead = true, Driveable = false, Health = 0f },
                CrateSpawnFails = true
            };
            var ev = Create(world);
            Assert.True(ev.Fire(null, PlayerPos, 0));

            ev.Update(null, PlayerPos, 6000);
            Assert.Equal(0, ev.ActiveCount);
            Assert.Empty(world.SpotsRegistered);
            Assert.Equal(1, world.Deletes);
        }

        [Fact]
        public void WreckExpires()
        {
            var world = new FakeWorld
            {
                CrashState = new HeliCrashState { Exists = true, Dead = true, Driveable = false, Health = 0f }
            };
            var ev = Create(world, TestConfig());
            Assert.True(ev.Fire(null, PlayerPos, 0));
            ev.Update(null, PlayerPos, 6000);
            Assert.Equal(1, ev.ActiveCount);

            ev.Update(null, PlayerPos, 70000);
            Assert.Equal(0, ev.ActiveCount);
            Assert.Equal(1, world.CratesDeleted);
            Assert.Equal("wreck-test", world.SpotsRemoved[0]);
            Assert.Equal(1, world.BlipsDeleted);
            Assert.Equal(4, world.PedsReleased);
            Assert.Equal(1, world.Deletes);
        }

        [Fact]
        public void NoGuardsWithoutSurvivors()
        {
            var world = new FakeWorld
            {
                CrashState = new HeliCrashState { Exists = true, Dead = true, Driveable = false, Health = 0f },
                GuardResult = null
            };
            var ev = Create(world);
            Assert.True(ev.Fire(null, PlayerPos, 0));

            ev.Update(null, PlayerPos, 6000);
            Assert.Equal(1, ev.ActiveCount);
            Assert.Single(world.SpotsRegistered);
        }

        [Fact]
        public void ResetReleasesAll()
        {
            var world = new FakeWorld
            {
                CrashState = new HeliCrashState { Exists = true, Dead = true, Driveable = false, Health = 0f }
            };
            var ev = Create(world);
            Assert.True(ev.Fire(null, PlayerPos, 0));
            ev.Update(null, PlayerPos, 6000);

            ev.Reset();
            Assert.Equal(0, ev.ActiveCount);
            Assert.Equal(1, world.CratesDeleted);
            Assert.Single(world.SpotsRemoved);
            Assert.Equal(1, world.BlipsDeleted);
            Assert.Equal(4, world.PedsReleased);
            Assert.Equal(1, world.Deletes);
        }

        [Fact]
        public void ConstructorRejectsNulls()
        {
            var context = CreateContext();
            var config = TestConfig();
            var world = new FakeWorld();
            Assert.Throws<System.ArgumentNullException>(() => new HelicopterEvent(null, config, world));
            Assert.Throws<System.ArgumentNullException>(() => new HelicopterEvent(context, null, world));
            Assert.Throws<System.ArgumentNullException>(() => new HelicopterEvent(context, config, null));
        }
    }
}
