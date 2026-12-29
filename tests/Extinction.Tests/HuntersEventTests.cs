using System.Collections.Generic;
using Extinction.Core;
using Extinction.World;
using Extinction.World.Events;
using GTA;
using Xunit;

namespace Extinction.Tests
{
    public class HuntersEventTests
    {
        private sealed class FakeWorld : IHuntersWorld
        {
            private static T Token<T>() where T : class
            {
                return (T)System.Runtime.Serialization.FormatterServices
                    .GetUninitializedObject(typeof(T));
            }

            public bool HasSurvivors = true;
            public HuntersFireTuning FireTuning = new HuntersFireTuning
            {
                RingMin = 150f, RingMax = 400f, SquadMin = 2, SquadMax = 2, LifeMs = 600000
            };
            public HuntersUpdateTuning UpdateTuning = new HuntersUpdateTuning
            {
                DissolveDistance = 500f, ArriveRadius = 25f, RetaskMs = 5000
            };
            public WorldPosition? RingResult = new WorldPosition(200f, 0f, 30f);
            public bool VehicleSpawnFails;
            public bool SeatsFree = true;
            public bool HunterSpawnFails;
            public bool BoardFails;
            public bool NoDriver;
            public bool ExistingDriver;
            public bool DriverAlive = true;
            public System.Func<Ped, bool> PedAlive = (p) => true;
            public bool VehicleAlive = true;
            public WorldPosition VehiclePosResult = new WorldPosition(200f, 0f, 30f);
            public readonly List<string> PickedModels = new List<string>();
            public Ped DriverToken;
            public int Missions;
            public int BlipsCreated;
            public int BlipsDeleted;
            public int DriveTos;
            public int Leaves;
            public int VehiclesDeleted;
            public int PedsReleased;
            public readonly List<string> Notified = new List<string>();
            public readonly List<string> Cues = new List<string>();
            public HostileMotorizedTuning HostileTuning = new HostileMotorizedTuning();
            public WorldPosition PedPosResult = new WorldPosition(200f, 0f, 30f);
            public bool PedInVehicle;
            public bool PedInCombat;
            public int PedBlipsCreated;
            public int GroupsBound;
            public readonly List<int> BlipAlphas = new List<int>();

            bool IHuntersWorld.HasSurvivors => HasSurvivors;
            HuntersFireTuning IHuntersWorld.GetFireTuning() => FireTuning;
            HuntersUpdateTuning IHuntersWorld.GetUpdateTuning() => UpdateTuning;

            WorldPosition? IHuntersWorld.RingPoint(WorldPosition center, float minD, float maxD) => RingResult;

            WorldPosition IHuntersWorld.SnapForVehicle(WorldPosition ring, float refZ) => ring;

            string IHuntersWorld.PickCarModel(string[] models)
            {
                PickedModels.Add(models[0]);
                return models[0];
            }

            int IHuntersWorld.PickHeading() => 90;

            Vehicle IHuntersWorld.SpawnVehicle(string model, WorldPosition pos, int heading)
            {
                if (VehicleSpawnFails) return null;
                return Token<Vehicle>();
            }

            void IHuntersWorld.MakeMission(Entity entity) => Missions++;

            Blip IHuntersWorld.CreateVehicleBlip(Vehicle veh)
            {
                BlipsCreated++;
                return Token<Blip>();
            }

            void IHuntersWorld.DeleteBlip(Blip blip) => BlipsDeleted++;

            bool IHuntersWorld.IsSeatFree(Vehicle veh, VehicleSeat seat) => SeatsFree;

            Ped IHuntersWorld.SpawnHunter(WorldPosition pos)
            {
                if (HunterSpawnFails) return null;
                return Token<Ped>();
            }

            bool IHuntersWorld.BoardPed(Ped ped, Vehicle veh, VehicleSeat seat)
            {
                if (BoardFails) return false;
                if (seat == VehicleSeat.Driver) DriverToken = ped;
                return true;
            }

            Ped IHuntersWorld.GetDriver(Vehicle veh)
            {
                if (NoDriver) return null;
                if (DriverToken == null && ExistingDriver) DriverToken = Token<Ped>();
                return DriverToken;
            }

            void IHuntersWorld.DriveTo(Ped driver, Vehicle veh, WorldPosition dest, float speed) => DriveTos++;

