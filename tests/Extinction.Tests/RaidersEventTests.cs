using System.Collections.Generic;
using Extinction.Core;
using Extinction.World;
using Extinction.World.Events;
using GTA;
using GTA.Math;
using Xunit;

namespace Extinction.Tests
{
    public class RaidersEventTests
    {
        private sealed class FakeWorld : IRaidersWorld
        {
            private static T Token<T>() where T : class
            {
                return (T)System.Runtime.Serialization.FormatterServices
                    .GetUninitializedObject(typeof(T));
            }

            public string BaseRaw = "100,200,30";
            public bool RaiderSpawnFails;
            public bool VehicleSpawnFails;
            public bool SeatsFree = true;
            public bool BoardFails;
            public bool NoDriver;
            public bool ExistingDriver;
            public bool VehicleExists = true;
            public bool VehicleAlive = true;
            public Dictionary<Ped, bool> AliveOverrides = new Dictionary<Ped, bool>();
            public bool PropsAlive = true;
            public Prop MissingProp;
            public WorldPosition? RingResult = new WorldPosition(100f, 200f, 30f);
            public WorldPosition? ShelterPos;
            public WorldPosition VehiclePosResult = new WorldPosition(0f, 0f, 30f);
            public bool InVehicle;
            public bool NoPlayer;
            public readonly List<Ped> SpawnedRaiders = new List<Ped>();
            public readonly List<int> LoadoutIndexes = new List<int>();
            public readonly List<Prop> SpawnedProps = new List<Prop>();
            public int CrateSpawns;
            public Ped DriverToken;
            public int Missions;
            public int BlipsDeleted;
            public int PedsReleased;
            public int PedsDeleted;
            public int PropsDeleted;
            public int VehiclesDeleted;
            public int DriveTos;
            public int Leaves;
            public int Combats;
            public readonly Dictionary<string, string> Spots = new Dictionary<string, string>();
            public readonly List<string> AddedCrateTables = new List<string>();
            public readonly List<string> RemovedSpots = new List<string>();
            public readonly List<string> Notified = new List<string>();
            public readonly List<string> Cues = new List<string>();
            public HostileMotorizedTuning HostileTuning = new HostileMotorizedTuning();
            public WorldPosition PedPosResult = new WorldPosition(0f, 0f, 30f);
            public bool PedInCombat;
            public int PedBlipsCreated;
            public int GroupsBound;
            public readonly List<int> BlipAlphas = new List<int>();

            WorldPosition IDropProbes.OpenLanding(float x, float y, float z) => new WorldPosition(x, y, 30f);
            WorldPosition? IDropProbes.Ground(float x, float y, float z) => new WorldPosition(x, y, 30f);
            WorldPosition? IDropProbes.OutdoorGround(float x, float y, float z) => new WorldPosition(x, y, 30f);
            WorldPosition IDropProbes.GroundClamp(float x, float y, float z) => new WorldPosition(x, y, 30f);
            bool IDropProbes.IsWaterAt(WorldPosition pos) => false;

            string IRaidersWorld.BaseConfigRaw() => BaseRaw;

            Ped IRaidersWorld.SpawnRaider(WorldPosition pos, float heading, int loadoutIndex)
            {
                if (RaiderSpawnFails) return null;
                var ped = Token<Ped>();
                SpawnedRaiders.Add(ped);
                LoadoutIndexes.Add(loadoutIndex);
                return ped;
            }

            int IRaidersWorld.PickHeading() => 90;
            Blip IRaidersWorld.CreateBaseBlip(WorldPosition home) => Token<Blip>();

            Prop IRaidersWorld.SpawnCrate(WorldPosition pos, string model)
            {
                CrateSpawns++;
                var prop = Token<Prop>();
                SpawnedProps.Add(prop);
                return prop;
            }

            void IRaidersWorld.SettleCrate(Prop crate, WorldPosition pos) { }

