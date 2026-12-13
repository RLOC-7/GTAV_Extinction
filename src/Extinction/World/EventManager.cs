using System;
using System.Collections.Generic;
using Extinction.Core;
using Extinction.Loot;
using Extinction.Noise;
using Extinction.UI;
using Extinction.Zombies;
using GTA;
using GTA.Math;
using GTA.Native;
using GTA.UI;

namespace Extinction.World
{
    public sealed partial class EventManager : IGameSystem, IFrequencyTickable
    {
        private readonly GameContext _context;
        private readonly Random _rng = new Random();
        private readonly Dictionary<WorldEventType, long> _lastMs = new Dictionary<WorldEventType, long>();
        private readonly ActiveEventRegistry<ActiveEvent> _active = new ActiveEventRegistry<ActiveEvent>();
        private readonly ActiveEventLifecycle<ActiveEvent> _activeLifecycle;
        private readonly ActiveEventCleanup _activeEventCleanup;
        private long _spotSeq;

        private WorldPosition? _raiderBase;
        private readonly List<Ped> _raiderGarrison = new List<Ped>();
        private readonly List<Prop> _raiderCrates = new List<Prop>();
        private readonly List<Blip> _raiderBlips = new List<Blip>();
        private long _raiderCheckMs;
        private long _raiderRestockMs = 1800000;

        private ZombieManager _zombieManager;
        private NoiseManager _noiseManager;
        private LootManager _lootManager;
        private Zones.ZoneManager _zoneManager;
        private Shelter.ShelterManager _shelterManager;

        private bool _enabled = true;
        private EventDirectorConfig _director = new EventDirectorConfig();
        private OutbreakConfig _outbreak = new OutbreakConfig();
        private LootersConfig _looters = new LootersConfig();
        private RescueConfig _rescue = new RescueConfig();
        private RaidersConfig _raiders = new RaidersConfig();
        private HuntersConfig _hunters = new HuntersConfig();
        private ConvoyConfig _convoy = new ConvoyConfig();
        private WeaponHash[] _raiderGuns = new WeaponHash[0];
        private WeaponHash[] _convoyGuns = new WeaponHash[0];
        private SupplyDropConfig _dropConfig = new SupplyDropConfig();
        private HelicopterConfig _heliConfig = new HelicopterConfig();
        private readonly System.Collections.Generic.List<AirdropLocation> _airdropLocations = new System.Collections.Generic.List<AirdropLocation>();

        public System.Collections.Generic.IReadOnlyList<AirdropLocation> AirdropLocations => _airdropLocations;

        public EventManager(GameContext context)
        {
            _context = context;
            _activeLifecycle = new ActiveEventLifecycle<ActiveEvent>(_active);
            _activeEventCleanup = new ActiveEventCleanup(context, StopDropSmoke, Loot);
        }

        public TickFrequency TickFrequency => TickFrequency.Regular;

        private Logger Logger => _context.Logger;

        /// <summary>
        /// Releases active world events and persistent raider-base entities.
        /// Called once when the game system is shutting down.
        /// </summary>
        public void Shutdown()
        {
            _enabled = false;

            // Active-event cleanup owns the entities and auxiliary resources
            // associated with each registered event.
            try
            {
                _activeLifecycle.Clear(CleanupActive);
            }
            catch (Exception ex)
            {
                Logger.Warning("Failed to clean up active events during shutdown: {0}", ex.Message);
            }

            // Raider-base entities are managed separately from ActiveEvent.
            foreach (var ped in _raiderGarrison)
            {
                try
                {
                    if (ped != null && ped.Exists()) ped.Delete();
                }
                catch (Exception ex)
                {
                    Logger.Debug("Failed to remove raider garrison ped during shutdown: {0}", ex.Message);
                }
            }
            _raiderGarrison.Clear();

            foreach (var crate in _raiderCrates)
            {
                try
                {
                    if (crate != null && crate.Exists()) crate.Delete();
                }
                catch (Exception ex)
                {
                    Logger.Debug("Failed to remove raider base crate during shutdown: {0}", ex.Message);
                }
            }
            _raiderCrates.Clear();

            foreach (var blip in _raiderBlips)
            {
                try
                {
                    if (blip != null) blip.Delete();
                }
                catch (Exception ex)
                {
                    Logger.Debug("Failed to remove raider base blip during shutdown: {0}", ex.Message);
                }
            }
            _raiderBlips.Clear();

            _raiderBase = null;
        }