            bool IHuntersWorld.IsAlivePed(Ped ped)
            {
                if (DriverToken != null && ReferenceEquals(ped, DriverToken))
                    return DriverAlive && PedAlive(ped);
                return PedAlive(ped);
            }

            bool IHuntersWorld.IsAliveVehicle(Vehicle veh) => VehicleAlive;

            WorldPosition IHuntersWorld.VehiclePos(Vehicle veh) => VehiclePosResult;

            void IHuntersWorld.LeaveVehicle(Ped ped) => Leaves++;

            void IHuntersWorld.DeleteVehicle(Vehicle veh) => VehiclesDeleted++;

            void IHuntersWorld.ReleasePed(Ped ped) => PedsReleased++;

            void IHuntersWorld.Notify(string text) => Notified.Add(text);

            void IHuntersWorld.Cue(string sound, string soundSet) => Cues.Add(sound + "@" + soundSet);

            HostileMotorizedTuning IHostileMotorizedWorld.GetHostileTuning() => HostileTuning;
            Blip IHostileMotorizedWorld.CreatePedBlip(Ped ped)
            {
                PedBlipsCreated++;
                return Token<Blip>();
            }
            void IHostileMotorizedWorld.SetBlipAlpha(Blip blip, int alpha) => BlipAlphas.Add(alpha);
            void IHostileMotorizedWorld.BindHostileGroup(Ped leader, IReadOnlyList<Ped> members, int maxMembers)
            {
                GroupsBound++;
            }
            void IHostileMotorizedWorld.ReleaseHostileGroup(Ped leader) { }
            bool IHostileMotorizedWorld.IsInVehicle(Ped ped) => PedInVehicle;
            bool IHostileMotorizedWorld.IsInCombat(Ped ped) => PedInCombat;
            WorldPosition IHostileMotorizedWorld.PedPos(Ped ped) => PedPosResult;
        }

        private static GameContext CreateContext()
        {
            var logger = new Logger(null, null, logToFile: false);
            var config = new Configuration();
            return new GameContext(logger, config);
        }

        private static HuntersConfig TestConfig()
        {
            return new HuntersConfig
            {
                CarModels = new[] { "BLISTA", "PRAIRIE" },
                Speed = 25f,
                NotifyAlert = "alert!",
                NotifyArrived = "arrived!"
            };
        }

        private static HuntersEvent Create(FakeWorld world, HuntersConfig config = null)
        {
            return new HuntersEvent(CreateContext(), config ?? TestConfig(), new System.Random(1), world);
        }

        private static readonly WorldPosition PlayerPos = new WorldPosition(0f, 0f, 0f);