            void IRaidersWorld.AddCrateSpot(string spotName, WorldPosition pos, float radius, string table, long restockMs)
            {
                Spots[spotName] = table;
                AddedCrateTables.Add(table);
            }

            void IRaidersWorld.RemoveSpot(string name)
            {
                Spots.Remove(name);
                RemovedSpots.Add(name);
            }

            Blip IRaidersWorld.AttachCrateBlip(Prop crate, string table) => Token<Blip>();

            void IRaidersWorld.DeleteBlip(Blip blip) => BlipsDeleted++;

            bool IRaidersWorld.ExistsPed(Ped ped) => ped != null;

            bool IRaidersWorld.IsAlivePed(Ped ped)
            {
                if (ped == null) return false;
                bool alive;
                if (AliveOverrides.TryGetValue(ped, out alive)) return alive;
                return true;
            }

            bool IRaidersWorld.ExistsProp(Prop prop) => prop != null && PropsAlive && !ReferenceEquals(prop, MissingProp);
            void IRaidersWorld.ReleasePed(Ped ped) => PedsReleased++;
            void IRaidersWorld.DeletePed(Ped ped) => PedsDeleted++;
            void IRaidersWorld.DeleteProp(Prop prop) => PropsDeleted++;

            WorldPosition? IRaidersWorld.RingPoint(WorldPosition center, float minD, float maxD) => RingResult;

            WorldPosition? IRaidersWorld.ShelterTarget() => ShelterPos;

            Vehicle IRaidersWorld.SpawnVehicle(string model, WorldPosition pos)
            {
                if (VehicleSpawnFails) return null;
                return Token<Vehicle>();
            }

            void IRaidersWorld.MakeMission(Entity entity) => Missions++;
            Blip IRaidersWorld.CreateRaidBlip(Vehicle veh) => Token<Blip>();
            bool IRaidersWorld.IsSeatFree(Vehicle veh, VehicleSeat seat) => SeatsFree;
            bool IRaidersWorld.BoardPed(Ped ped, Vehicle veh, VehicleSeat seat) => !BoardFails;

            Ped IRaidersWorld.GetDriver(Vehicle veh)
            {
                if (NoDriver || !ExistingDriver) return null;
                if (DriverToken == null) DriverToken = Token<Ped>();
                return DriverToken;
            }

            void IRaidersWorld.DriveTo(Ped driver, Vehicle veh, WorldPosition dest, float speed) => DriveTos++;

            bool IRaidersWorld.IsAliveVehicle(Vehicle veh) => veh != null && VehicleExists && VehicleAlive;
            bool IRaidersWorld.ExistsVehicle(Vehicle veh) => veh != null && VehicleExists;
            WorldPosition IRaidersWorld.VehiclePos(Vehicle veh) => VehiclePosResult;
            void IRaidersWorld.LeaveVehicle(Ped ped) => Leaves++;
            void IRaidersWorld.DeleteVehicle(Vehicle veh) => VehiclesDeleted++;
            bool IHostileMotorizedWorld.IsInVehicle(Ped ped) => InVehicle;
            void IRaidersWorld.CombatPed(Ped ped, Ped target) => Combats++;

            Ped IRaidersWorld.GetPlayerPed()
            {
                if (NoPlayer) return null;
                return Token<Ped>();
            }

            long IRaidersWorld.CrateRestockMs() => 60000;
            void IRaidersWorld.Notify(string text) => Notified.Add(text);
            void IRaidersWorld.Cue(string sound, string soundSet) => Cues.Add(sound + "@" + soundSet);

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
            bool IHostileMotorizedWorld.IsInCombat(Ped ped) => PedInCombat;
            WorldPosition IHostileMotorizedWorld.PedPos(Ped ped) => PedPosResult;
        }

        private static GameContext CreateContext()
        {
            var logger = new Logger(null, null, logToFile: false);
            var config = new Configuration();
            return new GameContext(logger, config);
        }