        public void Initialize()
        {
            var cfg = _context.Configuration;
            Logger.Info("Event system initialized (enabled={0}).", cfg.GetBool("Events", "Enabled", true));
            _enabled = cfg.GetBool("Events", "Enabled", true);
            _director = new EventDirectorConfig
            {
                NotifyEnabled = cfg.GetBool("Events", "NotifyEnabled", true),
                EventAudioEnabled = cfg.GetBool("Events", "EventAudioEnabled", true),
                SafeAllowsRescue = cfg.GetBool("Events", "SafeAllowsRescue", false),
                NightChanceMult = Math.Max(0.0, cfg.GetDouble("Events", "NightChanceMult", 1.0)),
                SunriseHour = cfg.GetInt("Events", "SunriseHour", cfg.GetInt("Director", "SunriseHour", 6)),
                SunsetHour = cfg.GetInt("Events", "SunsetHour", cfg.GetInt("Director", "SunsetHour", 18)),
                MinPlayerSpeedMps = Math.Max(0f, (float)cfg.GetDouble("Events", "MinPlayerSpeedMps", 0.0)),
                ThreatMultSafe = Math.Max(0.0, cfg.GetDouble("Events", "ThreatChanceMult_Safe", 1.0)),
                ThreatMultLow = Math.Max(0.0, cfg.GetDouble("Events", "ThreatChanceMult_Low", 1.0)),
                ThreatMultMedium = Math.Max(0.0, cfg.GetDouble("Events", "ThreatChanceMult_Medium", 1.0)),
                ThreatMultHigh = Math.Max(0.0, cfg.GetDouble("Events", "ThreatChanceMult_High", 1.0)),
                ThreatMultExtreme = Math.Max(0.0, cfg.GetDouble("Events", "ThreatChanceMult_Extreme", 1.0)),
                ThreatMultWilderness = Math.Max(0.0, cfg.GetDouble("Events", "ThreatChanceMult_Wilderness", 1.0))
            };
            var outbreakDefaults = new OutbreakConfig();
            int outbreakMin = Math.Max(0, cfg.GetInt("Event.Outbreak", "CountMin", outbreakDefaults.CountMin));
            _outbreak = new OutbreakConfig
            {
                CountMin = outbreakMin,
                CountMax = Math.Max(outbreakMin, cfg.GetInt("Event.Outbreak", "CountMax", outbreakDefaults.CountMax)),
                RingMin = Math.Max(0f, (float)cfg.GetDouble("Event.Outbreak", "RingMin", outbreakDefaults.RingMin)),
                RingMax = Math.Max(1f, (float)cfg.GetDouble("Event.Outbreak", "RingMax", outbreakDefaults.RingMax)),
                ClusterRadius = Math.Max(0f, (float)cfg.GetDouble("Event.Outbreak", "ClusterRadius", outbreakDefaults.ClusterRadius)),
                ScreamRadius = Math.Max(0f, (float)cfg.GetDouble("Event.Outbreak", "ScreamRadius", outbreakDefaults.ScreamRadius)),
                NightCountMult = Math.Max(0.0, cfg.GetDouble("Event.Outbreak", "NightCountMult", outbreakDefaults.NightCountMult)),
                NotifyAlert = cfg.GetString("Event.Outbreak", "NotifyAlert", outbreakDefaults.NotifyAlert)
            };
            if (_outbreak.RingMax < _outbreak.RingMin) _outbreak.RingMax = _outbreak.RingMin + 1f;
            var lootersDefaults = new LootersConfig();
            int lootersCount = Math.Max(0, cfg.GetInt("Event.Looters", "Count", lootersDefaults.Count));
            _looters = new LootersConfig
            {
                Models = LootersPolicy.ParseModels(cfg.GetString("Event.Looters", "Models", null), lootersDefaults.Models),
                Count = lootersCount,
                SpotSearchRadius = Math.Max(0f, (float)cfg.GetDouble("Event.Looters", "SpotSearchRadius", lootersDefaults.SpotSearchRadius)),
                RingMin = Math.Max(0f, (float)cfg.GetDouble("Event.Looters", "RingMin", lootersDefaults.RingMin)),
                RingMax = Math.Max(1f, (float)cfg.GetDouble("Event.Looters", "RingMax", lootersDefaults.RingMax)),
                AggroM = Math.Max(0f, (float)cfg.GetDouble("Event.Looters", "AggroM", lootersDefaults.AggroM)),
                ArriveM = Math.Max(0f, (float)cfg.GetDouble("Event.Looters", "ArriveM", lootersDefaults.ArriveM)),
                StripRadiusM = Math.Max(0f, (float)cfg.GetDouble("Event.Looters", "StripRadiusM", lootersDefaults.StripRadiusM)),
                LifeMs = Math.Max(60000, cfg.GetInt("Event.Looters", "LifeMs", (int)lootersDefaults.LifeMs)),
                WalkSpeed = Math.Max(0.1f, (float)cfg.GetDouble("Event.Looters", "WalkSpeed", lootersDefaults.WalkSpeed)),
                NotifyAlert = cfg.GetString("Event.Looters", "NotifyAlert", lootersDefaults.NotifyAlert),
                NotifyStrip = cfg.GetString("Event.Looters", "NotifyStrip", lootersDefaults.NotifyStrip)
            };
            if (_looters.RingMax < _looters.RingMin) _looters.RingMax = _looters.RingMin + 1f;
            var rescueDefaults = new RescueConfig();
            int attackersMax = Math.Max(0, cfg.GetInt("Event.Rescue", "AttackersMax", rescueDefaults.AttackersMax));
            _rescue = new RescueConfig
            {
                RingMin = Math.Max(0f, (float)cfg.GetDouble("Event.Rescue", "RingMin", rescueDefaults.RingMin)),
                RingMax = Math.Max(1f, (float)cfg.GetDouble("Event.Rescue", "RingMax", rescueDefaults.RingMax)),
                AttackersMax = attackersMax,
                AttackerRingMin = Math.Max(0f, (float)cfg.GetDouble("Event.Rescue", "AttackerRingMin", rescueDefaults.AttackerRingMin)),
                AttackerRingMax = Math.Max(1f, (float)cfg.GetDouble("Event.Rescue", "AttackerRingMax", rescueDefaults.AttackerRingMax)),
                ScreamRadius = Math.Max(0f, (float)cfg.GetDouble("Event.Rescue", "ScreamRadius", rescueDefaults.ScreamRadius)),
                LifeMs = Math.Max(60000, cfg.GetInt("Event.Rescue", "LifeMs", (int)rescueDefaults.LifeMs)),
                ThreatScanM = Math.Max(0f, (float)cfg.GetDouble("Event.Rescue", "ThreatScanM", rescueDefaults.ThreatScanM)),
                RescueRadiusM = Math.Max(1f, (float)cfg.GetDouble("Event.Rescue", "RescueRadiusM", rescueDefaults.RescueRadiusM)),
                RewardGold = Math.Max(0, cfg.GetInt("Event.Rescue", "RewardGold", rescueDefaults.RewardGold)),
                RewardBandage = Math.Max(0, cfg.GetInt("Event.Rescue", "RewardBandage", rescueDefaults.RewardBandage)),
                BlipSprite = cfg.GetString("Event.Rescue", "BlipSprite", rescueDefaults.BlipSprite),
                BlipColor = cfg.GetString("Event.Rescue", "BlipColor", rescueDefaults.BlipColor),
                BlipName = cfg.GetString("Event.Rescue", "BlipName", rescueDefaults.BlipName),
                NotifyAlert = cfg.GetString("Event.Rescue", "NotifyAlert", rescueDefaults.NotifyAlert),
                NotifyLost = cfg.GetString("Event.Rescue", "NotifyLost", rescueDefaults.NotifyLost),
                NotifySaved = cfg.GetString("Event.Rescue", "NotifySaved", rescueDefaults.NotifySaved)
            };
            if (_rescue.RingMax < _rescue.RingMin) _rescue.RingMax = _rescue.RingMin + 1f;
            if (_rescue.AttackerRingMax < _rescue.AttackerRingMin) _rescue.AttackerRingMax = _rescue.AttackerRingMin + 1f;
            var raidersDefaults = new RaidersConfig();
            int raiderSquadMin = Math.Max(1, cfg.GetInt("Event.Raiders", "SquadMin", raidersDefaults.SquadMin));
            _raiders = new RaidersConfig
            {
                Models = LootersPolicy.ParseModels(cfg.GetString("Event.Raiders", "Models", null), raidersDefaults.Models),
                Loadout = LootersPolicy.ParseModels(cfg.GetString("Event.Raiders", "Loadout", null), new string[0]),
                Ammo = Math.Max(1, cfg.GetInt("Event.Raiders", "Ammo", raidersDefaults.Ammo)),
                Garrison = Math.Max(0, cfg.GetInt("Event.Raiders", "Garrison", raidersDefaults.Garrison)),
                SquadMin = raiderSquadMin,
                SquadMax = Math.Max(raiderSquadMin, cfg.GetInt("Event.Raiders", "SquadMax", raidersDefaults.SquadMax)),
                Vehicle = cfg.GetString("Event.Raiders", "Vehicle", raidersDefaults.Vehicle),
                GarrisonRingMin = Math.Max(0f, (float)cfg.GetDouble("Event.Raiders", "GarrisonRingMin", raidersDefaults.GarrisonRingMin)),
                GarrisonRingMax = Math.Max(1f, (float)cfg.GetDouble("Event.Raiders", "GarrisonRingMax", raidersDefaults.GarrisonRingMax)),
                CrateRingMin = Math.Max(0f, (float)cfg.GetDouble("Event.Raiders", "CrateRingMin", raidersDefaults.CrateRingMin)),
                CrateRingMax = Math.Max(1f, (float)cfg.GetDouble("Event.Raiders", "CrateRingMax", raidersDefaults.CrateRingMax)),
                CrateModel = cfg.GetString("Event.Raiders", "CrateModel", raidersDefaults.CrateModel),
                CrateTables = LootersPolicy.ParseModels(cfg.GetString("Event.Raiders", "CrateTables", null), raidersDefaults.CrateTables),
                CrateSpotRadius = Math.Max(1f, (float)cfg.GetDouble("Event.Raiders", "CrateSpotRadius", raidersDefaults.CrateSpotRadius)),
                RaidLifeMs = Math.Max(60000, cfg.GetInt("Event.Raiders", "RaidLifeMs", (int)raidersDefaults.RaidLifeMs)),
                RaidSpeed = Math.Max(5f, (float)cfg.GetDouble("Event.Raiders", "RaidSpeed", raidersDefaults.RaidSpeed)),
                ArriveM = Math.Max(5f, (float)cfg.GetDouble("Event.Raiders", "ArriveM", raidersDefaults.ArriveM)),
                RetaskMs = Math.Max(1000, cfg.GetInt("Event.Raiders", "RetaskMs", (int)raidersDefaults.RetaskMs)),
                BaseCheckMs = Math.Max(10000, cfg.GetInt("Event.Raiders", "BaseCheckMs", (int)raidersDefaults.BaseCheckMs)),
                GarrisonRespawnM = Math.Max(50f, (float)cfg.GetDouble("Event.Raiders", "GarrisonRespawnM", raidersDefaults.GarrisonRespawnM)),
                BlipColor = cfg.GetString("Event.Raiders", "BlipColor", raidersDefaults.BlipColor),
                BlipName = cfg.GetString("Event.Raiders", "BlipName", raidersDefaults.BlipName),
                BaseBlipName = cfg.GetString("Event.Raiders", "BaseBlipName", raidersDefaults.BaseBlipName),
                NotifyRaid = cfg.GetString("Event.Raiders", "NotifyRaid", raidersDefaults.NotifyRaid),
                NotifyBaseRaid = cfg.GetString("Event.Raiders", "NotifyBaseRaid", raidersDefaults.NotifyBaseRaid),
                NotifyArrived = cfg.GetString("Event.Raiders", "NotifyArrived", raidersDefaults.NotifyArrived)
            };
            if (string.IsNullOrWhiteSpace(_raiders.Vehicle)) _raiders.Vehicle = raidersDefaults.Vehicle;
            if (string.IsNullOrWhiteSpace(_raiders.CrateModel)) _raiders.CrateModel = raidersDefaults.CrateModel;
            if (_raiders.GarrisonRingMax < _raiders.GarrisonRingMin) _raiders.GarrisonRingMax = _raiders.GarrisonRingMin + 1f;
            if (_raiders.CrateRingMax < _raiders.CrateRingMin) _raiders.CrateRingMax = _raiders.CrateRingMin + 1f;
            _raiderGuns = ParseLoadout(_raiders.Loadout, new WeaponHash[]
            {
                WeaponHash.CarbineRifleMk2,
                WeaponHash.SpecialCarbineMk2,
                WeaponHash.CombatMGMk2,
                WeaponHash.AssaultrifleMk2
            });
            var huntersDefaults = new HuntersConfig();
            _hunters = new HuntersConfig
            {
                CarModels = LootersPolicy.ParseModels(cfg.GetString("Event.Hunters", "CarModels", null), huntersDefaults.CarModels),
                Speed = Math.Max(5f, (float)cfg.GetDouble("Event.Hunters", "Speed", huntersDefaults.Speed)),
                BlipColor = cfg.GetString("Event.Hunters", "BlipColor", huntersDefaults.BlipColor),
                BlipName = cfg.GetString("Event.Hunters", "BlipName", huntersDefaults.BlipName),
                NotifyAlert = cfg.GetString("Event.Hunters", "NotifyAlert", huntersDefaults.NotifyAlert),
                NotifyArrived = cfg.GetString("Event.Hunters", "NotifyArrived", huntersDefaults.NotifyArrived)
            };
            var convoyDefaults = new ConvoyConfig();
            _convoy = new ConvoyConfig
            {
                Models = LootersPolicy.ParseModels(cfg.GetString("Event.Convoy", "Models", null), convoyDefaults.Models),
                CrewModel = cfg.GetString("Event.Convoy", "CrewModel", convoyDefaults.CrewModel),
                CrewPerVehicle = Math.Max(1, Math.Min(4, cfg.GetInt("Event.Convoy", "CrewPerVehicle", convoyDefaults.CrewPerVehicle))),
                Speed = Math.Max(5f, (float)cfg.GetDouble("Event.Convoy", "Speed", convoyDefaults.Speed)),
                FormationSpacing = Math.Max(0f, (float)cfg.GetDouble("Event.Convoy", "FormationSpacing", convoyDefaults.FormationSpacing)),
                Loadout = LootersPolicy.ParseModels(cfg.GetString("Event.Convoy", "Loadout", null), new string[0]),
                Ammo = Math.Max(1, cfg.GetInt("Event.Convoy", "Ammo", convoyDefaults.Ammo)),
                Routes = ConvoyRoutePolicy.ParseRouteIds(cfg.GetString("Event.Convoy", "Routes", null), ConvoyRoutePolicy.Routes().Length),
                CombatRetaskMs = Math.Max(1000, cfg.GetInt("Event.Convoy", "CombatRetaskMs", (int)convoyDefaults.CombatRetaskMs)),
                CargoBlastNoiseRadius = Math.Max(0f, (float)cfg.GetDouble("Event.Convoy", "CargoBlastNoiseRadius", convoyDefaults.CargoBlastNoiseRadius)),
                BlipColor = cfg.GetString("Event.Convoy", "BlipColor", convoyDefaults.BlipColor),
                BlipName = cfg.GetString("Event.Convoy", "BlipName", convoyDefaults.BlipName),
                NotifySighted = cfg.GetString("Event.Convoy", "NotifySighted", convoyDefaults.NotifySighted),
                NotifyAlert = cfg.GetString("Event.Convoy", "NotifyAlert", convoyDefaults.NotifyAlert),
                NotifyCargo = cfg.GetString("Event.Convoy", "NotifyCargo", convoyDefaults.NotifyCargo),
                NotifyEscaped = cfg.GetString("Event.Convoy", "NotifyEscaped", convoyDefaults.NotifyEscaped)
            };
            if (string.IsNullOrWhiteSpace(_convoy.CrewModel)) _convoy.CrewModel = convoyDefaults.CrewModel;
            _convoyGuns = ParseLoadout(_convoy.Loadout, new WeaponHash[]
            {
                WeaponHash.CarbineRifle,
                WeaponHash.CombatMG,
                WeaponHash.AssaultRifle
            });
            _dropConfig = new SupplyDropConfig
            {
                RingMin = Math.Max(10f, (float)cfg.GetDouble("Events", "DropRingMin", 250.0)),
                RingMax = Math.Max(20f, (float)cfg.GetDouble("Events", "DropRingMax", 600.0)),
                SkyHeight = Math.Max(20f, (float)cfg.GetDouble("Events", "DropSkyHeight", 60.0)),
                FallMs = Math.Max(1000, cfg.GetInt("Events", "DropFallMs", 8000)),
                SpotRadius = Math.Max(1f, (float)cfg.GetDouble("Events", "DropSpotRadius", 4.0)),
                SpotLifeMs = Math.Max(60000, cfg.GetInt("Events", "DropSpotLifeMs", cfg.GetInt("Events", "SupplyDropSpotMs", 1800000))),
                FlareIntervalMs = Math.Max(5000, cfg.GetInt("Events", "DropFlareMs", 25000)),
                WarnBeforeMs = Math.Max(10000, cfg.GetInt("Events", "DropWarnMs", 60000)),
                GuardCount = Math.Max(0, cfg.GetInt("Events", "DropGuards", 6)),
                HostileMin = Math.Max(0, cfg.GetInt("Events", "DropHostileMin", 2)),
                HostileMax = Math.Max(0, cfg.GetInt("Events", "DropHostileMax", 3)),
                MedicalWeight = Math.Max(0, cfg.GetDouble("Events", "DropMedicalW", 0.15)),
                BaseWeight = Math.Max(0, cfg.GetDouble("Events", "DropBaseW", 0.25)),
                DropRolls = Math.Max(1, cfg.GetInt("Events", "DropRolls", 4)),
                DropWeaponMin = Math.Max(0, cfg.GetInt("Events", "DropWeaponMin", 3)),
                DropWeaponMax = Math.Max(0, cfg.GetInt("Events", "DropWeaponMax", 5)),
                PlaneModel = cfg.GetString("Events", "DropPlaneModel", "TITAN"),
                FlybyDistance = Math.Max(300f, (float)cfg.GetDouble("Events", "DropFlybyDistance", 2500.0)),
                FlybySpeed = Math.Max(20f, (float)cfg.GetDouble("Events", "DropFlybySpeed", 60.0)),
                FlybyAltitude = Math.Max(60f, (float)cfg.GetDouble("Events", "DropFlybyAltitude", 150.0)),
                ReleaseRadius = Math.Max(10f, (float)cfg.GetDouble("Events", "DropReleaseRadius", 40.0)),
                ReleaseDamp = Math.Min(1.0, Math.Max(0.0, cfg.GetDouble("Events", "DropReleaseDamp", 0.15))),
                FlybyTimeoutMs = Math.Max(30000, cfg.GetInt("Events", "DropFlybyTimeoutMs", 150000)),
                StreamGraceMs = Math.Max(1000, cfg.GetInt("Events", "DropStreamGraceMs", 5000)),
                Gravity = Math.Max(1f, (float)cfg.GetDouble("Events", "DropGravity", 9.8)),
                TerminalVelocity = Math.Max(2f, (float)cfg.GetDouble("Events", "DropTerminalVelocity", 8.0)),
                ChuteDelayMs = Math.Max(0, cfg.GetInt("Events", "DropChuteDelayMs", 1500)),
                WindX = (float)cfg.GetDouble("Events", "DropWindX", 0.0),
                WindY = (float)cfg.GetDouble("Events", "DropWindY", 0.0),
                Smoke = cfg.GetBool("Events", "DropSmoke", true),
                SmokeAsset = cfg.GetString("Events", "DropSmokeAsset", "core"),
                SmokeEffect = cfg.GetString("Events", "DropSmokeEffect", "exp_grd_flare"),
                HostileRadius = Math.Max(30f, (float)cfg.GetDouble("Events", "DropHostileRadius", 145.0)),
                CrateBlipRadius = Math.Max(10f, (float)cfg.GetDouble("Events", "DropCrateBlipRadius", 50.0)),
                SniperFirst = cfg.GetBool("Events", "DropSniperFirst", true),
                EscapeVehicle = cfg.GetBool("Events", "DropEscapeVehicle", true),
                FlybyEnabled = cfg.GetBool("Events", "DropFlybyEnabled", true),
                AircraftTriggerDistance = Math.Max(100f, (float)cfg.GetDouble("Events", "DropAircraftTriggerDistance", 500.0)),
                ZoneRadius = Math.Max(30f, (float)cfg.GetDouble("Events", "DropZoneRadius", 200.0)),
                JeepModel = cfg.GetString("Events", "DropJeepModel", "MESA3"),
                ReleaseRetryMax = Math.Max(1, cfg.GetInt("Events", "DropReleaseRetryMax", 4)),
                ReleaseRetryEveryMs = Math.Max(5000, cfg.GetInt("Events", "DropReleaseRetryEveryMs", 15000)),
                ReleaseRetryWindowMs = Math.Max(15000, cfg.GetInt("Events", "DropReleaseRetryWindowMs", 60000)),
                ReleaseClampM = Math.Max(100f, (float)cfg.GetDouble("Events", "DropReleaseClampM", 300.0)),
                LocateMinM = Math.Max(0f, (float)cfg.GetDouble("Events", "DropLocateMinM", 400.0)),
                LocateMaxM = Math.Max(100f, (float)cfg.GetDouble("Events", "DropLocateMaxM", 2500.0)),
                MaxSlopeDz = Math.Max(0f, (float)cfg.GetDouble("Events", "DropMaxSlopeDz", 3.0)),
                GuardLeashM = Math.Max(0f, (float)cfg.GetDouble("Events", "DropGuardLeashM", 40.0)),
                EvacDriveM = Math.Max(100f, (float)cfg.GetDouble("Events", "DropEvacDriveM", 400.0)),
                EvacFinishM = Math.Max(100f, (float)cfg.GetDouble("Events", "DropEvacFinishM", 350.0)),
                EvacTimeoutMs = Math.Max(15000, cfg.GetInt("Events", "DropEvacTimeoutMs", 60000))
            };
            if (string.IsNullOrWhiteSpace(_dropConfig.JeepModel)) _dropConfig.JeepModel = "MESA3";
            if (_dropConfig.RingMax < _dropConfig.RingMin) _dropConfig.RingMax = _dropConfig.RingMin + 10f;
            if (_dropConfig.LocateMaxM < _dropConfig.LocateMinM) _dropConfig.LocateMaxM = _dropConfig.LocateMinM;
            if (_dropConfig.HostileMax < _dropConfig.HostileMin) _dropConfig.HostileMax = _dropConfig.HostileMin;
            if (_dropConfig.DropWeaponMax < _dropConfig.DropWeaponMin) _dropConfig.DropWeaponMax = _dropConfig.DropWeaponMin;
            var dropDefaults = new SupplyDropConfig();
            _dropConfig.BlipColorName = cfg.GetString("Event.SupplyDrop", "BlipColor", dropDefaults.BlipColorName);
            _dropConfig.CrateBlipSprite = cfg.GetString("Event.SupplyDrop", "CrateBlipSprite", dropDefaults.CrateBlipSprite);
            _dropConfig.NotifyPlaced = cfg.GetString("Event.SupplyDrop", "NotifyPlaced", dropDefaults.NotifyPlaced);
            _dropConfig.NotifyNoSite = cfg.GetString("Event.SupplyDrop", "NotifyNoSite", dropDefaults.NotifyNoSite);
            _dropConfig.NotifyFailed = cfg.GetString("Event.SupplyDrop", "NotifyFailed", dropDefaults.NotifyFailed);
            _dropConfig.NotifyLaunched = cfg.GetString("Event.SupplyDrop", "NotifyLaunched", dropDefaults.NotifyLaunched);
            _dropConfig.NotifyLanded = cfg.GetString("Event.SupplyDrop", "NotifyLanded", dropDefaults.NotifyLanded);
            _dropConfig.NotifyEmptied = cfg.GetString("Event.SupplyDrop", "NotifyEmptied", dropDefaults.NotifyEmptied);
            _dropConfig.NotifyExpiring = cfg.GetString("Event.SupplyDrop", "NotifyExpiring", dropDefaults.NotifyExpiring);
            _dropConfig.NotifyHostileZone = cfg.GetString("Event.SupplyDrop", "NotifyHostileZone", dropDefaults.NotifyHostileZone);
            _dropConfig.NotifyHostiles = cfg.GetString("Event.SupplyDrop", "NotifyHostiles", dropDefaults.NotifyHostiles);
            _dropConfig.NotifyAnnounced = cfg.GetString("Event.SupplyDrop", "NotifyAnnounced", dropDefaults.NotifyAnnounced);
            _dropConfig.NotifyExpired = cfg.GetString("Event.SupplyDrop", "NotifyExpired", dropDefaults.NotifyExpired);
            LoadAirdropLocations();
            _heliConfig = new HelicopterConfig
            {
                RingMin = Math.Max(50f, (float)cfg.GetDouble("Events", "HeliRingMin", 200.0)),
                RingMax = Math.Max(100f, (float)cfg.GetDouble("Events", "HeliRingMax", 300.0)),
                Altitude = Math.Max(40f, (float)cfg.GetDouble("Events", "HeliAltitude", 120.0)),
                Speed = Math.Max(5f, (float)cfg.GetDouble("Events", "HeliSpeed", 25.0)),
                LifeMs = Math.Max(30000, cfg.GetInt("Events", "HeliLifeMs", 90000)),
                NoiseIntervalMs = Math.Max(1000, cfg.GetInt("Events", "HeliNoiseMs", 5000)),
                NoiseRadius = Math.Max(20f, (float)cfg.GetDouble("Events", "HeliNoiseRadius", 120.0)),
                DespawnDistance = Math.Max(500f, (float)cfg.GetDouble("Events", "HeliDespawnDistance", 2000.0)),
                WreckLifeMs = Math.Max(60000, cfg.GetInt("Events", "HeliWreckLifeMs", 600000)),
                WreckSpotRadius = Math.Max(1f, (float)cfg.GetDouble("Events", "HeliSpotRadius", 4.0)),
                WreckLootTable = cfg.GetString("Events", "HeliLootTable", "Military")
            };
            if (string.IsNullOrWhiteSpace(_heliConfig.WreckLootTable)) _heliConfig.WreckLootTable = "Military";
            if (_heliConfig.RingMax < _heliConfig.RingMin) _heliConfig.RingMax = _heliConfig.RingMin + 50f;
            var heliDefaults = new HelicopterConfig();
            _heliConfig.Model = cfg.GetString("Event.Helicopter", "Model", heliDefaults.Model);
            _heliConfig.PilotModel = cfg.GetString("Event.Helicopter", "PilotModel", heliDefaults.PilotModel);
            _heliConfig.CrashNoiseRadius = Math.Max(0f, (float)cfg.GetDouble("Event.Helicopter", "CrashNoiseRadius", heliDefaults.CrashNoiseRadius));
            _heliConfig.CrashBlipSprite = cfg.GetString("Event.Helicopter", "CrashBlipSprite", heliDefaults.CrashBlipSprite);
            _heliConfig.CrashBlipColor = cfg.GetString("Event.Helicopter", "CrashBlipColor", heliDefaults.CrashBlipColor);
            _heliConfig.CrashBlipName = cfg.GetString("Event.Helicopter", "CrashBlipName", heliDefaults.CrashBlipName);
            _heliConfig.NotifyRecon = cfg.GetString("Event.Helicopter", "NotifyRecon", heliDefaults.NotifyRecon);
            _heliConfig.NotifyCrash = cfg.GetString("Event.Helicopter", "NotifyCrash", heliDefaults.NotifyCrash);
            if (string.IsNullOrWhiteSpace(_heliConfig.Model)) _heliConfig.Model = heliDefaults.Model;
            if (string.IsNullOrWhiteSpace(_heliConfig.PilotModel)) _heliConfig.PilotModel = heliDefaults.PilotModel;
            _raiderRestockMs = Math.Max(60000, cfg.GetInt("Events", "RaidersRestockMs", 1800000));
            SpawnRaiderBase();
        }

