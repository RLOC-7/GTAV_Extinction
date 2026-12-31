using System.Collections.Generic;
using Extinction.Core;
using Extinction.World;
using Extinction.World.Events;
using GTA;
using Xunit;

namespace Extinction.Tests
{
    public class ConvoyEventTests
    {
        private sealed class FakeWorld : IConvoyWorld
        {
            private static T Token<T>() where T : class
            {
                return (T)System.Runtime.Serialization.FormatterServices
                    .GetUninitializedObject(typeof(T));
            }

            public long LifeMs = 1800000;
            public ConvoyUpdateTuning Tuning = new ConvoyUpdateTuning
            {
                DetectM = 100f, RevealM = 150f, RetaskMs = 5000, WaypointRadius = 30f, EscapeRadius = 30f
            };
            public bool VehicleSpawnFails;
            public bool SeatsFree = true;
            public bool TrooperSpawnFails;
            public bool ArmFails;
            public bool SeatFails;
            public bool NoDriver;
            public int Seated;
            public readonly List<int> PickedGunIndexes = new List<int>();
            public System.Func<Ped, bool> PedAlive = (p) => true;
            public bool VehicleExists = true;
            public bool VehicleAlive = true;
            public bool VehicleGone;
            public WorldPosition VehiclePosResult = new WorldPosition(5000f, 5000f, 30f);
            public bool InVehicle;
            public Ped PlayerToken;
            public readonly List<string> SpawnedModels = new List<string>();
            public int Missions;
            public int DriveTos;
            public int BlipsCreated;
            public int BlipsDeleted;
            public int Dismounts;
            public int Combats;
            public int Blasts;
            public int VehiclesDeleted;
            public int PedsReleased;
            public readonly List<string> Notified = new List<string>();
            public readonly List<string> Cues = new List<string>();
            public HostileMotorizedTuning HostileTuning = new HostileMotorizedTuning();
            public WorldPosition PedPosResult = new WorldPosition(5000f, 5000f, 30f);
            public bool PedInCombat;
            public int PedBlipsCreated;
            public int EscortBlipsCreated;
            public int GroupsBound;
            public readonly List<int> BlipAlphas = new List<int>();

            long IConvoyWorld.GetLifeMs() => LifeMs;
            ConvoyUpdateTuning IConvoyWorld.GetUpdateTuning() => Tuning;
            WorldPosition IConvoyWorld.FormationGround(WorldPosition slot) => slot;
            int IConvoyWorld.PickHeading() => 0;

            Vehicle IConvoyWorld.SpawnVehicle(string model, WorldPosition pos, int heading)
            {
                if (VehicleSpawnFails) return null;
                SpawnedModels.Add(model);
                return Token<Vehicle>();
            }

            void IConvoyWorld.MakeMission(Entity entity) => Missions++;
            bool IConvoyWorld.IsSeatFree(Vehicle veh, VehicleSeat seat) => SeatsFree;

            Ped IConvoyWorld.SpawnTrooper(WorldPosition pos)
            {
                if (TrooperSpawnFails) return null;
                return Token<Ped>();
            }

            WeaponHash IConvoyWorld.PickGun(int index)
            {
                PickedGunIndexes.Add(index);
                return WeaponHash.CarbineRifle;
            }

            bool IConvoyWorld.ArmTrooper(Ped ped, WeaponHash gun) => !ArmFails;

            bool IConvoyWorld.SeatPed(Ped ped, Vehicle veh, VehicleSeat seat)
            {
                if (SeatFails) return false;
                Seated++;
                return true;
            }

            Ped IConvoyWorld.GetDriver(Vehicle veh)
            {
                if (NoDriver || Seated == 0) return null;
                return Token<Ped>();
            }

            void IConvoyWorld.DriveTo(Ped driver, Vehicle veh, WorldPosition dest, float speed) => DriveTos++;
            string IConvoyWorld.RegionName(WorldPosition pos) => "TestZone";

            Blip IConvoyWorld.CreateCargoBlip(Vehicle cargo)
            {
                BlipsCreated++;
                return Token<Blip>();
            }

            Blip IConvoyWorld.CreateHostileVehicleBlip(Vehicle veh)
            {
                EscortBlipsCreated++;
                BlipsCreated++;
                return Token<Blip>();
            }