        private static RaidersConfig TestConfig()
        {
            return new RaidersConfig
            {
                Models = new[] { "S_M_M_SECURITY_01" },
                Ammo = 300,
                Garrison = 2,
                SquadMin = 2,
                SquadMax = 2,
                Vehicle = "INSURGENT",
                GarrisonRingMin = 5f,
                GarrisonRingMax = 15f,
                CrateRingMin = 3f,
                CrateRingMax = 6f,
                CrateModel = "ch_prop_ch_crate_01a",
                CrateTables = new[] { "Military", "AirdropMedical" },
                CrateSpotRadius = 4f,
                CrateMaxSlopeDz = 3f,
                CrateSettleTries = 6,
                RaidLifeMs = 600000,
                RaidSpeed = 20f,
                ArriveM = 30f,
                RetaskMs = 5000,
                BaseCheckMs = 60000,
                GarrisonRespawnM = 200f,
                NotifyRaid = "raid!",
                NotifyBaseRaid = "baseraid!",
                NotifyArrived = "arrived!"
            };
        }

        private static RaidersEvent Create(FakeWorld world, RaidersConfig config = null)
        {
            return new RaidersEvent(CreateContext(), config ?? TestConfig(), new System.Random(1), world);
        }

        private static readonly WorldPosition PlayerPos = new WorldPosition(0f, 0f, 30f);

        [Fact]
        public void TypeIsRaiders()
        {
            Assert.Equal(WorldEventType.Raiders, Create(new FakeWorld()).Type);
        }

        [Fact]
        public void StartBaseInvalidDisables()
        {
            var world = new FakeWorld { BaseRaw = "bogus" };
            var ev = Create(world);
            ev.StartBase();
            Assert.False(ev.Fire(null, PlayerPos, 0));
            Assert.Equal(0, ev.ActiveCount);
        }

        [Fact]
        public void StartBaseBuildsGarrisonCratesAndBlip()
        {
            var world = new FakeWorld();
            var ev = Create(world, TestConfig());
            ev.StartBase();
            Assert.Equal(2, world.SpawnedRaiders.Count);
            Assert.Equal(new[] { 0, 1 }, world.LoadoutIndexes.ToArray());
            Assert.Equal(2, world.Spots.Count);
            Assert.True(world.Spots.ContainsKey("RaidersBase-Military"));
            Assert.True(world.Spots.ContainsKey("RaidersBase-AirdropMedical"));
        }

        [Fact]
        public void TickBasePrunesDeadAndRestocksCrates()
        {
            var world = new FakeWorld();
            var ev = Create(world, TestConfig());
            ev.StartBase();
            Assert.Equal(2, world.CrateSpawns);
            foreach (var ped in world.SpawnedRaiders) world.AliveOverrides[ped] = false;
            world.PropsAlive = false;

            ev.TickBase(null, PlayerPos, 60000);
            Assert.Equal(3, world.CrateSpawns);
            ev.TickBase(null, PlayerPos, 120000);
            Assert.Equal(4, world.CrateSpawns);
        }

        [Fact]
        public void TickBaseRestocksTheSpecificMissingCrateTable()
        {
            var world = new FakeWorld();
            var ev = Create(world, TestConfig());
            ev.StartBase();
            world.MissingProp = world.SpawnedProps[0];

            ev.TickBase(Token<Ped>(), new WorldPosition(100f, 200f, 30f), 60000);

            Assert.Equal("Military", world.AddedCrateTables[world.AddedCrateTables.Count - 1]);
            Assert.Contains("RaidersBase-Military", world.RemovedSpots);
            Assert.Equal("Military", world.Spots["RaidersBase-Military"]);
            Assert.Equal("AirdropMedical", world.Spots["RaidersBase-AirdropMedical"]);
        }