        /// <summary>
        /// Fase 1 airdrop: loads fixed [Airdrop.*] points (Pos/Center,
        /// Heading, DropRadius, AircraftHeading). Invalid entries are
        /// skipped with a warning; empty list keeps the legacy ring.
        /// </summary>
        private void LoadAirdropLocations()
        {
            _airdropLocations.Clear();
            try
            {
                var cfg = _context.Configuration;
                foreach (var section in cfg.GetSectionNames())
                {
                    if (!section.StartsWith("Airdrop.", StringComparison.OrdinalIgnoreCase)) continue;
                    var name = section.Substring(8).Trim();
                    if (string.IsNullOrEmpty(name)) continue;
                    var raw = cfg.GetString(section, "Pos", cfg.GetString(section, "Center", null));
                    if (!Zones.ZonePolicy.TryParseCenter(raw ?? string.Empty, out var pos))
                    {
                        Logger.Warning("Airdrop {0}: invalid Pos '{1}' skipped.", name, raw);
                        continue;
                    }
                    float heading = Math.Max(0f, (float)cfg.GetDouble(section, "Heading", 0.0));
                    float dropRadius = Math.Max(10f, (float)cfg.GetDouble(section, "DropRadius", 50.0));
                    float airHeading = (float)cfg.GetDouble(section, "AircraftHeading", heading);
                    _airdropLocations.Add(new AirdropLocation
                    {
                        Name = name,
                        Position = pos,
                        Heading = heading,
                        DropRadius = dropRadius,
                        AircraftHeading = airHeading
                    });
                }
                Logger.Info("Airdrop locations loaded ({0} fixed).", _airdropLocations.Count);
            }
            catch (Exception ex) { Logger.Debug("Airdrop locations failed: {0}", ex.Message); }
        }

        private bool HasActiveDrop()
        {
            foreach (var a in _active)
            {
                if (a.Type == WorldEventType.SupplyDrop) return true;
            }
            return false;
        }

        /// <summary>
        /// Fase A director: notification gate ([Events] NotifyEnabled).
        /// </summary>
        private void NotifyEvent(string text)
        {
            if (!_director.NotifyEnabled) return;
            Notify.Show(text);
        }

        /// <summary>
        /// Fase A director: vanilla UI cue gated by [Events] EventAudioEnabled
        /// on top of the global [Audio] switch. Unknown sounds are silent.
        /// </summary>
        private void CueAudio(string sound, string soundSet)
        {
            if (!_director.EventAudioEnabled) return;
            GameAudio.Play(_context.Configuration, sound, soundSet ?? GameAudio.FrontendSet);
        }

        private bool SafeBypassAllowed(WorldEventType type)
        {
            if (type == WorldEventType.SupplyDrop) return true;
            if (type == WorldEventType.Raiders) return true;
            if (type == WorldEventType.Rescue && _director.SafeAllowsRescue) return true;
            return false;
        }

        private float CurrentHour()
        {
            try { return (float)GTA.World.CurrentTimeOfDay.TotalHours; }
            catch { return -1f; }
        }

        private bool IsNightNow()
        {
            float hour = CurrentHour();
            if (hour < 0f) return false;
            return EventDirectorPolicy.IsNight(hour, _director.SunriseHour, _director.SunsetHour);
        }

        /// <summary>
        /// Fase B2: resolves a configured weapon-name list to hashes. Unknown
        /// names are skipped with a debug line; an empty resolution keeps the
        /// legacy set so a typo never disarms an event.
        /// </summary>
        private WeaponHash[] ParseLoadout(string[] configured, WeaponHash[] legacy)
        {
            if (configured != null && configured.Length > 0)
            {
                var guns = new System.Collections.Generic.List<WeaponHash>();
                foreach (var name in configured)
                {
                    try
                    {
                        if (string.IsNullOrWhiteSpace(name)) continue;
                        if (System.Enum.TryParse<WeaponHash>(Core.WeaponNames.Normalize(name.Trim()), true, out var hash))
                        {
                            guns.Add(hash);
                            continue;
                        }
                        if (uint.TryParse(name.Trim(), out var raw)) { guns.Add((WeaponHash)raw); continue; }
                    }
                    catch { }
                    Logger.Debug("Event loadout '{0}' unknown; skipped.", name);
                }
                if (guns.Count > 0) return guns.ToArray();
                Logger.Warning("Event loadout has no valid weapon; keeping legacy set.");
            }
            return legacy;
        }