        [Fact]
        public void TypeIsHunters()
        {
            Assert.Equal(WorldEventType.Hunters, Create(new FakeWorld()).Type);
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
        public void NoSurvivorsReturnsFalse()
        {
            var world = new FakeWorld { HasSurvivors = false };
            Assert.False(Create(world).Fire(null, PlayerPos, 0));
        }

        [Fact]
        public void NullRingReturnsFalse()
        {
            var world = new FakeWorld { RingResult = null };
            Assert.False(Create(world).Fire(null, PlayerPos, 0));
        }

        [Fact]
        public void VehicleSpawnNullReturnsFalse()
        {
            var world = new FakeWorld { VehicleSpawnFails = true };
            Assert.False(Create(world).Fire(null, PlayerPos, 0));
        }

        [Fact]
        public void FailedHunterSpawnsAbortWithoutDriver()
        {
            var world = new FakeWorld { HunterSpawnFails = true };
            var ev = Create(world);
            Assert.False(ev.Fire(null, PlayerPos, 0));
            Assert.Equal(0, ev.ActiveCount);
            Assert.Equal(0, world.DriveTos);
            Assert.Equal(1, world.VehiclesDeleted);
            Assert.Equal(1, world.BlipsDeleted);
        }

        [Fact]
        public void NoDriverReleasesAndReturnsFalse()
        {
            var world = new FakeWorld { NoDriver = true };
            var ev = Create(world);
            Assert.False(ev.Fire(null, PlayerPos, 0));
            Assert.Equal(0, ev.ActiveCount);
            Assert.Equal(1, world.VehiclesDeleted);
            Assert.Equal(1, world.BlipsDeleted);
            Assert.Equal(2, world.PedsReleased);
            Assert.Empty(world.Notified);
        }

        [Fact]
        public void FiresBoardsDrivesAndNotifies()
        {
            var world = new FakeWorld();
            var ev = Create(world, TestConfig());
            Assert.True(ev.Fire(null, PlayerPos, 1000));
            Assert.Equal(1, ev.ActiveCount);
            Assert.Equal("BLISTA", world.PickedModels[0]);
            Assert.Equal(3, world.Missions);
            Assert.Equal(1, world.BlipsCreated);
            Assert.Equal(1, world.DriveTos);
            Assert.Equal("alert!", world.Notified[0]);
        }

        [Fact]
        public void BoardFailureStillFiresUnboarded()
        {
            var world = new FakeWorld { BoardFails = true, ExistingDriver = true };
            var ev = Create(world);
            Assert.True(ev.Fire(null, PlayerPos, 0));
            Assert.Equal(1, world.DriveTos);
        }

        [Fact]
        public void NoFreeSeatsWithoutDriverAborts()
        {
            var world = new FakeWorld { SeatsFree = false };
            var ev = Create(world);
            Assert.False(ev.Fire(null, PlayerPos, 0));
            Assert.Equal(0, ev.ActiveCount);
            Assert.Equal(0, world.DriveTos);
            Assert.Equal(1, world.VehiclesDeleted);
            Assert.Equal(1, world.BlipsDeleted);
        }

        [Fact]
        public void DissolveWhenWiped()
        {
            var world = new FakeWorld { PedAlive = (p) => false };
            var ev = Create(world);
            Assert.True(ev.Fire(null, PlayerPos, 0));

            ev.Update(null, PlayerPos, 6000);
            Assert.Equal(0, ev.ActiveCount);
            Assert.Equal(1, world.VehiclesDeleted);
            Assert.Equal(1, world.BlipsDeleted);
        }

        [Fact]
        public void DissolveWhenOutrun()
        {
            var world = new FakeWorld { VehiclePosResult = new WorldPosition(1000f, 0f, 30f) };
            var ev = Create(world);
            Assert.True(ev.Fire(null, PlayerPos, 0));

            ev.Update(null, PlayerPos, 6000);
            Assert.Equal(0, ev.ActiveCount);
        }

        [Fact]
        public void ArrivalDismountsOnce()
        {
            var world = new FakeWorld { VehiclePosResult = new WorldPosition(0f, 0f, 30f) };
            var config = TestConfig();
            var ev = Create(world, config);
            Assert.True(ev.Fire(null, PlayerPos, 0));

            ev.Update(null, PlayerPos, 6000);
            Assert.Equal(2, world.Leaves);
            Assert.Equal("arrived!", world.Notified[1]);
            Assert.Empty(world.Cues);
            Assert.Equal(1, ev.ActiveCount);

            ev.Update(null, PlayerPos, 12000);
            Assert.Equal(2, world.Leaves);
            Assert.Empty(world.Cues);
        }

        [Fact]
        public void RetaskDrivesOnCadence()
        {
            var world = new FakeWorld { VehiclePosResult = new WorldPosition(200f, 0f, 30f) };
            var ev = Create(world);
            Assert.True(ev.Fire(null, PlayerPos, 0));

            ev.Update(null, PlayerPos, 6000);
            Assert.Equal(2, world.DriveTos);
            ev.Update(null, PlayerPos, 7000);
            Assert.Equal(2, world.DriveTos);
            ev.Update(null, PlayerPos, 12000);
            Assert.Equal(3, world.DriveTos);
        }

        [Fact]
        public void DeadDriverEndsDrivingWithoutArrival()
        {
            var world = new FakeWorld
            {
                VehiclePosResult = new WorldPosition(200f, 0f, 30f),
                DriverAlive = false
            };
            var ev = Create(world);
            Assert.True(ev.Fire(null, PlayerPos, 0));

            ev.Update(null, PlayerPos, 6000);
            Assert.Equal(1, world.DriveTos);
            Assert.Equal(0, world.Leaves);
            Assert.Equal(1, ev.ActiveCount);
        }

        [Fact]
        public void ExpiredSquadIsReleased()
        {
            var world = new FakeWorld();
            world.FireTuning = new HuntersFireTuning
            {
                RingMin = 150f, RingMax = 400f, SquadMin = 1, SquadMax = 1, LifeMs = 1000
            };
            var ev = Create(world);
            Assert.True(ev.Fire(null, PlayerPos, 0));

            ev.Update(null, PlayerPos, 5000);
            Assert.Equal(0, ev.ActiveCount);
            Assert.Equal(1, world.VehiclesDeleted);
            Assert.Equal(1, world.BlipsDeleted);
            Assert.Equal(1, world.PedsReleased);
        }

        [Fact]
        public void ResetReleasesAll()
        {
            var world = new FakeWorld();
            var ev = Create(world);
            Assert.True(ev.Fire(null, PlayerPos, 0));

            ev.Reset();
            Assert.Equal(0, ev.ActiveCount);
            Assert.Equal(1, world.VehiclesDeleted);
            Assert.Equal(1, world.BlipsDeleted);
            Assert.Equal(2, world.PedsReleased);
        }

        [Fact]
        public void HostileBlipsAndGroupAreAppliedWhenEnabled()
        {
            var world = new FakeWorld
            {
                PedInVehicle = true,
                HostileTuning = new HostileMotorizedTuning { BlipEnabled = true, PedGroupMax = 4 }
            };
            var ev = Create(world);
            Assert.True(ev.Fire(null, PlayerPos, 0));
            Assert.Equal(2, world.PedBlipsCreated);
            Assert.Equal(1, world.GroupsBound);
            Assert.Contains(0, world.BlipAlphas);
            Assert.Contains(255, world.BlipAlphas);

            world.BlipAlphas.Clear();
            world.PedInVehicle = false;
            ev.Update(null, PlayerPos, 1000);
            Assert.NotEmpty(world.BlipAlphas);
            Assert.All(world.BlipAlphas, a => Assert.Equal(255, a));
        }

        [Fact]
        public void HostilePedGroupDisabledWhenMaxZero()
        {
            var world = new FakeWorld
            {
                HostileTuning = new HostileMotorizedTuning { BlipEnabled = true, PedGroupMax = 0 }
            };
            var ev = Create(world);
            Assert.True(ev.Fire(null, PlayerPos, 0));

            Assert.Equal(0, world.GroupsBound);
            Assert.Equal(2, world.PedBlipsCreated);
        }

        [Fact]
        public void HostileDriverInCombatSkipsDriveRetask()
        {
            var world = new FakeWorld { PedInCombat = true };
            var ev = Create(world);
            Assert.True(ev.Fire(null, PlayerPos, 0));
            Assert.Equal(1, world.DriveTos);

            ev.Update(null, PlayerPos, 6000);
            Assert.Equal(1, world.DriveTos);

            world.PedInCombat = false;
            ev.Update(null, PlayerPos, 12000);
            Assert.Equal(2, world.DriveTos);
        }

        [Fact]
        public void HostileDeleteRangeRemovesOnFootPeds()
        {
            var world = new FakeWorld
            {
                HostileTuning = new HostileMotorizedTuning { DeleteRangeM = 100f },
                PedPosResult = new WorldPosition(500f, 0f, 30f)
            };
            var ev = Create(world);
            Assert.True(ev.Fire(null, PlayerPos, 0));

            ev.Update(null, PlayerPos, 1000);
            Assert.Equal(0, ev.ActiveCount);
            Assert.Equal(2, world.PedsReleased);
        }

        [Fact]
        public void HostileDeleteRangeSkipsPedsInVehicle()
        {
            var world = new FakeWorld
            {
                PedInVehicle = true,
                HostileTuning = new HostileMotorizedTuning { DeleteRangeM = 100f },
                PedPosResult = new WorldPosition(500f, 0f, 30f)
            };
            var ev = Create(world);
            Assert.True(ev.Fire(null, PlayerPos, 0));

            ev.Update(null, PlayerPos, 1000);
            Assert.Equal(1, ev.ActiveCount);
            Assert.Equal(0, world.PedsReleased);
        }

        [Fact]
        public void ConstructorRejectsNulls()
        {
            var context = CreateContext();
            var config = TestConfig();
            var rng = new System.Random(1);
            var world = new FakeWorld();
            Assert.Throws<System.ArgumentNullException>(() => new HuntersEvent(null, config, rng, world));
            Assert.Throws<System.ArgumentNullException>(() => new HuntersEvent(context, null, rng, world));
            Assert.Throws<System.ArgumentNullException>(() => new HuntersEvent(context, config, null, world));
            Assert.Throws<System.ArgumentNullException>(() => new HuntersEvent(context, config, rng, null));
        }
    }
}