        [Fact]
        public void TickBaseRespawnsGarrisonWhenFar()
        {
            var world = new FakeWorld();
            var ev = Create(world, TestConfig());
            ev.StartBase();
            foreach (var ped in world.SpawnedRaiders) world.AliveOverrides[ped] = false;

            ev.TickBase(Token<Ped>(), new WorldPosition(100f, 200f, 30f), 60000);
            Assert.Equal(2, world.SpawnedRaiders.Count);

            ev.TickBase(Token<Ped>(), new WorldPosition(5000f, 5000f, 30f), 120000);
            Assert.Equal(4, world.SpawnedRaiders.Count);
        }

        private static T Token<T>() where T : class
        {
            return (T)System.Runtime.Serialization.FormatterServices
                .GetUninitializedObject(typeof(T));
        }

        [Fact]
        public void TickBaseThrottled()
        {
            var world = new FakeWorld();
            var ev = Create(world, TestConfig());
            ev.StartBase();
            foreach (var ped in world.SpawnedRaiders) world.AliveOverrides[ped] = false;

            ev.TickBase(Token<Ped>(), new WorldPosition(5000f, 5000f, 30f), 60000);
            Assert.Equal(4, world.SpawnedRaiders.Count);
            ev.TickBase(Token<Ped>(), new WorldPosition(5000f, 5000f, 30f), 61000);
            Assert.Equal(4, world.SpawnedRaiders.Count);
        }

        [Fact]
        public void StopBaseReleasesAll()
        {
            var world = new FakeWorld();
            var ev = Create(world, TestConfig());
            ev.StartBase();

            ev.StopBase();
            Assert.Equal(2, world.PedsDeleted);
            Assert.Equal(2, world.PropsDeleted);
            Assert.Equal(3, world.BlipsDeleted);
            Assert.Empty(world.Spots);
        }

        [Fact]
        public void FailedBoardingStillFiresUnboarded()
        {
            var world = new FakeWorld { BoardFails = true, ExistingDriver = true };
            var ev = Create(world);
            ev.StartBase();
            Assert.True(ev.Fire(null, PlayerPos, 0));
            Assert.Equal(1, world.DriveTos);
        }

        [Fact]
        public void FailedRaiderSpawnsReleaseEmptyVehicle()
        {
            var world = new FakeWorld { RaiderSpawnFails = true };
            var ev = Create(world);
            ev.StartBase();
            Assert.False(ev.Fire(null, PlayerPos, 0));
            Assert.Equal(0, world.DriveTos);
            Assert.Equal(0, ev.ActiveCount);
            Assert.Equal(1, world.VehiclesDeleted);
        }

        [Fact]
        public void SecondFireBlockedWhileActive()
        {
            var world = new FakeWorld();
            var ev = Create(world);
            ev.StartBase();
            Assert.True(ev.Fire(null, PlayerPos, 0));
            Assert.False(ev.Fire(null, PlayerPos, 0));
            Assert.Equal(1, ev.ActiveCount);
        }

        [Fact]
        public void NoBaseReturnsFalse()
        {
            Assert.False(Create(new FakeWorld()).Fire(null, PlayerPos, 0));
        }

        [Fact]
        public void VehicleNullReturnsFalse()
        {
            var world = new FakeWorld { VehicleSpawnFails = true };
            var ev = Create(world);
            ev.StartBase();
            Assert.False(ev.Fire(null, PlayerPos, 0));
        }

        [Fact]
        public void NoDriverReleasesAndReturnsFalse()
        {
            var world = new FakeWorld { NoDriver = true, SeatsFree = false };
            var ev = Create(world);
            ev.StartBase();
            Assert.False(ev.Fire(null, PlayerPos, 0));
            Assert.Equal(0, ev.ActiveCount);
            Assert.Equal(1, world.VehiclesDeleted);
        }

        [Fact]
        public void FiresToShelterWhenPresent()
        {
            var world = new FakeWorld { ShelterPos = new WorldPosition(500f, 500f, 30f) };
            var config = TestConfig();
            var ev = Create(world, config);
            ev.StartBase();
            Assert.True(ev.Fire(null, PlayerPos, 1000));
            Assert.Equal("baseraid!", world.Notified[0]);
            Assert.Equal(1, world.DriveTos);
        }