        /// <summary>
        /// Fase C: resolves a configured blip color/sprite name. Unknown
        /// names fall back silently (then surface once in the log at init
        /// if needed); the event never breaks on a typo.
        /// </summary>
        private BlipColor ParseBlipColor(string name, BlipColor fallback)
        {
            try
            {
                if (!string.IsNullOrWhiteSpace(name)
                    && System.Enum.TryParse<BlipColor>(name.Trim(), true, out var color))
                    return color;
            }
            catch { }
            return fallback;
        }

        private BlipSprite ParseBlipSprite(string name, BlipSprite fallback)
        {
            try
            {
                if (!string.IsNullOrWhiteSpace(name)
                    && System.Enum.TryParse<BlipSprite>(name.Trim(), true, out var sprite))
                    return sprite;
            }
            catch { }
            return fallback;
        }

        private bool HasActiveConvoy()
        {
            foreach (var a in _active)
            {
                if (a.Type == WorldEventType.Convoy) return true;
            }
            return false;
        }

        public void Tick()
        {
            Cleanup();
            if (!_enabled) return;
            var player = GamePlayer.TryGetPed();
            if (player == null || !player.Exists() || player.IsDead) return;
            long nowMs = Environment.TickCount;
            var playerPos = ToWorld(player.Position);
            bool safe = IsSafePosition(playerPos);
            float hour = CurrentHour();
            string threatName;
            bool inZone;
            ResolveThreat(playerPos, out threatName, out inZone);
            float speedMps = 0f;
            try { speedMps = player.Velocity.Length(); } catch { }

            TryFire(WorldEventType.SupplyDrop, nowMs, player, playerPos, allowInSafe: true, safe: safe, hour: hour, threatName: threatName, inZone: inZone, speedMps: speedMps);
            TryFire(WorldEventType.Outbreak, nowMs, player, playerPos, allowInSafe: false, safe: safe, hour: hour, threatName: threatName, inZone: inZone, speedMps: speedMps);
            TryFire(WorldEventType.Convoy, nowMs, player, playerPos, allowInSafe: false, safe: safe, hour: hour, threatName: threatName, inZone: inZone, speedMps: speedMps);
            TryFire(WorldEventType.Helicopter, nowMs, player, playerPos, allowInSafe: false, safe: safe, hour: hour, threatName: threatName, inZone: inZone, speedMps: speedMps);
            TryFire(WorldEventType.Looters, nowMs, player, playerPos, allowInSafe: false, safe: safe, hour: hour, threatName: threatName, inZone: inZone, speedMps: speedMps);
            TryFire(WorldEventType.Rescue, nowMs, player, playerPos, allowInSafe: _director.SafeAllowsRescue, safe: safe, hour: hour, threatName: threatName, inZone: inZone, speedMps: speedMps);
            TryFire(WorldEventType.Raiders, nowMs, player, playerPos, allowInSafe: true, safe: safe, hour: hour, threatName: threatName, inZone: inZone, speedMps: speedMps);
            TryFire(WorldEventType.Hunters, nowMs, player, playerPos, allowInSafe: false, safe: safe, hour: hour, threatName: threatName, inZone: inZone, speedMps: speedMps);

            UpdateActives(player, playerPos, nowMs);
            TickRaiderBase(player, nowMs);
        }

        public bool ForceEvent(string name)
        {
            return ForceEvent(name, false);
        }

        public bool ForceEvent(string name, bool bypassSafe)
        {
            if (!Enum.TryParse<WorldEventType>(name, true, out var type)) return false;
            var player = GamePlayer.TryGetPed();
            if (player == null || !player.Exists() || player.IsDead) return false;
            var playerPos = ToWorld(player.Position);
            if (!bypassSafe && !SafeBypassAllowed(type) && IsSafePosition(playerPos)) return false;
            long nowMs = Environment.TickCount;
            if (!Fire(type, player, playerPos, nowMs)) return false;
            _lastMs[type] = nowMs;
            return true;
        }

        public List<EventStatus> GetStatus()
        {
            var list = new List<EventStatus>();
            long nowMs = Environment.TickCount;
            var cfg = _context.Configuration;
            foreach (WorldEventType type in Enum.GetValues(typeof(WorldEventType)))
            {
                string prefix = type.ToString();
                int active = 0;
                foreach (var a in _active)
                {
                    if (a.Type == type) active++;
                }
                _lastMs.TryGetValue(type, out var last);
                long cooldown = cfg.GetInt("Events", prefix + "CooldownMs", 1200000);
                long left = last > 0 ? Math.Max(0, last + cooldown - nowMs) : 0;
                list.Add(new EventStatus
                {
                    Type = type,
                    Enabled = cfg.GetBool("Events", prefix + "Enabled", true),
                    ActiveCount = active,
                    CooldownLeftMs = left
                });
            }
            return list;
        }

        private void TryFire(WorldEventType type, long nowMs, Ped player, WorldPosition playerPos, bool allowInSafe, bool safe,
            float hour, string threatName, bool inZone, float speedMps)
        {
            if (!allowInSafe && safe) return;
            var cfg = _context.Configuration;
            string prefix = type.ToString();
            if (!cfg.GetBool("Events", prefix + "Enabled", true)) return;
            if (!EventDirectorPolicy.SpeedGatePass(speedMps, _director.MinPlayerSpeedMps)) return;
            double chance = cfg.GetDouble("Events", prefix + "Chance", 0.004);
            double nightFactor = hour < 0f
                ? 1.0
                : EventDirectorPolicy.NightFactor(hour, _director.SunriseHour, _director.SunsetHour, _director.NightChanceMult);
            double threatFactor = EventDirectorPolicy.ThreatFactor(threatName, inZone, _director);
            chance = EventDirectorPolicy.EffectiveChance(chance, nightFactor, threatFactor);
            long cooldown = cfg.GetInt("Events", prefix + "CooldownMs", 1200000);
            _lastMs.TryGetValue(type, out var last);
            if (!EventPolicy.ShouldTrigger(nowMs, last, cooldown, _rng.NextDouble(), chance)) return;
            if (Fire(type, player, playerPos, nowMs)) _lastMs[type] = nowMs;
        }

        private void ResolveThreat(WorldPosition playerPos, out string threatName, out bool inZone)
        {
            threatName = null;
            inZone = false;
            try
            {
                if (_zoneManager == null) _zoneManager = _context.Services.Resolve<Zones.ZoneManager>();
                if (_zoneManager == null) return;
                var zone = Zones.ZonePolicy.ResolveCurrentZone(playerPos, _zoneManager.Zones);
                if (zone == null) return;
                inZone = true;
                threatName = zone.Threat.ToString();
            }
            catch { }
        }

        private bool Fire(WorldEventType type, Ped player, WorldPosition playerPos, long nowMs)
        {
            try
            {
                switch (type)
                {
                    case WorldEventType.SupplyDrop: return FireSupplyDrop(playerPos, nowMs);
                    case WorldEventType.Outbreak: FireOutbreak(playerPos, nowMs); break;
                    case WorldEventType.Convoy: FireConvoy(player, playerPos, nowMs); break;
                    case WorldEventType.Helicopter: FireHelicopter(player, playerPos, nowMs); break;
                    case WorldEventType.Looters: FireLooters(player, playerPos, nowMs); break;
                    case WorldEventType.Rescue: FireRescue(playerPos, nowMs); break;
                    case WorldEventType.Raiders: FireRaiders(player, playerPos, nowMs); break;
                    case WorldEventType.Hunters: FireHunters(player, playerPos, nowMs); break;
                }
                return true;
            }
            catch (Exception ex) { Logger.Debug("Event {0} failed: {1}", type, ex.Message); return false; }
        }

        private void FireOutbreak(WorldPosition playerPos, long nowMs)
        {
            var zombies = Zombies();
            if (zombies == null) return;
            var pos = RingPoint(playerPos, _outbreak.RingMin, _outbreak.RingMax);
            if (pos == null) return;
            try
            {
                var shelter = _context.Services.Resolve<Shelter.ShelterManager>();
                if (shelter != null && shelter.IsProtected(pos.Value)) return;
            }
            catch { }
            int headroom = zombies.MaxGlobal - zombies.ZombieCount - zombies.QueuedSpawnCount;
            if (headroom <= 0) return;
            int count = OutbreakPolicy.RollCount(_rng.NextDouble(), _outbreak.CountMin, _outbreak.CountMax);
            count = OutbreakPolicy.ScaleForNight(count, IsNightNow(), _outbreak.NightCountMult);
            count = OutbreakPolicy.ClampToHeadroom(count, headroom);
            if (count <= 0) return;
            for (int i = 0; i < count; i++)
            {
                var p = RingPoint(pos.Value, 0f, _outbreak.ClusterRadius) ?? pos.Value;
                zombies.QueueSpawn(zombies.PickThreatType(), p, isHordeMember: false);
            }
            if (_outbreak.ScreamRadius > 0) Noise()?.Emit(NoiseType.Scream, pos.Value, _outbreak.ScreamRadius);
            Logger.Info("Event: outbreak ({0} zombies) at {1}.", count, pos.Value);
            NotifyEvent(_outbreak.NotifyAlert);
        }

        private static readonly VehicleSeat[] ConvoyCrewSeats = new VehicleSeat[]
        {
            VehicleSeat.Driver,
            VehicleSeat.Passenger,
            VehicleSeat.LeftRear,
            VehicleSeat.RightRear
        };

        private void FireConvoy(Ped player, WorldPosition playerPos, long nowMs)
        {
            if (HasActiveConvoy())
            {
                Logger.Debug("Convoy skipped: convoy already active.");
                return;
            }
            var cfg = _context.Configuration;
            long lifeMs = Math.Max(300000, cfg.GetInt("Events", "ConvoyLifeMs", 1800000));
            var routes = ConvoyRoutePolicy.Routes();
            int routeIdx = ConvoyRoutePolicy.PickRouteFrom(_rng.NextDouble(), _convoy.Routes, routes.Length);
            if (routeIdx < 0) return;
            var route = routes[routeIdx];
            var start = route[0];
            var first = route.Length > 1 ? route[1] : start;
            float dirX = first.X - start.X;
            float dirY = first.Y - start.Y;
            var active = new ActiveEvent { Type = WorldEventType.Convoy, ExpireMs = nowMs + lifeMs, Target = first, Phase = 0, WaypointIndex = 1, RouteIndex = routeIdx, LastRetaskMs = nowMs };
            int crewIndex = 0;
            string[] models = _convoy.Models.Length > 0 ? _convoy.Models : new[] { "CRUSADER" };
            for (int i = 0; i < models.Length; i++)
            {
                var slot = ConvoyRoutePolicy.FormationSlot(start, dirX, dirY, i, _convoy.FormationSpacing);
                var ground = Extinction.WorldGeometry.TryGetGround(slot.X, slot.Y, slot.Z) ?? slot;
                var veh = SpawnVehicle(models[i], ground, _rng.Next(360));
                if (veh == null) continue;
                try { Function.Call(Hash.SET_ENTITY_AS_MISSION_ENTITY, veh, true, true); } catch { }
                active.Vehicles.Add(veh);
                Ped driver = null;
                for (int s = 0; s < _convoy.CrewPerVehicle && s < ConvoyCrewSeats.Length; s++)
                {
                    var seat = ConvoyCrewSeats[s];
                    bool free = false;
                    try { free = veh.IsSeatFree(seat); } catch { continue; }
                    if (!free) continue;
                    var trooper = SpawnPed(_convoy.CrewModel, ground, 0f);
                    if (trooper == null) continue;
                    try { Function.Call(Hash.SET_ENTITY_AS_MISSION_ENTITY, trooper, true, true); } catch { }
                    active.Peds.Add(trooper);
                    try
                    {
                        var gun = _convoyGuns[crewIndex % _convoyGuns.Length];
                        Function.Call(Hash.GIVE_WEAPON_TO_PED, trooper, (uint)gun, _convoy.Ammo, false, false);
                        crewIndex++;
                    }
                    catch (Exception ex) { Logger.Debug("Convoy arm failed: {0}", ex.Message); }
                    try
                    {
                        trooper.SetIntoVehicle(veh, seat);
                        if (seat == VehicleSeat.Driver) driver = trooper;
                    }
                    catch (Exception ex) { Logger.Debug("Convoy board failed: {0}", ex.Message); }
                }
                if (driver == null)
                {
                    try { driver = veh.Driver; } catch { driver = null; }
                }
                if (driver == null) continue;
                try
                {
                    driver.Task.DriveTo(veh, new Vector3(first.X, first.Y, first.Z), _convoy.Speed, 5f, DrivingStyle.Rushed);
                }
                catch (Exception ex) { Logger.Debug("Convoy drive failed: {0}", ex.Message); }
            }
            if (active.Vehicles.Count == 0 && active.Peds.Count == 0) return;
            _active.Add(active);
            string region = RegionName(start);
            Logger.Info("Event: military convoy on route {0} near {1}.", routeIdx, region);
            NotifyEvent(EventText.SafeFormat(_convoy.NotifySighted, "Comboio militar avistado na região: {0}", region));
        }