            void IConvoyWorld.DeleteBlip(Blip blip) => BlipsDeleted++;
            bool IConvoyWorld.ExistsVehicle(Vehicle veh) => VehicleExists;
            bool IConvoyWorld.IsAliveVehicle(Vehicle veh) => VehicleAlive;
            bool IConvoyWorld.IsVehicleGone(Vehicle veh) => VehicleGone;
            WorldPosition IConvoyWorld.VehiclePos(Vehicle veh) => VehiclePosResult;
            bool IConvoyWorld.IsAlivePed(Ped ped) => PedAlive(ped);
            void IConvoyWorld.DismountPed(Ped ped) => Dismounts++;
            void IConvoyWorld.CombatPed(Ped ped, Ped target) => Combats++;

            Ped IConvoyWorld.GetPlayerPed()
            {
                if (NoPlayer) return null;
                if (PlayerToken == null) PlayerToken = Token<Ped>();
                return PlayerToken;
            }

            public bool NoPlayer;
            void Blast(WorldPosition anchor, float radius) => Blasts++;

            void IConvoyWorld.BlastNoise(WorldPosition anchor, float radius) => Blast(anchor, radius);
            void IConvoyWorld.DeleteVehicle(Vehicle veh) => VehiclesDeleted++;
            void IConvoyWorld.ReleasePed(Ped ped) => PedsReleased++;
            void IConvoyWorld.Notify(string text) => Notified.Add(text);
            void IConvoyWorld.Cue(string sound, string soundSet) => Cues.Add(sound + "@" + soundSet);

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
            bool IHostileMotorizedWorld.IsInVehicle(Ped ped) => InVehicle;
            bool IHostileMotorizedWorld.IsInCombat(Ped ped) => PedInCombat;
            WorldPosition IHostileMotorizedWorld.PedPos(Ped ped) => PedPosResult;
        }

        private static GameContext CreateContext()
        {
            var logger = new Logger(null, null, logToFile: false);
            var config = new Configuration();
            return new GameContext(logger, config);
        }

        private static ConvoyConfig TestConfig()
        {
            return new ConvoyConfig
            {
                Models = new[] { "CRUSADER", "BARRACKS" },
                CrewPerVehicle = 2,
                Speed = 20f,
                FormationSpacing = 18f,
                Routes = new[] { 0 },
                CombatRetaskMs = 5000,
                CargoBlastNoiseRadius = 150f,
                NotifySighted = "seen {0}",
                NotifyAlert = "alert!",
                NotifyCargo = "cargo!",
                NotifyEscaped = "escaped!"
            };
        }

        private static ConvoyEvent Create(FakeWorld world, ConvoyConfig config = null)
        {
            return new ConvoyEvent(CreateContext(), config ?? TestConfig(), new System.Random(1), world);
        }

        private static readonly WorldPosition PlayerPos = new WorldPosition(0f, 0f, 0f);