        [Fact]
        public void FiresToPlayerOtherwise()
        {
            var world = new FakeWorld();
            var ev = Create(world, TestConfig());
            ev.StartBase();
            Assert.True(ev.Fire(null, PlayerPos, 1000));
            Assert.Equal("raid!", world.Notified[0]);
            Assert.Equal(1, world.DriveTos);
        }

        [Fact]
        public void WipedRaidIsRemoved()
        {
            var world = new FakeWorld();
            world.AliveOverrides = new Dictionary<Ped, bool>();
            var ev = Create(world);
            ev.StartBase();
            Assert.True(ev.Fire(null, PlayerPos, 0));
            foreach (var ped in world.SpawnedRaiders) world.AliveOverrides[ped] = false;

            // Garrison peds share the pool; kill only raid crew (last two).
            ev.Update(null, PlayerPos, 6000);
            Assert.Equal(0, ev.ActiveCount);
        }

        [Fact]
        public void ArrivalDismountsOnce()
        {
            var world = new FakeWorld { VehiclePosResult = new WorldPosition(0f, 0f, 30f) };
            var config = TestConfig();
            var ev = Create(world, config);
            ev.StartBase();
            Assert.True(ev.Fire(null, PlayerPos, 0));

            ev.Update(null, PlayerPos, 6000);
            Assert.Equal(2, world.Leaves);
            Assert.Equal("arrived!", world.Notified[1]);
            Assert.Contains("ERROR@", world.Cues[0]);
            Assert.Equal(2, world.Combats);

            ev.Update(null, PlayerPos, 7000);
            Assert.Equal(2, world.Combats);
            ev.Update(null, PlayerPos, 12000);
            Assert.Equal(4, world.Combats);
        }

        [Fact]
        public void LostTruckAssaultsOnFoot()
        {
            var world = new FakeWorld { VehicleExists = false };
            var ev = Create(world);
            ev.StartBase();
            Assert.True(ev.Fire(null, PlayerPos, 0));

            ev.Update(null, PlayerPos, 6000);
            Assert.Equal("arrived!", world.Notified[1]);
        }

        [Fact]
        public void DestroyedButExistingTruckAssaultsOnFoot()
        {
            var world = new FakeWorld
            {
                VehicleExists = true,
                VehicleAlive = false,
                VehiclePosResult = new WorldPosition(1000f, 1000f, 30f)
            };
            var ev = Create(world);
            ev.StartBase();
            Assert.True(ev.Fire(null, PlayerPos, 0));

            ev.Update(null, PlayerPos, 6000);

            Assert.Equal("arrived!", world.Notified[1]);
            Assert.Equal(2, world.Combats);
        }

        [Fact]
        public void InVehiclePedsSkipCombat()
        {
            var world = new FakeWorld
            {
                VehiclePosResult = new WorldPosition(0f, 0f, 30f),
                InVehicle = true
            };
            var ev = Create(world);
            ev.StartBase();
            Assert.True(ev.Fire(null, PlayerPos, 0));

            ev.Update(null, PlayerPos, 6000);
            Assert.Equal(0, world.Combats);
        }

        [Fact]
        public void NoPlayerPedSkipsCombat()
        {
            var world = new FakeWorld
            {
                VehiclePosResult = new WorldPosition(0f, 0f, 30f),
                NoPlayer = true
            };
            var ev = Create(world);
            ev.StartBase();
            Assert.True(ev.Fire(null, PlayerPos, 0));

            ev.Update(null, PlayerPos, 6000);
            Assert.Equal(0, world.Combats);
            Assert.Equal(1, ev.ActiveCount);
        }

        [Fact]
        public void ExpiredRaidIsRemoved()
        {
            var world = new FakeWorld();
            var config = TestConfig();
            config.RaidLifeMs = 1000;
            var ev = Create(world, config);
            ev.StartBase();
            Assert.True(ev.Fire(null, PlayerPos, 0));

            ev.Update(null, PlayerPos, 5000);
            Assert.Equal(0, ev.ActiveCount);
            Assert.Equal(1, world.VehiclesDeleted);
        }