        private string RegionName(WorldPosition pos)
        {
            try
            {
                if (_zoneManager == null) _zoneManager = _context.Services.Resolve<Zones.ZoneManager>();
                var zone = _zoneManager != null ? Zones.ZonePolicy.ResolveCurrentZone(pos, _zoneManager.Zones) : null;
                if (zone != null && !string.IsNullOrEmpty(zone.Name)) return zone.Name;
            }
            catch { }
            return "área desconhecida";
        }

        /// <summary>
        /// Drives the convoy along its route; on player detection or cargo
        /// loss everyone dismounts and assaults (retasked every 5s). The
        /// cargo truck wreck stays lootable through the vehicle-loot flow.
        /// Ends when wiped, escaped at the final waypoint, or expired.
        /// </summary>
        private bool UpdateConvoy(ActiveEvent active, Ped player, WorldPosition playerPos, long nowMs)
        {
            try
            {
                var cfg = _context.Configuration;
                float detectM = Math.Max(20f, (float)cfg.GetDouble("Events", "ConvoyDetectionM", 100.0));
                float revealM = Math.Max(50f, (float)cfg.GetDouble("Events", "ConvoyBlipRevealM", 150.0));
                long retaskMs = Math.Max(1000, cfg.GetInt("Events", "ConvoyRetaskMs", 5000));
                float waypointRadius = Math.Max(10f, (float)cfg.GetDouble("Events", "ConvoyWaypointRadius", 30.0));
                float escapeRadius = Math.Max(10f, (float)cfg.GetDouble("Events", "ConvoyEscapeRadius", 30.0));
                bool anyAlive = false;
                foreach (var ped in active.Peds)
                {
                    try { if (ped != null && ped.Exists() && !ped.IsDead) { anyAlive = true; break; } } catch { }
                }
                if (!anyAlive)
                {
                    CleanupActive(active);
                    return true;
                }
                Vehicle cargo = null;
                if (active.Vehicles.Count > 1)
                {
                    try { var c = active.Vehicles[1]; if (c != null && c.Exists()) cargo = c; } catch { }
                }
                if (cargo == null)
                {
                    foreach (var veh in active.Vehicles)
                    {
                        try { if (veh != null && veh.Exists()) { cargo = veh; break; } } catch { }
                    }
                }
                var anchor = cargo != null ? ToWorld(cargo.Position) : active.Target;
                float playerDist = (float)anchor.DistanceTo(playerPos);
                if (!active.BlipRevealed && playerDist <= revealM)
                {
                    active.BlipRevealed = true;
                    RevealConvoyBlip(active, cargo);
                }
                if (active.Phase == 0)
                {
                    if (playerDist <= detectM)
                    {
                        active.Phase = 1;
                        if (!active.BlipRevealed) { active.BlipRevealed = true; RevealConvoyBlip(active, cargo); }
                        DismountAll(active);
                        NotifyEvent(_convoy.NotifyAlert);
                        CueAudio("ERROR", GameAudio.FrontendSet);
                        Logger.Info("Event: convoy alerted by player.");
                    }
                    else
                    {
                        var routes = ConvoyRoutePolicy.Routes();
                        int routeIdx = active.RouteIndex;
                        if (routeIdx >= 0 && routeIdx < routes.Length)
                        {
                            var route = routes[routeIdx];
                            if (active.WaypointIndex < 0 || active.WaypointIndex >= route.Length)
                            {
                                Logger.Info("Event: convoy escaped at route end.");
                                NotifyEvent(_convoy.NotifyEscaped);
                                CleanupActive(active);
                                return true;
                            }
                            var wp = route[active.WaypointIndex];
                            bool arrived = cargo != null && ConvoyRoutePolicy.HasArrived(
                                (float)(cargo.Position.X - wp.X), (float)(cargo.Position.Y - wp.Y), waypointRadius);
                            if (arrived)
                            {
                                int next = ConvoyRoutePolicy.Advance(active.WaypointIndex, route.Length);
                                if (next < 0)
                                {
                                    Logger.Info("Event: convoy escaped at route end.");
                                    NotifyEvent(_convoy.NotifyEscaped);
                                    CleanupActive(active);
                                    return true;
                                }
                                active.WaypointIndex = next;
                                wp = route[next];
                            }
                            active.Target = wp;
                            if (HuntersPolicy.RetaskDue(nowMs, active.LastRetaskMs, retaskMs))
                            {
                                active.LastRetaskMs = nowMs;
                                RetaskConvoyDrivers(active, wp);
                            }
                        }
                        return false;
                    }
                }
                if (cargo == null || !cargo.Exists() || cargo.IsDead)
                {
                    if (active.Phase == 1)
                    {
                        active.Phase = 2;
                        try { if (_convoy.CargoBlastNoiseRadius > 0) Noise()?.Emit(NoiseType.Gunshot, anchor, _convoy.CargoBlastNoiseRadius); } catch { }
                        NotifyEvent(_convoy.NotifyCargo);
                        Logger.Info("Event: convoy cargo destroyed, zombies may converge.");
                    }
                }
                if (nowMs - active.LastCombatMs < _convoy.CombatRetaskMs) return false;
                active.LastCombatMs = nowMs;
                Ped target = null;
                try
                {
                    var me = GamePlayer.TryGetPed();
                    if (me != null && me.Exists() && !me.IsDead) target = me;
                }
                catch { }
                if (target == null) return false;
                foreach (var ped in active.Peds)
                {
                    try
                    {
                        if (ped == null || !ped.Exists() || ped.IsDead) continue;
                        try { if (ped.IsInVehicle()) continue; } catch { }
                        Function.Call(Hash.TASK_COMBAT_PED, ped, target, 0, 16);
                    }
                    catch { }
                }
                return false;
            }
            catch (Exception ex) { Logger.Debug("Convoy update failed: {0}", ex.Message); return false; }
        }

        #region Base raiders (Merryweather squad from Camp Altruist)

        private void DismountAll(ActiveEvent active)
        {
            foreach (var ped in active.Peds)
            {
                try
                {
                    if (ped == null || !ped.Exists() || ped.IsDead) continue;
                    Vehicle v = null;
                    try { v = ped.CurrentVehicle; } catch { }
                    if (v != null && v.Exists()) Function.Call(Hash.TASK_LEAVE_VEHICLE, ped, v, 0);
                }
                catch { }
            }
        }

        private void RevealConvoyBlip(ActiveEvent active, Vehicle cargo)
        {
            if (cargo == null || !cargo.Exists()) return;
            try
            {
                var blip = Function.Call<Blip>(Hash.ADD_BLIP_FOR_ENTITY, cargo.Handle);
                blip.Sprite = BlipSprite.Standard;
                blip.Color = ParseBlipColor(_convoy.BlipColor, BlipColor.Red);
                blip.Name = EventText.OrDefault(_convoy.BlipName, "Comboio militar");
                active.ExtraBlips.Add(blip);
            }
            catch (Exception ex) { Logger.Debug("Convoy blip failed: {0}", ex.Message); }
        }

        private void RetaskConvoyDrivers(ActiveEvent active, WorldPosition dest)
        {
            foreach (var veh in active.Vehicles)
            {
                try
                {
                    if (veh == null || !veh.Exists() || veh.IsDead) continue;
                    Ped driver = null;
                    try { driver = veh.Driver; } catch { }
                    if (driver == null || !driver.Exists() || driver.IsDead) continue;
                    driver.Task.DriveTo(veh, new Vector3(dest.X, dest.Y, dest.Z), _convoy.Speed, 5f, DrivingStyle.Rushed);
                }
                catch (Exception ex) { Logger.Debug("Convoy retask failed: {0}", ex.Message); }
            }
        }

        private Ped SpawnRaider(WorldPosition pos, float heading, int loadoutIndex)
        {
            string[] models = _raiders.Models.Length > 0 ? _raiders.Models : new[] { "S_M_M_SECURITY_01" };
            foreach (var model in models)
            {
                try
                {
                    var ped = SpawnPed(model, pos, heading);
                    if (ped == null) continue;
                    try { Function.Call(Hash.SET_ENTITY_AS_MISSION_ENTITY, ped, true, true); } catch { }
                    try
                    {
                        var gun = _raiderGuns[loadoutIndex % _raiderGuns.Length];
                        Function.Call(Hash.GIVE_WEAPON_TO_PED, ped, (uint)gun, _raiders.Ammo, false, false);
                    }
                    catch (Exception ex) { Logger.Debug("Raider arm failed: {0}", ex.Message); }
                    return ped;
                }
                catch { }
            }
            return null;
        }

        private void SpawnRaiderBase()
        {
            try
            {
                var raw = _context.Configuration.GetString("Events", "RaidersBase", "-970,4795,80");
                WorldPosition center;
                if (!Zones.ZonePolicy.TryParseCenter(raw ?? string.Empty, out center))
                {
                    Logger.Warning("Raiders base position invalid; HQ disabled.");
                    _raiderBase = null;
                    return;
                }
                var ground = Extinction.WorldGeometry.TryGetOpenLanding(center.X, center.Y, center.Z);
                _raiderBase = ground;
                Logger.Info("Raiders base at {0}.", ground);
                try
                {
                    var blip = Function.Call<Blip>(Hash.ADD_BLIP_FOR_COORD, ground.X, ground.Y, ground.Z);
                    blip.Sprite = BlipSprite.Standard;
                    blip.Color = BlipColor.Red;
                    blip.Name = EventText.OrDefault(_raiders.BaseBlipName, "Base saqueadora");
                    _raiderBlips.Add(blip);
                }
                catch (Exception ex) { Logger.Debug("Raider base blip failed: {0}", ex.Message); }
                SpawnRaiderGarrison();
                foreach (var table in _raiders.CrateTables)
                {
                    SpawnRaiderCrate("RaidersBase-" + table, table);
                }
            }
            catch (Exception ex) { Logger.Debug("Raider base failed: {0}", ex.Message); }
        }

        private void SpawnRaiderGarrison()
        {
            try
            {
                if (!_raiderBase.HasValue) return;
                var home = _raiderBase.Value;
                for (int i = 0; i < _raiders.Garrison; i++)
                {
                    try
                    {
                        var p = RingPoint(home, _raiders.GarrisonRingMin, _raiders.GarrisonRingMax) ?? home;
                        var guard = SpawnRaider(p, _rng.Next(360), i);
                        if (guard != null) _raiderGarrison.Add(guard);
                    }
                    catch (Exception ex) { Logger.Debug("Raider guard failed: {0}", ex.Message); }
                }
                Logger.Info("Event: raider garrison posted ({0}).", _raiderGarrison.Count);
            }
            catch (Exception ex) { Logger.Debug("Raider garrison failed: {0}", ex.Message); }
        }

        private void SpawnRaiderCrate(string spotName, string table)
        {
            try
            {
                if (!_raiderBase.HasValue) return;
                var home = _raiderBase.Value;
                var pos = RingPoint(home, _raiders.CrateRingMin, _raiders.CrateRingMax) ?? home;
                var crate = SpawnCrate(pos, _raiders.CrateModel);
                if (crate == null || !crate.Exists()) return;
                _raiderCrates.Add(crate);
                var loot = Loot();
                if (loot != null)
                {
                    loot.RemoveSpot(spotName);
                    loot.AddDynamicSpot(spotName, pos, _raiders.CrateSpotRadius, table, _raiderRestockMs, 0, oneShot: false, bonusWeapons: 0);
                }
                try
                {
                    var blip = Function.Call<Blip>(Hash.ADD_BLIP_FOR_ENTITY, crate.Handle);
                    blip.Sprite = BlipSprite.CrateDrop;
                    blip.Color = BlipColor.Yellow;
                    if (table.Equals("Military", StringComparison.OrdinalIgnoreCase))
                        blip.Name = "Suprimentos militares";
                    else if (table.Equals("AirdropMedical", StringComparison.OrdinalIgnoreCase))
                        blip.Name = "Suprimentos medicos";
                    else
                        blip.Name = "Suprimentos (" + table + ")";
                    _raiderBlips.Add(blip);
                }
                catch (Exception ex) { Logger.Debug("Raider crate blip failed: {0}", ex.Message); }
                Logger.Info("Event: raider supply crate ({0}).", table);
            }
            catch (Exception ex) { Logger.Debug("Raider crate failed: {0}", ex.Message); }
        }