        [Fact]
        public void TypeIsConvoy()
        {
            Assert.Equal(WorldEventType.Convoy, Create(new FakeWorld()).Type);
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
        public void NoVehiclesNoPedsReturnsFalse()
        {
            var world = new FakeWorld { VehicleSpawnFails = true, TrooperSpawnFails = true };
            var ev = Create(world);
            Assert.False(ev.Fire(null, PlayerPos, 0));
        }

        [Fact]
        public void FailedSeatsLeaveVehiclesUndriven()
        {
            var world = new FakeWorld { SeatFails = true };
            var ev = Create(world);
            Assert.True(ev.Fire(null, PlayerPos, 0));
            Assert.Equal(0, world.DriveTos);
            Assert.Equal(1, ev.ActiveCount);
        }

        [Fact]
        public void FailedArmsKeepCrewIndex()
        {
            var world = new FakeWorld { ArmFails = true };
            var ev = Create(world);
            Assert.True(ev.Fire(null, PlayerPos, 0));
            Assert.True(world.PickedGunIndexes.Count > 0);
            foreach (var index in world.PickedGunIndexes) Assert.Equal(0, index);
        }

        [Fact]
        public void UndrivenVehiclesStillCount()
        {
            var world = new FakeWorld { NoDriver = true, TrooperSpawnFails = true };
            var ev = Create(world);
            Assert.True(ev.Fire(null, PlayerPos, 0));
            Assert.Equal(0, world.DriveTos);
        }

        [Fact]
        public void FiresFormationAndNotifiesRegion()
        {
            var world = new FakeWorld();
            var ev = Create(world, TestConfig());
            Assert.True(ev.Fire(null, PlayerPos, 1000));
            Assert.Equal(1, ev.ActiveCount);
            Assert.Equal(new[] { "CRUSADER", "BARRACKS" }, world.SpawnedModels.ToArray());
            Assert.Equal(2, world.DriveTos);
            Assert.Equal("seen TestZone", world.Notified[0]);
            Assert.Equal(6, world.Missions);
        }

        [Fact]
        public void WipedConvoyIsRemoved()
        {
            var world = new FakeWorld { PedAlive = (p) => false };
            var ev = Create(world);
            Assert.True(ev.Fire(null, PlayerPos, 0));

            ev.Update(null, PlayerPos, 6000);
            Assert.Equal(0, ev.ActiveCount);
            Assert.Equal(2, world.VehiclesDeleted);
            Assert.Equal(4, world.PedsReleased);
        }

        [Fact]
        public void RevealBlipWhenClose()
        {
            var world = new FakeWorld { VehiclePosResult = new WorldPosition(5000f, 5000f, 30f) };
            var ev = Create(world);
            Assert.True(ev.Fire(null, PlayerPos, 0));

            ev.Update(null, PlayerPos, 6000);
            Assert.Equal(0, world.BlipsCreated);

            world.VehiclePosResult = new WorldPosition(100f, 0f, 30f);
            ev.Update(null, PlayerPos, 12000);
            Assert.Equal(1, world.BlipsCreated);
            ev.Update(null, PlayerPos, 18000);
            Assert.Equal(1, world.BlipsCreated);
        }

        [Fact]
        public void DetectionDismountsAlertsThenCombats()
        {
            var world = new FakeWorld { VehiclePosResult = new WorldPosition(10f, 0f, 30f) };
            var config = TestConfig();
            var ev = Create(world, config);
            Assert.True(ev.Fire(null, PlayerPos, 0));

            ev.Update(null, PlayerPos, 6000);
            Assert.Equal(4, world.Dismounts);
            Assert.Equal("alert!", world.Notified[1]);
            Assert.Contains("ERROR@", world.Cues[0]);
            Assert.Equal(4, world.Combats);

            ev.Update(null, PlayerPos, 7000);
            Assert.Equal(4, world.Combats);
            ev.Update(null, PlayerPos, 12000);
            Assert.Equal(8, world.Combats);
        }

        [Fact]
        public void RouteAdvanceEndsInEscape()
        {
            var world = new FakeWorld();
            world.Tuning = new ConvoyUpdateTuning
            {
                DetectM = 100f, RevealM = 0f, RetaskMs = 5000, WaypointRadius = 100000f, EscapeRadius = 30f
            };
            var ev = Create(world);
            Assert.True(ev.Fire(null, PlayerPos, 0));

            ev.Update(null, PlayerPos, 6000);
            ev.Update(null, PlayerPos, 12000);
            Assert.Equal(1, ev.ActiveCount);
            ev.Update(null, PlayerPos, 18000);
            Assert.Equal(0, ev.ActiveCount);
            Assert.Equal("escaped!", world.Notified[world.Notified.Count - 1]);
        }

        [Fact]
        public void CargoDestroyedEntersPhaseTwo()
        {
            var world = new FakeWorld { VehiclePosResult = new WorldPosition(10f, 0f, 30f) };
            var ev = Create(world, TestConfig());
            Assert.True(ev.Fire(null, PlayerPos, 0));
            ev.Update(null, PlayerPos, 6000);

            world.VehicleGone = true;
            ev.Update(null, PlayerPos, 12000);
            Assert.Equal(1, world.Blasts);
            Assert.Equal("cargo!", world.Notified[world.Notified.Count - 1]);

            ev.Update(null, PlayerPos, 18000);
            Assert.Equal(1, world.Blasts);
        }

        [Fact]
        public void InVehiclePedsSkipCombat()
        {
            var world = new FakeWorld
            {
                VehiclePosResult = new WorldPosition(10f, 0f, 30f),
                InVehicle = true
            };
            var ev = Create(world);
            Assert.True(ev.Fire(null, PlayerPos, 0));

            ev.Update(null, PlayerPos, 6000);
            Assert.Equal(0, world.Combats);
        }

        [Fact]
        public void NoPlayerPedSkipsCombat()
        {
            var world = new FakeWorld
            {
                VehiclePosResult = new WorldPosition(10f, 0f, 30f),
                NoPlayer = true
            };
            var ev = Create(world);
            Assert.True(ev.Fire(null, PlayerPos, 0));

            ev.Update(null, PlayerPos, 6000);
            Assert.Equal(0, world.Combats);
            Assert.Equal(1, ev.ActiveCount);
        }

        [Fact]
        public void ExpiredConvoyIsReleased()
        {
            var world = new FakeWorld { LifeMs = 1000 };
            var ev = Create(world);
            Assert.True(ev.Fire(null, PlayerPos, 0));

            ev.Update(null, PlayerPos, 5000);
            Assert.Equal(0, ev.ActiveCount);
            Assert.Equal(2, world.VehiclesDeleted);
            Assert.Equal(4, world.PedsReleased);
        }

        [Fact]
        public void ResetReleasesAll()
        {
            var world = new FakeWorld();
            var ev = Create(world);
            Assert.True(ev.Fire(null, PlayerPos, 0));

            ev.Reset();
            Assert.Equal(0, ev.ActiveCount);
            Assert.Equal(2, world.VehiclesDeleted);
            Assert.Equal(4, world.PedsReleased);
        }

        [Fact]
        public void HostileConvoyBlipsWaitForRevealAndTrackAlpha()
        {
            var world = new FakeWorld
            {
                InVehicle = true,
                HostileTuning = new HostileMotorizedTuning { BlipEnabled = true, PedGroupMax = 4 }
            };
            var ev = Create(world);
            Assert.True(ev.Fire(null, PlayerPos, 0));
            Assert.Equal(4, world.PedBlipsCreated);
            Assert.Equal(2, world.GroupsBound);
            Assert.Equal(0, world.EscortBlipsCreated);
            Assert.Equal(0, world.BlipsCreated);
            Assert.NotEmpty(world.BlipAlphas);
            Assert.All(world.BlipAlphas, a => Assert.Equal(0, a));

            ev.Update(null, PlayerPos, 1000);
            Assert.Equal(0, world.EscortBlipsCreated);
            Assert.Equal(0, world.BlipsCreated);

            world.VehiclePosResult = new WorldPosition(120f, 0f, 30f);
            ev.Update(null, PlayerPos, 2000);
            Assert.Equal(1, world.EscortBlipsCreated);
            Assert.Equal(2, world.BlipsCreated);
            Assert.Contains(255, world.BlipAlphas);
            Assert.Contains(0, world.BlipAlphas);

            world.BlipAlphas.Clear();
            world.InVehicle = false;
            ev.Update(null, PlayerPos, 3000);
            Assert.NotEmpty(world.BlipAlphas);
            Assert.All(world.BlipAlphas, a => Assert.Equal(255, a));
        }

        [Fact]
        public void HostileConvoyDeleteRangeSkipsPedsInVehicle()
        {
            var world = new FakeWorld
            {
                InVehicle = true,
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
        public void HostileConvoyDeleteRangeRemovesOnFootPeds()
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
            Assert.Equal(4, world.PedsReleased);
        }

        [Fact]
        public void HostileConvoyRetaskSkipsCombatDriver()
        {
            var world = new FakeWorld
            {
                PedInCombat = true,
                VehiclePosResult = new WorldPosition(5000f, 5000f, 30f)
            };
            var ev = Create(world);
            Assert.True(ev.Fire(null, PlayerPos, 0));
            Assert.Equal(2, world.DriveTos);

            ev.Update(null, PlayerPos, 6000);
            Assert.Equal(2, world.DriveTos);

            world.PedInCombat = false;
            ev.Update(null, PlayerPos, 12000);
            Assert.Equal(4, world.DriveTos);
        }

        [Fact]
        public void ConstructorRejectsNulls()
        {
            var context = CreateContext();
            var config = TestConfig();
            var rng = new System.Random(1);
            var world = new FakeWorld();
            Assert.Throws<System.ArgumentNullException>(() => new ConvoyEvent(null, config, rng, world));
            Assert.Throws<System.ArgumentNullException>(() => new ConvoyEvent(context, null, rng, world));
            Assert.Throws<System.ArgumentNullException>(() => new ConvoyEvent(context, config, null, world));
            Assert.Throws<System.ArgumentNullException>(() => new ConvoyEvent(context, config, rng, null));
        }
    }
}