        [Fact]
        public void ResetReleasesAll()
        {
            var world = new FakeWorld();
            var ev = Create(world);
            ev.StartBase();
            Assert.True(ev.Fire(null, PlayerPos, 0));

            ev.Reset();
            Assert.Equal(0, ev.ActiveCount);
            Assert.Equal(1, world.VehiclesDeleted);
            Assert.Equal(2, world.PedsReleased);
        }

        [Fact]
        public void HostileRaidersBlipsAndGroupAreAppliedWhenEnabled()
        {
            var world = new FakeWorld
            {
                InVehicle = true,
                ExistingDriver = true,
                HostileTuning = new HostileMotorizedTuning { BlipEnabled = true, PedGroupMax = 2 }
            };
            var ev = Create(world);
            ev.StartBase();
            Assert.True(ev.Fire(null, PlayerPos, 0));

            Assert.Equal(2, world.PedBlipsCreated);
            Assert.Equal(1, world.GroupsBound);
            Assert.Contains(0, world.BlipAlphas);
            Assert.Contains(255, world.BlipAlphas);
        }

        [Fact]
        public void HostileRaidersRetaskSkipsCombatDriver()
        {
            var world = new FakeWorld
            {
                PedInCombat = true,
                InVehicle = true,
                ExistingDriver = true,
                VehiclePosResult = new WorldPosition(5000f, 5000f, 30f)
            };
            var ev = Create(world);
            ev.StartBase();
            Assert.True(ev.Fire(null, PlayerPos, 0));
            Assert.Equal(1, world.DriveTos);

            ev.Update(null, PlayerPos, 6000);
            Assert.Equal(1, world.DriveTos);

            world.PedInCombat = false;
            ev.Update(null, PlayerPos, 12000);
            Assert.Equal(2, world.DriveTos);
        }

        [Fact]
        public void HostileRaidersDeleteRangeSkipsPedsInVehicle()
        {
            var world = new FakeWorld
            {
                InVehicle = true,
                HostileTuning = new HostileMotorizedTuning { DeleteRangeM = 100f },
                PedPosResult = new WorldPosition(500f, 0f, 30f),
                VehiclePosResult = new WorldPosition(5000f, 5000f, 30f)
            };
            var ev = Create(world);
            ev.StartBase();
            Assert.True(ev.Fire(null, PlayerPos, 0));

            ev.Update(null, PlayerPos, 1000);
            Assert.Equal(1, ev.ActiveCount);
            Assert.Equal(0, world.PedsReleased);
        }

        [Fact]
        public void HostileRaidersDeleteRangeRemovesOnFootPeds()
        {
            var world = new FakeWorld
            {
                HostileTuning = new HostileMotorizedTuning { DeleteRangeM = 100f },
                PedPosResult = new WorldPosition(500f, 0f, 30f),
                VehiclePosResult = new WorldPosition(5000f, 5000f, 30f)
            };
            var ev = Create(world);
            ev.StartBase();
            Assert.True(ev.Fire(null, PlayerPos, 0));

            ev.Update(null, PlayerPos, 1000);
            Assert.Equal(0, ev.ActiveCount);
            Assert.Equal(2, world.PedsReleased);
        }

        [Fact]
        public void ConstructorRejectsNulls()
        {
            var context = CreateContext();
            var config = TestConfig();
            var rng = new System.Random(1);
            var world = new FakeWorld();
            Assert.Throws<System.ArgumentNullException>(() => new RaidersEvent(null, config, rng, world));
            Assert.Throws<System.ArgumentNullException>(() => new RaidersEvent(context, null, rng, world));
            Assert.Throws<System.ArgumentNullException>(() => new RaidersEvent(context, config, null, world));
            Assert.Throws<System.ArgumentNullException>(() => new RaidersEvent(context, config, rng, null));
        }
    }
}