        private void TickRaiderBase(Ped player, long nowMs)
        {
            try
            {
                if (!_raiderBase.HasValue) return;
                if (nowMs - _raiderCheckMs < _raiders.BaseCheckMs) return;
                _raiderCheckMs = nowMs;
                for (int i = _raiderGarrison.Count - 1; i >= 0; i--)
                {
                    try
                    {
                        var p = _raiderGarrison[i];
                        if (p == null || !p.Exists() || p.IsDead) _raiderGarrison.RemoveAt(i);
                    }
                    catch { _raiderGarrison.RemoveAt(i); }
                }
                for (int i = _raiderCrates.Count - 1; i >= 0; i--)
                {
                    try
                    {
                        var c = _raiderCrates[i];
                        if (c == null || !c.Exists()) _raiderCrates.RemoveAt(i);
                    }
                    catch { _raiderCrates.RemoveAt(i); }
                }
                int wantCrates = Math.Max(0, _raiders.CrateTables.Length);
                if (_raiderCrates.Count < wantCrates)
                {
                    string table = _raiders.CrateTables[_raiderCrates.Count % Math.Max(1, wantCrates)];
                    SpawnRaiderCrate("RaidersBase-" + table, table);
                }
                if (_raiderGarrison.Count > 0) return;
                try
                {
                    if (player == null || !player.Exists()) return;
                    var b = _raiderBase.Value;
                    float dx = player.Position.X - b.X;
                    float dy = player.Position.Y - b.Y;
                    if (dx * dx + dy * dy < _raiders.GarrisonRespawnM * _raiders.GarrisonRespawnM) return;
                }
                catch { return; }
                SpawnRaiderGarrison();
                Logger.Info("Event: raider base garrison restored.");
            }
            catch (Exception ex) { Logger.Debug("Raider base tick failed: {0}", ex.Message); }
        }

        private bool HasActiveRaiders()
        {
            foreach (var a in _active)
            {
                if (a.Type == WorldEventType.Raiders) return true;
            }
            return false;
        }

        private void FireRaiders(Ped player, WorldPosition playerPos, long nowMs)
        {
            if (HasActiveRaiders())
            {
                Logger.Debug("Raiders skipped: raid already active.");
                return;
            }
            if (!_raiderBase.HasValue) return;
            var home = _raiderBase.Value;
            WorldPosition dest = playerPos;
            bool invading = false;
            try
            {
                Shelter.ShelterManager shelter = null;
                try { shelter = _context.Services.Resolve<Shelter.ShelterManager>(); } catch { }
                if (shelter != null && shelter.HasShelter)
                {
                    dest = shelter.Position;
                    invading = true;
                }
            }
            catch { }
            var active = new ActiveEvent { Type = WorldEventType.Raiders, ExpireMs = nowMs + _raiders.RaidLifeMs, Target = dest, Phase = 0 };
            var veh = SpawnVehicle(_raiders.Vehicle, home, 0f);
            if (veh == null) return;
            try { Function.Call(Hash.SET_ENTITY_AS_MISSION_ENTITY, veh, true, true); } catch { }
            active.Vehicles.Add(veh);
            try
            {
                var vblip = Function.Call<Blip>(Hash.ADD_BLIP_FOR_ENTITY, veh.Handle);
                vblip.Sprite = BlipSprite.Standard;
                vblip.Color = ParseBlipColor(_raiders.BlipColor, BlipColor.Red);
                vblip.Name = EventText.OrDefault(_raiders.BlipName, "Saqueadores");
                active.ExtraBlips.Add(vblip);
            }
            catch (Exception ex) { Logger.Debug("Raiders blip failed: {0}", ex.Message); }
            Ped driver = null;
            int boarded = 0;
            int want = RaidersPolicy.SquadSize(_rng.NextDouble(), _raiders.SquadMin, _raiders.SquadMax);
            foreach (var seat in ConvoyCrewSeats)
            {
                if (boarded >= want) break;
                bool free = false;
                try { free = veh.IsSeatFree(seat); } catch { continue; }
                if (!free) continue;
                var soldier = SpawnRaider(home, 0f, boarded);
                if (soldier == null) continue;
                active.Peds.Add(soldier);
                try
                {
                    soldier.SetIntoVehicle(veh, seat);
                    if (seat == VehicleSeat.Driver) driver = soldier;
                }
                catch (Exception ex) { Logger.Debug("Raiders board failed: {0}", ex.Message); }
                boarded++;
            }
            if (driver == null)
            {
                try { driver = veh.Driver; } catch { driver = null; }
            }
            if (driver == null)
            {
                CleanupActive(active);
                return;
            }
            try
            {
                driver.Task.DriveTo(veh, new Vector3(dest.X, dest.Y, dest.Z), _raiders.RaidSpeed, 5f, DrivingStyle.Rushed);
            }
            catch (Exception ex) { Logger.Debug("Raiders drive failed: {0}", ex.Message); }
            _active.Add(active);
            Logger.Info("Event: raiders raid from {0} to {1} ({2} boarded).", home, dest, boarded);
            NotifyEvent(invading ? _raiders.NotifyBaseRaid : _raiders.NotifyRaid);
        }

        /// <summary>
        /// Drives the raider squad to its target; on arrival everyone
        /// dismounts and assaults the player (retasked every 5s). Ends
        /// when the squad is wiped.
        /// </summary>
        private bool UpdateRaiders(ActiveEvent active, Ped player, long nowMs)
        {
            try
            {
                bool anyAlive = false;
                foreach (var ped in active.Peds)
                {
                    try { if (ped != null && ped.Exists() && !ped.IsDead) { anyAlive = true; break; } } catch { }
                }
                if (!anyAlive)
                {
                    CleanupActive(active);
                    return true;
                }
                if (active.Phase == 0)
                {
                    bool arrived = false;
                    foreach (var veh in active.Vehicles)
                    {
                        try
                        {
                            if (veh == null || !veh.Exists()) continue;
                            var p = veh.Position;
                            if (RaidersPolicy.HasArrived(p.X - active.Target.X, p.Y - active.Target.Y, _raiders.ArriveM)) { arrived = true; break; }
                        }
                        catch { }
                    }
                    if (!arrived) return false;
                    active.Phase = 1;
                    foreach (var ped in active.Peds)
                    {
                        try
                        {
                            if (ped == null || !ped.Exists() || ped.IsDead) continue;
                            Vehicle v = null;
                            try { v = ped.CurrentVehicle; } catch { }
                            if (v != null && v.Exists()) Function.Call(Hash.TASK_LEAVE_VEHICLE, ped, v, 0);
                        }
                        catch { }
                    }
                    NotifyEvent(_raiders.NotifyArrived);
                    CueAudio("ERROR", GameAudio.FrontendSet);
                    Logger.Info("Event: raiders arrived, assaulting.");
                }
                if (nowMs - active.LastCombatMs < _raiders.RetaskMs) return false;
                active.LastCombatMs = nowMs;
                Ped target = null;
                try
                {
                    var me = GamePlayer.TryGetPed();
                    if (me != null && me.Exists() && !me.IsDead) target = me;
                }
                catch { }
                if (target == null) return false;
                foreach (var ped in active.Peds)
                {
                    try
                    {
                        if (ped == null || !ped.Exists() || ped.IsDead) continue;
                        try { if (ped.IsInVehicle()) continue; } catch { }
                        Function.Call(Hash.TASK_COMBAT_PED, ped, target, 0, 16);
                    }
                    catch { }
                }
                return false;
            }
            catch (Exception ex) { Logger.Debug("Raiders update failed: {0}", ex.Message); return false; }
        }

        private bool HasActiveHunters()
        {
            foreach (var a in _active)
            {
                if (a.Type == WorldEventType.Hunters) return true;
            }
            return false;
        }

        /// <summary>
        /// Motorized bandit squad hunting the player: common car + armed crew,
        /// drives to the player, dismounts on arrival and assaults on foot.
        /// Dissolves when wiped or outrun.
        /// </summary>
        private void FireHunters(Ped player, WorldPosition playerPos, long nowMs)
        {
            if (HasActiveHunters())
            {
                Logger.Debug("Hunters skipped: squad already active.");
                return;
            }
            Survivors.SurvivorManager survivors = null;
            try { survivors = _context.Services.Resolve<Survivors.SurvivorManager>(); } catch { }
            if (survivors == null) return;
            var cfg = _context.Configuration;
            float ringMin = Math.Max(40f, (float)cfg.GetDouble("Events", "HuntersRingMin", 150.0));
            float ringMax = Math.Max(ringMin + 10f, (float)cfg.GetDouble("Events", "HuntersRingMax", 400.0));
            int squadMin = Math.Max(1, cfg.GetInt("Events", "HuntersSquadMin", 3));
            int squadMax = Math.Max(squadMin, cfg.GetInt("Events", "HuntersSquadMax", 4));
            long lifeMs = Math.Max(60000, cfg.GetInt("Events", "HuntersLifeMs", 600000));
            var ring = RingPoint(playerPos, ringMin, ringMax);
            if (ring == null) return;
            var ground = Extinction.WorldGeometry.TryGetOpenLanding(ring.Value.X, ring.Value.Y, playerPos.Z);
            // Snap vehicle to nearest street so it can drive (fixes off-road spawns)
            try
            {
                var street = GTA.World.GetNextPositionOnStreet(new Vector3(ground.X, ground.Y, ground.Z));
                if (street != Vector3.Zero) ground = ToWorld(street);
            }
            catch { }
            string[] carModels = _hunters.CarModels.Length > 0 ? _hunters.CarModels : new[] { "BLISTA" };
            var model = carModels[_rng.Next(carModels.Length)];
            var veh = SpawnVehicle(model, ground, _rng.Next(360));
            if (veh == null) return;
            try { Function.Call(Hash.SET_ENTITY_AS_MISSION_ENTITY, veh, true, true); } catch { }
            var active = new ActiveEvent { Type = WorldEventType.Hunters, ExpireMs = nowMs + lifeMs, Target = playerPos, Phase = 0, LastRetaskMs = nowMs };
            active.Vehicles.Add(veh);
            try
            {
                var vblip = Function.Call<Blip>(Hash.ADD_BLIP_FOR_ENTITY, veh.Handle);
                vblip.Sprite = BlipSprite.Standard;
                vblip.Color = ParseBlipColor(_hunters.BlipColor, BlipColor.Red);
                vblip.Name = EventText.OrDefault(_hunters.BlipName, "Caçadores");
                active.ExtraBlips.Add(vblip);
            }
            catch (Exception ex) { Logger.Debug("Hunters blip failed: {0}", ex.Message); }
            int want = HuntersPolicy.SquadSize(_rng.NextDouble(), squadMin, squadMax);
            int boarded = 0;
            foreach (var seat in ConvoyCrewSeats)
            {
                if (boarded >= want) break;
                bool free = false;
                try { free = veh.IsSeatFree(seat); } catch { continue; }
                if (!free) continue;
                var p = RingPoint(ground, 2f, 5f) ?? ground;
                Ped hunter = null;
                try { hunter = survivors.SpawnAt(p, Survivors.SurvivorType.Bandit, false); } catch { continue; }
                if (hunter == null) continue;
                active.Peds.Add(hunter);
                try
                {
                    hunter.SetIntoVehicle(veh, seat);
                    boarded++;
                }
                catch (Exception ex) { Logger.Debug("Hunters board failed: {0}", ex.Message); }
            }
            Ped driver = null;
            try { driver = veh.Driver; } catch { driver = null; }
            if (driver == null)
            {
                CleanupActive(active);
                return;
            }
            try
            {
                driver.Task.DriveTo(veh, new Vector3(playerPos.X, playerPos.Y, playerPos.Z), _hunters.Speed, 5f, DrivingStyle.Rushed);
            }
            catch (Exception ex) { Logger.Debug("Hunters drive failed: {0}", ex.Message); }
            _active.Add(active);
            Logger.Info("Event: hunters squad ({0} boarded) converging on player.", boarded);
            NotifyEvent(_hunters.NotifyAlert);
        }

        /// <summary>
        /// Drives the hunter squad at the player (retasked on cadence);
        /// dismounts on arrival and lets bandit AI assault. Ends when the
        /// squad is wiped or the player outruns it.
        /// </summary>
        private bool UpdateHunters(ActiveEvent active, Ped player, WorldPosition playerPos, long nowMs)
        {
            try
            {
                var cfg = _context.Configuration;
                float dissolveDist = Math.Max(100f, (float)cfg.GetDouble("Events", "HuntersDissolveDistance", 500.0));
                float arriveRadius = Math.Max(5f, (float)cfg.GetDouble("Events", "HuntersArriveRadius", 25.0));
                long retaskMs = Math.Max(1000, cfg.GetInt("Events", "HuntersRetaskMs", 5000));
                int alive = 0;
                foreach (var ped in active.Peds)
                {
                    try { if (ped != null && ped.Exists() && !ped.IsDead) alive++; } catch { }
                }
                Vehicle veh = null;
                foreach (var v in active.Vehicles)
                {
                    try { if (v != null && v.Exists() && !v.IsDead) { veh = v; break; } } catch { }
                }
                var anchor = veh != null ? ToWorld(veh.Position) : playerPos;
                if (HuntersPolicy.ShouldDissolve((float)anchor.DistanceTo(playerPos), dissolveDist, alive))
                {
                    Logger.Info("Event: hunters dissolved (alive={0}).", alive);
                    CleanupActive(active);
                    return true;
                }
                if (active.Phase == 0)
                {
                    bool arrived = veh == null
                        || HuntersPolicy.HasArrived((float)(veh.Position.X - playerPos.X), (float)(veh.Position.Y - playerPos.Y), arriveRadius);
                    if (arrived)
                    {
                        active.Phase = 1;
                        foreach (var ped in active.Peds)
                        {
                            try
                            {
                                if (ped == null || !ped.Exists() || ped.IsDead) continue;
                                Vehicle v = null;
                                try { v = ped.CurrentVehicle; } catch { }
                                if (v != null && v.Exists()) Function.Call(Hash.TASK_LEAVE_VEHICLE, ped, v, 0);
                            }
                            catch { }
                        }
                        NotifyEvent(_hunters.NotifyArrived);
                        CueAudio("ERROR", GameAudio.FrontendSet);
                        Logger.Info("Event: hunters arrived, assaulting on foot.");
                    }
                    else if (veh != null && HuntersPolicy.RetaskDue(nowMs, active.LastRetaskMs, retaskMs))
                    {
                        active.LastRetaskMs = nowMs;
                        Ped driver = null;
                        try { driver = veh.Driver; } catch { }
                        if (driver == null || !driver.Exists() || driver.IsDead)
                        {
                            active.Phase = 1;
                        }
                        else
                        {
                            try { driver.Task.DriveTo(veh, new Vector3(playerPos.X, playerPos.Y, playerPos.Z), _hunters.Speed, 5f, DrivingStyle.Rushed); }
                            catch (Exception ex) { Logger.Debug("Hunters retask failed: {0}", ex.Message); }
                        }
                    }
                }
                return false;
            }
            catch (Exception ex) { Logger.Debug("Hunters update failed: {0}", ex.Message); return false; }
        }

        #endregion

        private void FireHelicopter(Ped player, WorldPosition playerPos, long nowMs)
        {
            var pos = RingPoint(playerPos, _heliConfig.RingMin, _heliConfig.RingMax);
            if (pos == null) return;
            var skyPos = new WorldPosition(pos.Value.X, pos.Value.Y, playerPos.Z + _heliConfig.Altitude);
            var heli = SpawnVehicle(_heliConfig.Model, skyPos, 0f);
            if (heli == null) return;
            var pilot = SpawnPed(_heliConfig.PilotModel, skyPos, 0f);
            if (pilot == null) { try { heli.Delete(); } catch { } return; }
            try { Function.Call(Hash.SET_ENTITY_AS_MISSION_ENTITY, heli, true, true); } catch { }
            try { pilot.SetIntoVehicle(heli, VehicleSeat.Driver); } catch { }
            var dir = new Vector3(playerPos.X - pos.Value.X, playerPos.Y - pos.Value.Y, 0f);
            float len = dir.Length();
            if (len > 0.01f) dir /= len;
            try { heli.Velocity = dir * _heliConfig.Speed; } catch { }
            _active.Add(new ActiveEvent
            {
                Type = WorldEventType.Helicopter,
                ExpireMs = nowMs + _heliConfig.LifeMs,
                Vehicles = new List<Vehicle> { heli },
                Peds = new List<Ped> { pilot },
                Target = playerPos,
                Phase = 0,
                LastNoiseMs = 0
            });
            Logger.Info("Event: recon helicopter overhead.");
            NotifyEvent(_heliConfig.NotifyRecon);
        }

        private bool UpdateHelicopter(ActiveEvent active, Ped player, WorldPosition playerPos, long nowMs)
        {
            var heli = active.Vehicles.Count > 0 ? active.Vehicles[0] : null;
            if (active.Phase == 0)
            {
                if (heli == null || !heli.Exists())
                {
                    CleanupActive(active);
                    return true;
                }
                if (nowMs - active.LastNoiseMs > _heliConfig.NoiseIntervalMs)
                {
                    active.LastNoiseMs = nowMs;
                    Noise()?.Emit(NoiseType.Vehicle, ToWorld(heli.Position), _heliConfig.NoiseRadius);
                }
                if (IsHeliCrashed(heli))
                {
                    RegisterCrashSite(active, player, heli, nowMs);
                    return false;
                }
                if (heli.Position.DistanceTo(player.Position) > _heliConfig.DespawnDistance)
                {
                    CleanupActive(active);
                    return true;
                }
                return false;
            }
            if (HelicopterPolicy.WreckExpired(nowMs, active.FallStartMs, _heliConfig.WreckLifeMs))
            {
                CleanupActive(active);
                return true;
            }
            return false;
        }

        private bool IsHeliCrashed(Vehicle heli)
        {
            try
            {
                bool dead = heli.IsDead;
                bool driveable = true;
                float health = 1000f;
                try { driveable = heli.IsDriveable; } catch { }
                try { health = heli.Health; } catch { }
                return HelicopterPolicy.IsCrashed(true, dead, driveable, health);
            }
            catch { return false; }
        }

        private void RegisterCrashSite(ActiveEvent active, Ped player, Vehicle heli, long nowMs)
        {
            active.Phase = 1;
            WorldPosition ground = active.Target;
            try
            {
                var p = heli.Position;
                ground = Extinction.WorldGeometry.GroundClamp(p.X, p.Y, p.Z);
            }
            catch { }
            active.Target = ground;
            active.FallStartMs = nowMs;
            active.ExpireMs = nowMs + _heliConfig.WreckLifeMs;
            var crate = SpawnCrate(ground, "ch_prop_ch_crate_01a");
            if (crate != null) active.Crate = crate;
            string spotName = "HeliWreck-" + (nowMs % 100000) + "-" + (_spotSeq++ % 1000);
            active.SpotName = spotName;
            try { Loot()?.AddDynamicSpot(spotName, ground, _heliConfig.WreckSpotRadius, _heliConfig.WreckLootTable, _heliConfig.WreckLifeMs); }
            catch (Exception ex) { Logger.Debug("Heli wreck spot failed: {0}", ex.Message); }
            active.Blip = AttachCrashBlip(ground);
            if (_heliConfig.CrashNoiseRadius > 0) Noise()?.Emit(NoiseType.Gunshot, ground, _heliConfig.CrashNoiseRadius);
            Logger.Info("Event: helicopter crashed at {0} ({1} loot).", ground, _heliConfig.WreckLootTable);
            NotifyEvent(_heliConfig.NotifyCrash);
            CueAudio("ERROR", GameAudio.FrontendSet);
        }

        private Blip AttachCrashBlip(WorldPosition target)
        {
            try
            {
                var blip = Function.Call<Blip>(Hash.ADD_BLIP_FOR_COORD, target.X, target.Y, target.Z);
                blip.Sprite = ParseBlipSprite(_heliConfig.CrashBlipSprite, BlipSprite.Dead);
                blip.Color = ParseBlipColor(_heliConfig.CrashBlipColor, BlipColor.GreyDark);
                blip.ShowRoute = true;
                try { blip.IsFlashing = true; } catch { }
                blip.Name = EventText.OrDefault(_heliConfig.CrashBlipName, "Queda de helicoptero");
                return blip;
            }
            catch (Exception ex) { Logger.Debug("Heli crash blip failed: {0}", ex.Message); return null; }
        }

        private void FireLooters(Ped player, WorldPosition playerPos, long nowMs)
        {
            var loot = Loot();
            WorldPosition anchor = playerPos;
            var spot = loot?.NearestSpotPosition(playerPos, _looters.SpotSearchRadius);
            if (spot != null) anchor = spot.Value;
            if (_looters.Count <= 0) return;
            var active = new ActiveEvent { Type = WorldEventType.Looters, ExpireMs = nowMs + _looters.LifeMs, Target = anchor };
            for (int i = 0; i < _looters.Count; i++)
            {
                string modelName = LootersPolicy.ModelForSlot(_looters.Models, i, "A_M_M_HILLBILLY_01");
                var p = RingPoint(anchor, _looters.RingMin, _looters.RingMax) ?? anchor;
                var ped = SpawnPed(modelName, p, 0f);
                if (ped == null) continue;
                try { Function.Call(Hash.SET_ENTITY_AS_MISSION_ENTITY, ped, true, true); } catch { }
                active.Peds.Add(ped);
            }
            if (active.Peds.Count == 0) return;
            _active.Add(active);
            Logger.Info("Event: looters near {0}.", anchor);
            NotifyEvent(_looters.NotifyAlert);
        }

        private void FireRescue(WorldPosition playerPos, long nowMs)
        {
            Survivors.SurvivorManager survivors = null;
            try { survivors = _context.Services.Resolve<Survivors.SurvivorManager>(); } catch { }
            var zombies = Zombies();
            if (survivors == null || zombies == null) return;
            var pos = RingPoint(playerPos, _rescue.RingMin, _rescue.RingMax);
            if (pos == null) return;
            var target = survivors.SpawnRescueTarget(pos.Value, nowMs);
            if (target == null) return;
            int headroom = zombies.MaxGlobal - zombies.ZombieCount - zombies.QueuedSpawnCount;
            if (headroom <= 0) return;
            int attackers = 0;
            for (int i = 0; i < RescuePolicy.AttackerLimit(headroom, _rescue.AttackersMax); i++)
            {
                var p = RingPoint(pos.Value, _rescue.AttackerRingMin, _rescue.AttackerRingMax) ?? pos.Value;
                if (zombies.QueueSpawn(zombies.PickThreatType(), p, isHordeMember: false)) attackers++;
            }
            if (_rescue.ScreamRadius > 0) Noise()?.Emit(NoiseType.Scream, pos.Value, _rescue.ScreamRadius);
            var active = new ActiveEvent
            {
                Type = WorldEventType.Rescue,
                ExpireMs = nowMs + _rescue.LifeMs,
                TargetPed = target,
                Target = pos.Value,
                Phase = attackers
            };
            try
            {
                var rblip = Function.Call<Blip>(Hash.ADD_BLIP_FOR_COORD, pos.Value.X, pos.Value.Y, pos.Value.Z);
                rblip.Sprite = ParseBlipSprite(_rescue.BlipSprite, BlipSprite.Standard);
                rblip.Color = ParseBlipColor(_rescue.BlipColor, BlipColor.Green);
                rblip.ShowRoute = true;
                try { rblip.IsShortRange = false; } catch { }
                rblip.Name = EventText.OrDefault(_rescue.BlipName, "Resgate");
                active.Blip = rblip;
            }
            catch (Exception ex) { Logger.Debug("Rescue blip failed: {0}", ex.Message); }
            _active.Add(active);
            Logger.Info("Event: survivor rescue at {0}.", pos.Value);
            NotifyEvent(_rescue.NotifyAlert);
            CueAudio("RANK_UP", GameAudio.AwardsSet);
        }

        private void UpdateRescue(ActiveEvent active, Ped player, WorldPosition playerPos, long nowMs)
        {
            var target = active.TargetPed;
            if (target == null || !target.Exists() || target.IsDead)
            {
                NotifyEvent(_rescue.NotifyLost);
                Logger.Info("Event: rescue target lost.");
                active.ExpireMs = nowMs;
                return;
            }
            var zombies = Zombies();
            bool threatNear = false;
            if (zombies != null && _rescue.ThreatScanM > 0)
            {
                try
                {
                    foreach (var ped in GTA.World.GetNearbyPeds(target.Position, _rescue.ThreatScanM))
                    {
                        try
                        {
                            if (ped != null && ped.Exists() && !ped.IsDead && zombies.IsPedConverted(ped))
                            {
                                threatNear = true;
                                break;
                            }
                        }
                        catch { }
                    }
                }
                catch { }
            }
            if (!threatNear)
            {
                if (!RescuePolicy.PlayerInRescueRange((float)playerPos.DistanceTo(active.Target), _rescue.RescueRadiusM)) return;
                try
                {
                    var survival = _context.Services.Resolve<Survival.SurvivalManager>();
                    if (survival != null)
                    {
                        if (_rescue.RewardGold > 0) survival.TryAddCapped("Gold", _rescue.RewardGold);
                        if (_rescue.RewardBandage > 0) survival.TryAddCapped("Bandage", _rescue.RewardBandage);
                    }
                }
                catch { }
                NotifyEvent(EventText.SafeFormat(_rescue.NotifySaved, "Resgatado! +{0} ouro", _rescue.RewardGold));
                CueAudio("SELECT", GameAudio.FrontendSet);
                Logger.Info("Event: rescue completed (+{0} gold, +{1} bandage).", _rescue.RewardGold, _rescue.RewardBandage);
                try
                {
                    var progression = _context.Services.Resolve<Progression.ProgressionManager>();
                    progression?.AddRescueXp();
                }
                catch { }
                active.ExpireMs = nowMs;
            }
        }

        private void UpdateActives(Ped player, WorldPosition playerPos, long nowMs)
        {
            _activeLifecycle.Process(
                active => EventPolicy.IsExpired(nowMs, active.ExpireMs),
                active =>
                {
                    // Landed (unlooted) drops evacuate in stages instead of
                    // vanishing; evacuating escorts own their lifetime until
                    // ShouldFinishEvac.
                    if (active.Type == WorldEventType.SupplyDrop && active.Phase == 2
                        && StartEvacuation(active, playerPos, nowMs))
                    {
                        return true;
                    }

                    return active.Type == WorldEventType.SupplyDrop && active.Phase == 4;
                },
                active =>
                {
                    if (active.Type == WorldEventType.SupplyDrop)
                        Logger.Info("Event: supply drop ended (phase {0}).", active.Phase);
                    CleanupActive(active);
                },
                active => UpdateActive(active, player, playerPos, nowMs),
                ex => Logger.Debug("Event update failed: {0}", ex.Message));
        }

        private bool UpdateActive(ActiveEvent active, Ped player, WorldPosition playerPos, long nowMs)
        {
            if (active.Type == WorldEventType.Helicopter)
                return UpdateHelicopter(active, player, playerPos, nowMs);

            if (active.Type == WorldEventType.Looters)
            {
                UpdateLooters(active, player, nowMs);
                return false;
            }

            if (active.Type == WorldEventType.Rescue)
            {
                UpdateRescue(active, player, playerPos, nowMs);
                return false;
            }

            if (active.Type == WorldEventType.SupplyDrop)
                return UpdateSupplyDrop(active, player, nowMs);

            if (active.Type == WorldEventType.Raiders)
                return UpdateRaiders(active, player, nowMs);

            if (active.Type == WorldEventType.Hunters)
                return UpdateHunters(active, player, playerPos, nowMs);

            if (active.Type == WorldEventType.Convoy)
                return UpdateConvoy(active, player, playerPos, nowMs);

            return false;
        }

        private void UpdateLooters(ActiveEvent active, Ped player, long nowMs)
        {
            var loot = Loot();
            foreach (var ped in active.Peds)
            {
                if (ped == null || !ped.Exists() || ped.IsDead) continue;
                float distPlayer = ped.Position.DistanceTo(player.Position);
                if (LootersPolicy.ShouldAttack(distPlayer, _looters.AggroM))
                {
                    try { Function.Call(Hash.TASK_COMBAT_PED, ped, player, 0, 16); } catch { }
                    continue;
                }
                if (active.Phase == 0)
                {
                    try { Function.Call(Hash.TASK_GO_STRAIGHT_TO_COORD, ped, active.Target.X, active.Target.Y, active.Target.Z, _looters.WalkSpeed, 10000, 0f, 0.5f); } catch { }
                    var pp = ped.Position;
                    if (LootersPolicy.HasArrived(pp.X - active.Target.X, pp.Y - active.Target.Y, pp.Z - active.Target.Z, _looters.ArriveM))
                    {
                        active.Phase = 1;
                        if (loot != null && _looters.StripRadiusM > 0 && loot.ForceCooldownNearest(active.Target, nowMs, _looters.StripRadiusM))
                        {
                            NotifyEvent(_looters.NotifyStrip);
                            Logger.Info("Event: looters stripped a loot spot.");
                        }
                        try { ped.Task.WanderAround(); } catch { }
                    }
                }
            }
        }

        /// <summary>Streaming budget for event models (heavy scenes stall loads).</summary>
        private const int ModelRequestMs = 5000;

        private bool IsWaterAt(WorldPosition pos)
        {
            try
            {
                float wh = Function.Call<float>(Hash.GET_WATER_HEIGHT, pos.X, pos.Y, pos.Z);
                return wh > -1000f && wh > pos.Z - 0.5f;
            }
            catch { return false; }
        }

        private WorldPosition? RandomMapPoint(Random rng)
        {
            for (int i = 0; i < 24; i++)
            {
                float x = -3000f + (float)rng.NextDouble() * 6000f;
                float y = -3000f + (float)rng.NextDouble() * 7500f;
                var g = Extinction.WorldGeometry.TryGetOpenLanding(x, y, 30f);
                if (g.Z <= 1f) continue;
                if (IsWaterAt(g)) continue;
                return g;
            }
            return null;
        }

        private Prop SpawnCrate(WorldPosition pos, params string[] preferred)
        {
            var candidates = new System.Collections.Generic.List<string>();
            if (preferred != null) candidates.AddRange(preferred);
            candidates.AddRange(new[] { "prop_mil_crate_01", "ch_prop_ch_crate_01a", "ex_prop_crate_closed_bc", "prop_box_wood05a", "prop_crate_01a", "prop_box_tea01a", "prop_box_guncase_01a" });
            foreach (var name in candidates)
            {
                try
                {
                    var model = new Model(name);
                    if (!model.IsValid) continue;
                    model.Request(ModelRequestMs);
                    long start = Environment.TickCount;
                    while (!model.IsLoaded && Environment.TickCount - start < ModelRequestMs)
                    {
                        GTA.Script.Yield();
                    }
                    if (!model.IsLoaded) continue;
                    var prop = GTA.World.CreateProp(model, new Vector3(pos.X, pos.Y, pos.Z), false, false);
                    if (prop == null || !prop.Exists()) continue;
                    Function.Call(Hash.SET_ENTITY_AS_MISSION_ENTITY, prop, true, true);
                    Logger.Info("Supply crate model: {0}.", name);
                    return prop;
                }
                catch (Exception ex) { Logger.Debug("Supply crate candidate {0} failed: {1}", name, ex.Message); }
            }
            Logger.Warning("Supply drop aborted: no crate model available.");
            return null;
        }

        private Prop SpawnChute(WorldPosition pos)
        {
            string[] candidates = { "p_parachute_s", "prop_parachute" };
            foreach (var name in candidates)
            {
                try
                {
                    var model = new Model(name);
                    if (!model.IsValid) continue;
                    model.Request(ModelRequestMs);
                    long start = Environment.TickCount;
                    while (!model.IsLoaded && Environment.TickCount - start < ModelRequestMs)
                    {
                        GTA.Script.Yield();
                    }
                    if (!model.IsLoaded) continue;
                    var prop = GTA.World.CreateProp(model, new Vector3(pos.X, pos.Y, pos.Z), false, false);
                    model.MarkAsNoLongerNeeded();
                    if (prop == null || !prop.Exists()) continue;
                    Logger.Info("Supply chute model: {0}.", name);
                    return prop;
                }
                catch { }
            }
            return null;
        }

        private void CleanupActive(ActiveEvent active)
        {
            _activeEventCleanup.Cleanup(active);
        }
        private void Cleanup()
        {
            long nowMs = Environment.TickCount;
            _activeLifecycle.RemoveExpired(
                active => EventPolicy.IsExpired(nowMs, active.ExpireMs),
                CleanupActive);
        }

        private WorldPosition? RingPoint(WorldPosition center, float minD, float maxD)
        {
            for (int i = 0; i < 12; i++)
            {
                double angle = _rng.NextDouble() * Math.PI * 2.0;
                float dist = minD + (float)_rng.NextDouble() * Math.Max(1f, maxD - minD);
                float x = center.X + (float)Math.Cos(angle) * dist;
                float y = center.Y + (float)Math.Sin(angle) * dist;
                var ground = Extinction.WorldGeometry.TryGetOutdoorGround(x, y, center.Z, true);
                if (ground != null) return ground;
            }
            for (int i = 0; i < 6; i++)
            {
                double angle = _rng.NextDouble() * Math.PI * 2.0;
                float dist = minD + (float)_rng.NextDouble() * Math.Max(1f, maxD - minD);
                float x = center.X + (float)Math.Cos(angle) * dist;
                float y = center.Y + (float)Math.Sin(angle) * dist;
                var ground = Extinction.WorldGeometry.TryGetGround(x, y, center.Z);
                if (ground != null) return ground;
            }
            return null;
        }

        private Ped SpawnPed(string modelName, WorldPosition pos, float heading)
        {
            try
            {
                var model = new Model(modelName);
                if (!model.IsValid) return null;
                model.Request(ModelRequestMs);
                long start = Environment.TickCount;
                while (!model.IsLoaded && Environment.TickCount - start < ModelRequestMs)
                {
                    GTA.Script.Yield();
                }
                if (!model.IsLoaded) return null;
                var ped = GTA.World.CreatePed(model, new Vector3(pos.X, pos.Y, pos.Z), heading);
                model.MarkAsNoLongerNeeded();
                return ped;
            }
            catch (Exception ex) { Logger.Debug("SpawnPed failed: {0}", ex.Message); return null; }
        }

        private Vehicle SpawnVehicle(string modelName, WorldPosition pos, float heading)
        {
            try
            {
                var model = new Model(modelName);
                if (!model.IsValid) return null;
                model.Request(ModelRequestMs);
                long start = Environment.TickCount;
                while (!model.IsLoaded && Environment.TickCount - start < ModelRequestMs)
                {
                    GTA.Script.Yield();
                }
                if (!model.IsLoaded) return null;
                var veh = GTA.World.CreateVehicle(model, new Vector3(pos.X, pos.Y, pos.Z), heading);
                model.MarkAsNoLongerNeeded();
                return veh;
            }
            catch (Exception ex) { Logger.Debug("SpawnVehicle failed: {0}", ex.Message); return null; }
        }

        private bool IsSafePosition(WorldPosition pos)
        {
            try
            {
                if (_zoneManager == null) _zoneManager = _context.Services.Resolve<Zones.ZoneManager>();
                if (_zoneManager != null && Zones.ZonePolicy.IsSafePosition(pos, _zoneManager.Zones)) return true;
                if (_shelterManager == null) _shelterManager = _context.Services.Resolve<Shelter.ShelterManager>();
                return _shelterManager != null && _shelterManager.IsInTentSafezone(pos);
            }
            catch { return false; }
        }

        private ZombieManager Zombies()
        {
            try
            {
                if (_zombieManager == null) _zombieManager = _context.Services.Resolve<ZombieManager>();
                return _zombieManager;
            }
            catch { return null; }
        }

        private NoiseManager Noise()
        {
            try
            {
                if (_noiseManager == null) _noiseManager = _context.Services.Resolve<NoiseManager>();
                return _noiseManager;
            }
            catch { return null; }
        }

        private LootManager Loot()
        {
            try
            {
                if (_lootManager == null) _lootManager = _context.Services.Resolve<LootManager>();
                return _lootManager;
            }
            catch { return null; }
        }

        private static WorldPosition ToWorld(Vector3 v)
        {
            return new WorldPosition(v.X, v.Y, v.Z);
        }
    }
}
