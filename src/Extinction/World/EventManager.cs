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
    public sealed class EventManager : IGameSystem, IFrequencyTickable
    {
        private readonly GameContext _context;
        private readonly Random _rng = new Random();
        private readonly Dictionary<WorldEventType, long> _lastMs = new Dictionary<WorldEventType, long>();
        private readonly ActiveEventRegistry<ActiveEvent> _active = new ActiveEventRegistry<ActiveEvent>();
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

        public EventManager(GameContext context) { _context = context; }

        public TickFrequency TickFrequency => TickFrequency.Regular;

        private Logger Logger => _context.Logger;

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

        private bool FireSupplyDrop(WorldPosition playerPos, long nowMs)
        {
            // Military airdrop: fixed [Airdrop.*] (or legacy ring) selects the
            // target, region is announced first, then either a Titan flyby
            // releases the crate overhead (DropFlybyEnabled) or the crate is
            // placed directly (legacy SP parity). Tiers/loot unchanged.
            if (HasActiveDrop())
            {
                Logger.Debug("Supply drop skipped: another drop is active.");
                return false;
            }
            var loot = Loot();
            if (loot == null) return false;
            // Fase 2+band: fixed [Airdrop.*] inside the requester band first
            // (open-landing validated), legacy global/ring fallback when the
            // band is empty or the landing is invalid.
            WorldPosition? pos = null;
            string fixedName = null;
            float? fixedHeading = null;
            var band = AirdropPolicy.FilterLocationsByBand(
                _airdropLocations, playerPos, _dropConfig.LocateMinM, _dropConfig.LocateMaxM);
            if (band.Count > 0)
            {
                var loc = _airdropLocations[band[_rng.Next(band.Count)]];
                var g = Extinction.WorldGeometry.TryGetOpenLanding(loc.Position.X, loc.Position.Y, loc.Position.Z);
                if (g.Z > 1f && !IsWaterAt(g))
                {
                    pos = g;
                    fixedName = loc.Name;
                    fixedHeading = loc.AircraftHeading;
                }
                else
                {
                    Logger.Debug("Airdrop {0}: landing invalid, using fallback.", loc.Name);
                }
            }
            // Global random like SP request: anywhere on map, even desert while player in city
            if (pos == null) pos = RandomMapPoint(_rng);
            if (pos == null) pos = RingPoint(playerPos, _dropConfig.RingMin, _dropConfig.RingMax);
            if (pos == null)
            {
                NotifyEvent(_dropConfig.NotifyNoSite);
                return false;
            }
            var ground = Extinction.WorldGeometry.TryGetOpenLanding(pos.Value.X, pos.Value.Y, pos.Value.Z);
            var tier = SupplyDropPolicy.TierForRoll(_rng.NextDouble(), _dropConfig.MedicalWeight, _dropConfig.BaseWeight);
            string tierTable = SupplyDropPolicy.TierTable(tier);
            string name = "SupplyDrop-" + (nowMs % 100000) + "-" + (_spotSeq++ % 1000);
            // Announce 1/2: region first, exact point only after release.
            string region = fixedName ?? RegionName(ground);
            Logger.Info("Event: military airdrop announced for {0} (tier {1}).", region, tierTable);
            NotifyEvent(EventText.SafeFormat(_dropConfig.NotifyAnnounced, "Aviao militar rumo a {0}! Prepare-se!", region));
            PreloadCrateModels(tierTable);
            if (_dropConfig.FlybyEnabled)
            {
                return FireSupplyDropFlyby(ground, tier, tierTable, name, fixedHeading, nowMs);
            }
            // SP uses prop_mil_crate_01 for weapons, ex_prop_crate_closed_bc for loot - keep our tier mapping but force valid fallback
            string crateModel = tier == SupplyDropTier.Military ? "prop_mil_crate_01" : "ex_prop_crate_closed_bc";
            Prop crate = SpawnCrate(ground, crateModel, "prop_mil_crate_01", "ex_prop_crate_closed_bc", "prop_box_wood05a");
            if (crate == null || !crate.Exists())
            {
                Logger.Warning("Event: supply drop crate failed at {0}; aborting with retry.", ground);
                var tmp = new ActiveEvent { Type = WorldEventType.SupplyDrop, SpotName = name, Target = ground };
                return AbortDropForRetry(tmp, "no crate at spawn");
            }
            // Area blip only (region circle, long-range). The exact crate
            // blip attaches once the player is within CrateBlipRadius.
            Blip areaBlip = null;
            try
            {
                var blipPos = new Vector3(crate.Position.X, crate.Position.Y, crate.Position.Z);
                areaBlip = GTA.World.CreateBlip(blipPos.Around(45f), _dropConfig.ZoneRadius);
                areaBlip.Color = ParseBlipColor(_dropConfig.BlipColorName, BlipColor.Yellow);
                areaBlip.Alpha = 150;
                try { areaBlip.IsShortRange = false; } catch { }
            }
            catch (Exception ex) { Logger.Debug("Drop area blip failed: {0}", ex.Message); }
            Blip blip = areaBlip ?? AttachDropBlip(ground, tier);
            int bonusWeapons = tier == SupplyDropTier.Military
                ? _dropConfig.DropWeaponMin + _rng.Next(_dropConfig.DropWeaponMax - _dropConfig.DropWeaponMin + 1)
                : 0;
            // Legacy path (DropFlybyEnabled=false): crate directly on ground,
            // no flyby - fixes invisible crate & falling physics.
            var active = new ActiveEvent
            {
                Type = WorldEventType.SupplyDrop,
                ExpireMs = nowMs + _dropConfig.SpotLifeMs,
                Blip = blip,
                SpotName = name,
                Target = ground,
                Phase = 2, // already landed like SP
                TierTable = tierTable,
                DropRolls = _dropConfig.DropRolls,
                BonusWeapons = bonusWeapons,
                Crate = crate
            };
            try { crate.IsPositionFrozen = true; } catch { }
            try { Function.Call(Hash.SET_ENTITY_LOD_DIST, crate, 1000); } catch { }
            // SP parity: flare 5f around crate with exp_grd_flare - single particle + flare prop
            SpawnFlareOnGround(active);
            // Register loot immediately (SP has no spot, direct loot - we keep loot spot at crate)
            try
            {
                loot.AddDynamicSpot(name, ground, _dropConfig.SpotRadius, tierTable, _dropConfig.SpotLifeMs, _dropConfig.DropRolls, oneShot: true, bonusWeapons: bonusWeapons);
                if (!loot.IsSpotAvailable(name, nowMs))
                    Logger.Warning("Event: supply drop loot spot did not register at {0}.", ground);
            }
            catch (Exception ex) { Logger.Debug("Drop spot failed: {0}", ex.Message); }
            // Guards tight to crate (SP: Around(10f)), not 45f away.
            // Single Jeep lives in SpawnDropGuards (DropJeepModel).
            SpawnDropGuards(active);
            BlipDropGuards(active);
            MaybeSpawnDropHostiles(active, null, nowMs);
            _active.Add(active);
            Noise()?.Emit(NoiseType.Vehicle, ground, 200f);
            _dropAbortStreak = 0;
            Logger.Info("Event: supply drop ({0}) placed at {1} (SP parity).", tierTable, ground);
            NotifyEvent(EventText.SafeFormat(_dropConfig.NotifyPlaced, "Suprimentos {0} pousaram! Ver fumaça amarela!", SupplyDropPolicy.TierLabel(tier)));
            GTA.UI.Notification.Show($"~y~Merryweather~s~ {tierTable} drop nearby.");
            return true;
        }

        /// <summary>
        /// Fase 2 flyby path: Titan spawns far away on a straight route over
        /// the target (Phase 0). Guards, loot spot and exact crate blip only
        /// appear after release/landing. Falls back to direct placement when
        /// the plane never streams (ReleaseCrate handles the no-plane case).
        /// </summary>
        private bool FireSupplyDropFlyby(WorldPosition ground, SupplyDropTier tier, string tierTable, string name, float? aircraftHeading, long nowMs)
        {
            int bonusWeapons = tier == SupplyDropTier.Military
                ? _dropConfig.DropWeaponMin + _rng.Next(_dropConfig.DropWeaponMax - _dropConfig.DropWeaponMin + 1)
                : 0;
            var active = new ActiveEvent
            {
                Type = WorldEventType.SupplyDrop,
                ExpireMs = nowMs + _dropConfig.FlybyTimeoutMs + _dropConfig.SpotLifeMs,
                SpotName = name,
                Target = ground,
                Phase = 0,
                TierTable = tierTable,
                DropRolls = _dropConfig.DropRolls,
                BonusWeapons = bonusWeapons,
                FlyStartMs = nowMs
            };
            if (!SpawnFlyby(active, ground, aircraftHeading))
            {
                Logger.Warning("Event: supply drop flyby failed at {0}; aborting with retry.", ground);
                return AbortDropForRetry(active, "no plane at spawn");
            }
            // Region-level circle only; the exact crate blip attaches at release.
            try
            {
                var areaBlip = GTA.World.CreateBlip(new Vector3(ground.X, ground.Y, ground.Z).Around(45f), _dropConfig.ZoneRadius);
                areaBlip.Color = ParseBlipColor(_dropConfig.BlipColorName, BlipColor.Yellow);
                areaBlip.Alpha = 150;
                try { areaBlip.IsShortRange = false; } catch { }
                active.Blip = areaBlip;
            }
            catch (Exception ex) { Logger.Debug("Drop area blip failed: {0}", ex.Message); }
            _active.Add(active);
            try { Noise()?.Emit(NoiseType.Vehicle, ground, 200f); } catch { }
            _dropAbortStreak = 0;
            Logger.Info("Event: Titan airborne for {0} ({1}).", ground, tierTable);
            return true;
        }

        private bool SpawnFlyby(ActiveEvent active, WorldPosition target)
        {
            float? heading = null;
            return SpawnFlyby(active, target, heading);
        }

        /// <summary>
        /// Fase 2: straight-line Titan pass over the target. With a fixed
        /// [Airdrop.*] heading the route is deterministic (0=N, 90=E);
        /// otherwise a random approach is used (legacy behavior).
        /// </summary>
        private bool SpawnFlyby(ActiveEvent active, WorldPosition target, float? aircraftHeading)
        {
            try
            {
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
                    target.X - dx * _dropConfig.FlybyDistance,
                    target.Y - dy * _dropConfig.FlybyDistance,
                    target.Z + _dropConfig.FlybyAltitude);
                var plane = SpawnVehicle(_dropConfig.PlaneModel, start, 0f);
                if (plane == null) return false;
                var pilot = SpawnPed("S_M_M_PILOT_01", start, 0f);
                if (pilot == null) { try { plane.Delete(); } catch { } return false; }
                try { Function.Call(Hash.SET_ENTITY_AS_MISSION_ENTITY, plane, true, true); } catch { }
                try { pilot.SetIntoVehicle(plane, VehicleSeat.Driver); } catch { }
                var fly = new Vector3(dx * _dropConfig.FlybySpeed, dy * _dropConfig.FlybySpeed, 0f);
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
                active.PrevAlong = -_dropConfig.FlybyDistance;
                active.PrevAlongValid = true;
                active.Prepared = false;
                return true;
            }
            catch (Exception ex) { Logger.Debug("Drop flyby failed: {0}", ex.Message); return false; }
        }

        /// <summary>
        /// Fire-and-forget streaming request for the drop models at announce
        /// time: by release (a minute later) they are usually cached, so the
        /// release-time load rarely stalls under a busy world.
        /// </summary>
        private void PreloadCrateModels(string tierTable)
        {
            try
            {
                var names = new System.Collections.Generic.List<string>(
                    SupplyDropPolicy.CrateModels(SupplyDropPolicy.TierForTable(tierTable)));
                names.AddRange(new[] { "prop_mil_crate_01", "ex_prop_crate_closed_bc", "prop_box_wood05a" });
                foreach (var name in names)
                {
                    try
                    {
                        var model = new Model(name);
                        if (!model.IsValid || model.IsLoaded) continue;
                        Function.Call(Hash.REQUEST_MODEL, model.Hash);
                    }
                    catch { }
                }
            }
            catch (Exception ex) { Logger.Debug("Drop preload failed: {0}", ex.Message); }
        }

        private int _dropAbortStreak;

        /// <summary>
        /// Aborts a drop that can never complete (no crate model) without
        /// burning the 30-minute cooldown: the next roll may refire soon,
        /// unless aborts repeat (broken streaming), in which case back off.
        /// </summary>
        private bool AbortDropForRetry(ActiveEvent active, string reason)
        {
            _dropAbortStreak++;
            Logger.Warning("Event: supply drop aborted ({0}); streak={1}.", reason, _dropAbortStreak);
            NotifyEvent(_dropConfig.NotifyFailed);
            CleanupActive(active);
            if (_dropAbortStreak < 3)
            {
                try { _lastMs.Remove(WorldEventType.SupplyDrop); } catch { }
            }
            return true;
        }

        private bool ReleaseCrate(ActiveEvent active, long nowMs, bool quietRetry = false)
        {
            try
            {
                Vehicle plane = active.Vehicles.Count > 0 ? active.Vehicles[0] : null;
                Vector3 origin;
                Vector3 velocity;
                bool planeUsable = false;
                try { planeUsable = plane != null && plane.Exists(); } catch { planeUsable = false; }
                if (planeUsable)
                {
                    var pp = plane.Position;
                    float pdx = pp.X - active.Target.X;
                    float pdy = pp.Y - active.Target.Y;
                    float pdist = (float)Math.Sqrt(pdx * pdx + pdy * pdy);
                    if (AirdropPolicy.ClampReleaseOrigin(pdist, _dropConfig.ReleaseClampM))
                    {
                        Logger.Warning("Event: plane {0:F0}m off target; releasing over announced point.", pdist);
                        planeUsable = false;
                    }
                }
                if (planeUsable)
                {
                    var pp = plane.Position;
                    origin = new Vector3(pp.X, pp.Y, pp.Z - 2f);
                    try { velocity = plane.Velocity; } catch { velocity = active.FlyVelocity; }
                    velocity = SupplyDropPolicy.DampReleaseVelocity(velocity, _dropConfig.ReleaseDamp);
                }
                else
                {
                    origin = new Vector3(active.Target.X, active.Target.Y, active.Target.Z + _dropConfig.SkyHeight);
                    velocity = new Vector3(0f, 0f, 0f);
                    try
                    {
                        if (active.Pilot != null && active.Pilot.Exists()) active.Pilot.Delete();
                    }
                    catch { }
                    active.Pilot = null;
                }
                var cratePos = new WorldPosition(origin.X, origin.Y, origin.Z);
                Prop crate = SpawnCrate(cratePos, SupplyDropPolicy.CrateModels(SupplyDropPolicy.TierForTable(active.TierTable)));
                if (crate == null || !crate.Exists())
                {
                    Logger.Warning("Event: supply drop crate failed; retrying with defaults.");
                    crate = SpawnCrate(cratePos, "prop_crate_01a", "prop_box_wood05a");
                }
                if (crate == null || !crate.Exists())
                {
                    // Intermediate retries stay quiet; only the final abort
                    // notifies (via AbortDropForRetry).
                    if (!quietRetry) NotifyEvent(_dropConfig.NotifyFailed);
                    return false;
                }
                Prop chute = SpawnChute(new WorldPosition(origin.X, origin.Y, origin.Z + 3f));
                active.Crate = crate;
                active.Chute = chute;
                active.CrateVelocity = velocity;
                active.Phase = 1;
                active.FallStartMs = nowMs;
                active.LastPhysMs = nowMs;
                StartDropSmoke(active);
                Logger.Info("Event: supply drop ({0}) released.", active.TierTable);
                NotifyEvent(_dropConfig.NotifyLaunched);
                return true;
            }
            catch (Exception ex) { Logger.Debug("Drop release failed: {0}", ex.Message); return false; }
        }

        private void StartDropSmoke(ActiveEvent active)
        {
            if (!_dropConfig.Smoke || active.Crate == null || !active.Crate.Exists()) return;
            if (StartSmokePtfx(active)) return;
            try
            {
                Function.Call(Hash.START_ENTITY_FIRE, active.Crate);
                active.SmokeHandle = -2;
            }
            catch (Exception ex) { Logger.Debug("Drop smoke failed: {0}", ex.Message); }
        }

        private bool StartSmokePtfx(ActiveEvent active)
        {
            try
            {
                string asset = string.IsNullOrWhiteSpace(_dropConfig.SmokeAsset) ? "core" : _dropConfig.SmokeAsset;
                string effect = string.IsNullOrWhiteSpace(_dropConfig.SmokeEffect) ? "exp_grd_flare" : _dropConfig.SmokeEffect;
                Function.Call(Hash.REQUEST_NAMED_PTFX_ASSET, asset);
                long start = Environment.TickCount;
                while (!Function.Call<bool>(Hash.HAS_NAMED_PTFX_ASSET_LOADED, asset) && Environment.TickCount - start < 2000)
                {
                    GTA.Script.Yield();
                }
                if (!Function.Call<bool>(Hash.HAS_NAMED_PTFX_ASSET_LOADED, asset)) return false;
                Function.Call(Hash.USE_PARTICLE_FX_ASSET, asset);
                int handle = Function.Call<int>(Hash.START_PARTICLE_FX_LOOPED_ON_ENTITY,
                    effect, active.Crate, 0f, 0f, 0.5f, 0f, 0f, 0f, 1.5f, false, false, false);
                if (handle == 0) return false;
                Function.Call(Hash.SET_PARTICLE_FX_LOOPED_COLOUR, handle, 1f, 0f, 0f);
                Function.Call(Hash.REMOVE_NAMED_PTFX_ASSET, asset);
                active.SmokeHandle = handle;
                return true;
            }
            catch (Exception ex) { Logger.Debug("Drop ptfx failed: {0}", ex.Message); return false; }
        }

        private void StopDropSmoke(ActiveEvent active)
        {
            if (active.SmokeHandle < 0 && active.SmokeHandle != -2) return;
            int handle = active.SmokeHandle;
            active.SmokeHandle = -1;
            try
            {
                if (handle >= 0) Function.Call(Hash.STOP_PARTICLE_FX_LOOPED, handle, false);
                if (active.Crate != null && active.Crate.Exists())
                    Function.Call(Hash.STOP_ENTITY_FIRE, active.Crate);
            }
            catch { }
        }

        private Blip AttachDropBlip(WorldPosition target, SupplyDropTier tier)
        {
            // Single presentation for every tier: always yellow. Tiers only
            // vary the loot table, so there is a single recognizable drop.
            // IsShortRange off: the blip must stay visible until the event
            // ends or its timer expires, at any distance.
            try
            {
                var blip = Function.Call<Blip>(Hash.ADD_BLIP_FOR_COORD, target.X, target.Y, target.Z);
                blip.Sprite = BlipSprite.Standard;
                blip.Color = ParseBlipColor(_dropConfig.BlipColorName, BlipColor.Yellow);
                blip.ShowRoute = true;
                try { blip.IsFlashing = true; } catch { }
                try { blip.IsShortRange = false; } catch { }
                blip.Name = "Supply Drop";
                return blip;
            }
            catch (Exception ex) { Logger.Debug("Supply blip failed: {0}", ex.Message); return null; }
        }

        public static string RollSupplyTier(double roll)
        {
            return SupplyDropPolicy.TierTable(SupplyDropPolicy.TierForRoll(roll, 0.15, 0.25));
        }

        private void SpawnDropGuards(ActiveEvent active)
        {
            if (_dropConfig.GuardCount <= 0) return;
            Survivors.SurvivorManager survivors = null;
            try { survivors = _context.Services.Resolve<Survivors.SurvivorManager>(); } catch { }
            if (survivors == null) return;
            for (int i = 0; i < _dropConfig.GuardCount; i++)
            {
                try
                {
                    var p = RingPoint(active.Target, 3f, 10f) ?? active.Target;
                    string sniper = i == 0 && _dropConfig.SniperFirst ? "WEAPON_SNIPERRIFLE" : null;
                    var ped = survivors.SpawnAt(p, Survivors.SurvivorType.Military, true, hostile: true, weaponOverride: sniper, leashRadius: _dropConfig.GuardLeashM);
                    if (ped != null) active.Peds.Add(ped);
                }
                catch (Exception ex) { Logger.Debug("Drop guard failed: {0}", ex.Message); }
            }
            if (_dropConfig.EscapeVehicle)
            {
                try
                {
                    var vp = RingPoint(active.Target, 20f, 30f) ?? active.Target;
                    var street = GTA.World.GetNextPositionOnStreet(new Vector3(vp.X, vp.Y, vp.Z).Around(25f));
                    var veh = SpawnVehicle(_dropConfig.JeepModel, ToWorld(street), _rng.Next(360));
                    if (veh != null)
                    {
                        try { Function.Call(Hash.SET_ENTITY_AS_MISSION_ENTITY, veh, true, true); } catch { }
                        active.Vehicles.Add(veh);
                    }
                }
                catch (Exception ex) { Logger.Debug("Drop escape vehicle failed: {0}", ex.Message); }
            }
            Logger.Info("Event: {0} military guards at drop.", _dropConfig.GuardCount);
        }

        private void MaybeSpawnDropHostiles(ActiveEvent active, Ped player, long nowMs)
        {
            double chance = _context.Configuration.GetDouble("Events", "DropHostilesChance", 0.35);
            if (_rng.NextDouble() >= chance) return;
            Survivors.SurvivorManager survivors = null;
            try { survivors = _context.Services.Resolve<Survivors.SurvivorManager>(); } catch { }
            if (survivors == null) return;
            int count = SupplyDropPolicy.RollHostiles(_rng.NextDouble(), _dropConfig.HostileMin, _dropConfig.HostileMax);
            for (int i = 0; i < count; i++)
            {
                try
                {
                    // SP parity: hostiles close to crate (10f), not 60f away
                    var p = RingPoint(active.Target, 8f, 12f) ?? active.Target;
                    var ped = survivors.SpawnAt(p, Survivors.SurvivorType.Bandit, false);
                    if (ped != null) active.Peds.Add(ped);
                }
                catch (Exception ex) { Logger.Debug("Drop hostile failed: {0}", ex.Message); }
            }
            if (count > 0)
            {
                Logger.Info("Event: {0} hostiles converging on drop.", count);
                NotifyEvent(_dropConfig.NotifyHostiles);
            }
        }

        private void ThrowFlare(Ped player, WorldPosition pos)
        {
            try
            {
                uint flareHash = (uint)WeaponHash.Flare;
                if (player != null && player.Exists())
                {
                    Function.Call(Hash.SHOOT_SINGLE_BULLET_BETWEEN_COORDS,
                        pos.X, pos.Y, pos.Z + 3f, pos.X, pos.Y, pos.Z - 1f,
                        0, true, flareHash, player, false, false, 10f);
                }
            }
            catch (Exception ex) { Logger.Debug("Supply flare throw failed: {0}", ex.Message); }
        }

        private void SpawnFlareOnGround(ActiveEvent active)
        {
            if (active.Crate == null || !active.Crate.Exists()) return;
            try
            {
                var cratePos = active.Crate.Position;
                Vector3 flarePos = new Vector3(cratePos.X + 0.6f, cratePos.Y + 0.6f, cratePos.Z);
                string[] candidates = { "weapon_flare", "prop_flare_01b", "prop_flare_01", "prop_flare_02" };
                foreach (var name in candidates)
                {
                    try
                    {
                        var model = new Model(name);
                        if (!model.IsValid) continue;
                        model.Request(2000);
                        long start = Environment.TickCount;
                        while (!model.IsLoaded && Environment.TickCount - start < 1500)
                        {
                            GTA.Script.Yield();
                        }
                        if (!model.IsLoaded) continue;
                        var prop = GTA.World.CreateProp(model, flarePos, false, false);
                        model.MarkAsNoLongerNeeded();
                        if (prop == null || !prop.Exists()) continue;
                        Function.Call(Hash.SET_ENTITY_AS_MISSION_ENTITY, prop, true, true);
                        active.FlareProp = prop;
                        break;
                    }
                    catch { }
                }
                StartGroundFlarePtfx(active, flarePos);
            }
            catch (Exception ex) { Logger.Debug("Spawn flare on ground failed: {0}", ex.Message); }
        }

        private void StartGroundFlarePtfx(ActiveEvent active, Vector3 pos)
        {
            try
            {
                string asset = "core";
                string effect = "exp_grd_flare";
                Function.Call(Hash.REQUEST_NAMED_PTFX_ASSET, asset);
                long start = Environment.TickCount;
                while (!Function.Call<bool>(Hash.HAS_NAMED_PTFX_ASSET_LOADED, asset) && Environment.TickCount - start < 1500)
                {
                    GTA.Script.Yield();
                }
                if (!Function.Call<bool>(Hash.HAS_NAMED_PTFX_ASSET_LOADED, asset)) return;
                Function.Call(Hash.USE_PARTICLE_FX_ASSET, asset);
                Entity targetEntity = active.FlareProp != null && active.FlareProp.Exists() ? (Entity)active.FlareProp : active.Crate;
                if (targetEntity != null && targetEntity.Exists())
                {
                    int handle = Function.Call<int>(Hash.START_PARTICLE_FX_LOOPED_ON_ENTITY,
                        effect, targetEntity, 0f, 0f, 0.1f, 0f, 0f, 0f, 2.0f, false, false, false);
                    if (handle != 0)
                    {
                        Function.Call(Hash.SET_PARTICLE_FX_LOOPED_COLOUR, handle, 1f, 0f, 0f);
                    }
                }
                Function.Call(Hash.REMOVE_NAMED_PTFX_ASSET, asset);
            }
            catch (Exception ex) { Logger.Debug("Ground flare ptfx failed: {0}", ex.Message); }
        }

        private bool UpdateSupplyDrop(ActiveEvent active, Ped player, long nowMs)
        {
            // Evacuating escort owns its own update; finishes with cleanup.
            if (active.Phase == 4)
            {
                return UpdateEvacuation(active, nowMs);
            }
            if (active.Phase == 0)
            {
                return UpdateFlyby(active, player, nowMs);
            }
            UpdateFlybyExit(active, nowMs);
            if (active.Phase == 1)
            {
                if (active.Crate == null || !active.Crate.Exists())
                {
                    Logger.Warning("Event: supply drop lost its crate; releasing cap.");
                    CleanupActive(active);
                    return true;
                }
                if (!UpdateFallingPackage(active, nowMs)) return false;
                if (!LandPackage(active, player, nowMs))
                {
                    return AbortDropForRetry(active, "landing failed");
                }
                return false;
            }
            if (SupplyDropPolicy.FlareDue(nowMs, active.LastFlareMs, _dropConfig.FlareIntervalMs))
            {
                ThrowFlare(player, active.Target);
                active.LastFlareMs = nowMs;
            }
            if (SupplyDropPolicy.WarnDue(nowMs, active.ExpireMs, _dropConfig.WarnBeforeMs, active.Warned60))
            {
                active.Warned60 = true;
                NotifyEvent(_dropConfig.NotifyExpiring);
            }
            if (active.Phase == 2)
            {
                // Settle-on-approach: the landing probe may have run with the
                // area collision still unloaded (player far), leaving the
                // crate floating or buried. Re-probe once the player is near
                // and snap the crate + loot spot to the real ground.
                if (!active.CrateSettled && active.Crate != null && active.Crate.Exists()
                    && player != null && player.Exists())
                {
                    try
                    {
                        var cp = active.Crate.Position;
                        float sdx = player.Position.X - cp.X;
                        float sdy = player.Position.Y - cp.Y;
                        if (sdx * sdx + sdy * sdy <= 200f * 200f)
                        {
                            var reprobe = Extinction.WorldGeometry.GroundClamp(cp.X, cp.Y, active.Target.Z);
                            float wantZ = reprobe.Z + 0.05f;
                            float diff = cp.Z - wantZ;
                            bool sane = reprobe.Z > 1f && diff > -50f && diff < 50f;
                            if (sane && AirdropPolicy.NeedsSettle(cp.Z, wantZ, 0.5f))
                            {
                                try { active.Crate.IsPositionFrozen = false; } catch { }
                                active.Crate.Position = new Vector3(cp.X, cp.Y, wantZ);
                                try { active.Crate.IsPositionFrozen = true; } catch { }
                                active.Target = new WorldPosition(reprobe.X, reprobe.Y, reprobe.Z);
                                try
                                {
                                    var lootMgr = Loot();
                                    if (lootMgr != null && !string.IsNullOrEmpty(active.SpotName)
                                        && lootMgr.IsSpotAvailable(active.SpotName, nowMs))
                                    {
                                        lootMgr.RemoveSpot(active.SpotName);
                                        lootMgr.AddDynamicSpot(active.SpotName, active.Target, _dropConfig.SpotRadius,
                                            active.TierTable, Math.Max(60000, active.ExpireMs - nowMs),
                                            active.DropRolls, oneShot: true, bonusWeapons: active.BonusWeapons);
                                    }
                                }
                                catch { }
                                Logger.Info("Event: crate settled to ground ({0:F1}m correction).", diff);
                            }
                            if (sane) active.CrateSettled = true;
                        }
                    }
                    catch (Exception ex) { Logger.Debug("Drop settle failed: {0}", ex.Message); }
                }
                // Exact crate blip only within CrateBlipRadius; before that
                // the player navigates by the area circle + red smoke.
                if (!active.CrateBlipped && active.Crate != null && active.Crate.Exists())
                {
                    try
                    {
                        var cp = active.Crate.Position;
                        float cdx = player.Position.X - cp.X;
                        float cdy = player.Position.Y - cp.Y;
                        float cdz = player.Position.Z - cp.Z;
                        float cdist = (float)Math.Sqrt(cdx * cdx + cdy * cdy + cdz * cdz);
                        if (AirdropPolicy.BlipVisible(cdist, _dropConfig.CrateBlipRadius))
                        {
                            Logger.Info("Event: player within {0:F0}m, attaching crate blip.", cdist);
                            SwapToCrateBlip(active);
                        }
                    }
                    catch (Exception ex) { Logger.Debug("Drop blip gate failed: {0}", ex.Message); }
                }
                UpdateDropBlips(active, player, nowMs);
                PruneGuardBlips(active);
                if (!active.WarnedZone)
                {
                    try
                    {
                        float zoneR = _dropConfig.ZoneRadius > 0f ? _dropConfig.ZoneRadius : _dropConfig.HostileRadius;
                        float dx = player.Position.X - active.Target.X;
                        float dy = player.Position.Y - active.Target.Y;
                        if (dx * dx + dy * dy <= zoneR * zoneR)
                        {
                            active.WarnedZone = true;
                            NotifyEvent(_dropConfig.NotifyHostileZone);
                        }
                    }
                    catch { }
                }
            }
            var loot = Loot();
            if (loot == null)
            {
                CleanupActive(active);
                return true;
            }
            if (active.Phase >= 2
                && !string.IsNullOrEmpty(active.SpotName)
                && !loot.IsSpotAvailable(active.SpotName, nowMs))
            {
                if (active.Phase == 2)
                {
                    active.Phase = 3;
                    active.ExpireMs = Math.Min(active.ExpireMs, nowMs + 30000);
                    if (active.Blip != null)
                    {
                        try { active.Blip.Delete(); } catch { }
                        active.Blip = null;
                    }
                    NotifyEvent(_dropConfig.NotifyEmptied);
                    Logger.Info("Event: supply drop ({0}) looted.", active.TierTable);
                }
            }
            return false;
        }

        /// <summary>
        /// Hotfix: a failed crate spawn retries (spaced) inside a window
        /// instead of aborting the whole flyby on the first miss. Returns
        /// true only when the event must be dropped from the active list.
        /// </summary>
        private bool TryReleaseWithRetry(ActiveEvent active, long nowMs, string reason)
        {
            if (!AirdropPolicy.RetryDue(nowMs, active.LastReleaseMs, _dropConfig.ReleaseRetryEveryMs))
                return false;
            active.LastReleaseMs = nowMs;
            active.ReleaseAttempts++;
            Logger.Info("Event: releasing crate ({0}, attempt {1}).", reason, active.ReleaseAttempts);
            if (ReleaseCrate(active, nowMs, quietRetry: true)) return false;
            if (AirdropPolicy.ShouldRetryRelease(active.ReleaseAttempts, _dropConfig.ReleaseRetryMax,
                    nowMs, active.ReleaseTriggerMs, _dropConfig.ReleaseRetryWindowMs))
            {
                Logger.Warning("Event: crate release failed (attempt {0}); retrying.", active.ReleaseAttempts);
                return false;
            }
            return AbortDropForRetry(active, "no crate at release after retries");
        }

        /// <summary>
        /// Kinematic route guidance: the Titan is snapped along its straight
        /// route by elapsed time, then given matching velocity/heading.
        /// Physics is never simulated outside the streaming bubble, so
        /// velocity-only guidance left the plane frozen at spawn.
        /// </summary>
        private void AdvanceFlyby(ActiveEvent active, long nowMs)
        {
            try
            {
                Vehicle plane = active.Vehicles.Count > 0 ? active.Vehicles[0] : null;
                if (plane == null || !plane.Exists()) return;
                float elapsedSec = Math.Max(0f, (nowMs - active.FlyStartMs) / 1000f);
                float travel = AirdropPolicy.RouteTravel(_dropConfig.FlybySpeed, elapsedSec);
                float x = active.RouteStartX + active.FlyDirX * travel;
                float y = active.RouteStartY + active.FlyDirY * travel;
                try { plane.Position = new Vector3(x, y, active.RouteStartZ); } catch { return; }
                try { plane.Velocity = active.FlyVelocity; } catch { }
                try { Function.Call(Hash.SET_VEHICLE_ENGINE_ON, plane, true, true, false); } catch { }
                try { Function.Call(Hash.SET_VEHICLE_FORWARD_SPEED, plane, _dropConfig.FlybySpeed); } catch { }
            }
            catch (Exception ex) { Logger.Debug("Drop flyby advance failed: {0}", ex.Message); }
        }

        private bool UpdateFlyby(ActiveEvent active, Ped player, long nowMs)
        {
            Vehicle plane = active.Vehicles.Count > 0 ? active.Vehicles[0] : null;
            if (plane == null || !plane.Exists())
            {
                if (!SupplyDropPolicy.FlybyTimedOut(nowMs, active.FlyStartMs, _dropConfig.StreamGraceMs))
                {
                    return false;
                }
                if (active.ReleaseTriggerMs <= 0) active.ReleaseTriggerMs = nowMs;
                Logger.Debug("Event: supply drop flyby never streamed; releasing at target.");
                return TryReleaseWithRetry(active, nowMs, "fallback-no-plane");
            }
            AdvanceFlyby(active, nowMs);
            float dist2D = 0f;
            float currAlong = 0f;
            bool alongValid = false;
            try
            {
                var pp = plane.Position;
                float dx = pp.X - active.Target.X;
                float dy = pp.Y - active.Target.Y;
                dist2D = (float)Math.Sqrt(dx * dx + dy * dy);
                currAlong = AirdropPolicy.AlongTrack(active.Target.X, active.Target.Y, pp.X, pp.Y, active.FlyDirX, active.FlyDirY);
                alongValid = true;
            }
            catch { }
            if (!active.Prepared && AirdropPolicy.ShouldPrepare(dist2D, _dropConfig.AircraftTriggerDistance))
            {
                active.Prepared = true;
                Logger.Info("Event: Titan {0:F0}m out, preparing drop.", dist2D);
                // Re-warm crate models while the area streams in; the
                // announce-time preload may have expired from the cache.
                PreloadCrateModels(active.TierTable);
            }
            bool crossed = alongValid && active.PrevAlongValid
                && AirdropPolicy.HasPassedTarget(active.PrevAlong, currAlong);
            if (alongValid) { active.PrevAlong = currAlong; active.PrevAlongValid = true; }
            bool timedOut = SupplyDropPolicy.FlybyTimedOut(nowMs, active.FlyStartMs, _dropConfig.FlybyTimeoutMs);
            if (SupplyDropPolicy.ShouldRelease(dist2D, _dropConfig.ReleaseRadius)
                || crossed
                || timedOut)
            {
                if (active.ReleaseTriggerMs <= 0) active.ReleaseTriggerMs = nowMs;
                string reason = timedOut ? "timeout"
                    : crossed ? "crossed" : "radius";
                try
                {
                    var pp = plane.Position;
                    Logger.Info("Event: release trigger ({0}) dist={1:F0}m plane=({2:F0},{3:F0}) target=({4:F0},{5:F0}).",
                        reason, dist2D, pp.X, pp.Y, active.Target.X, active.Target.Y);
                }
                catch { }
                return TryReleaseWithRetry(active, nowMs, reason);
            }
            return false;
        }

        /// <summary>
        /// Keeps the Titan flying straight past the target after release
        /// (end-to-end dispatch route) and despawns it past the far edge
        /// or on timeout. No-op once cleaned.
        /// </summary>
        private void UpdateFlybyExit(ActiveEvent active, long nowMs)
        {
            try
            {
                if (active.Pilot == null) return;
                Vehicle plane = active.Vehicles.Count > 0 ? active.Vehicles[0] : null;
                bool planeGone = true;
                try { planeGone = plane == null || !plane.Exists(); } catch { planeGone = true; }
                bool timedOut = SupplyDropPolicy.FlybyTimedOut(nowMs, active.FlyStartMs, _dropConfig.FlybyTimeoutMs);
                if (!planeGone && !timedOut)
                {
                    AdvanceFlyby(active, nowMs);
                    bool pastEdge = false;
                    try
                    {
                        var pp = plane.Position;
                        float dx = pp.X - active.Target.X;
                        float dy = pp.Y - active.Target.Y;
                        float fx = active.FlyVelocity.X;
                        float fy = active.FlyVelocity.Y;
                        float len = (float)Math.Sqrt(fx * fx + fy * fy);
                        if (len > 0.01f && (dx * fx + dy * fy) / len > _dropConfig.FlybyDistance) pastEdge = true;
                    }
                    catch { }
                    if (!pastEdge) return;
                }
                try { if (plane != null && plane.Exists()) plane.Delete(); } catch { }
                try { if (active.Pilot != null && active.Pilot.Exists()) active.Pilot.Delete(); } catch { }
                active.Pilot = null;
                try { if (plane != null) active.Vehicles.Remove(plane); } catch { }
                Logger.Debug("Event: supply drop flyby exited.");
            }
            catch (Exception ex) { Logger.Debug("Drop flyby exit failed: {0}", ex.Message); }
        }

        private bool UpdateFallingPackage(ActiveEvent active, long nowMs)
        {
            if (active.Crate == null || !active.Crate.Exists())
            {
                return false;
            }
            float dt = Math.Max(0.05f, Math.Min(2f, (nowMs - active.LastPhysMs) / 1000f));
            active.LastPhysMs = nowMs;
            if (_dropConfig.Smoke && active.SmokeHandle == -2)
            {
                try { Function.Call(Hash.START_ENTITY_FIRE, active.Crate); } catch { }
            }
            Vector3 pos;
            try { pos = active.Crate.Position; } catch { return false; }
            Vector3 vel = active.CrateVelocity;
            long elapsed = nowMs - active.FallStartMs;
            float groundZ = active.Target.Z;
            try
            {
                var ground = Extinction.WorldGeometry.GroundClamp(pos.X, pos.Y, active.Target.Z);
                groundZ = ground.Z;
            }
            catch { }
            bool landed;
            SupplyDropPolicy.FallStep(ref pos, ref vel, dt, elapsed,
                _dropConfig.Gravity, _dropConfig.TerminalVelocity, _dropConfig.ChuteDelayMs,
                _dropConfig.WindX, _dropConfig.WindY, groundZ, out landed);
            active.CrateVelocity = vel;
            try { active.Crate.Position = pos; } catch { }
            if (active.Chute != null && active.Chute.Exists())
            {
                try { active.Chute.Position = new Vector3(pos.X, pos.Y, pos.Z + 3f); } catch { }
            }
            return landed;
        }

        /// <summary>
        /// Settles the fallen crate: validates open ground near the fall
        /// point (never teleports it across the map), freezes it, lights
        /// the flare, posts guards, registers the loot spot and refreshes
        /// the blip. Returns false when anything load-bearing failed so the
        /// caller aborts instead of leaving a marker without a crate.
        /// </summary>
        /// <summary>
        /// Flattest open landing near the fall point: the exact spot when
        /// flat, else a spiral search (10m..100m) for the first flat open
        /// ground, else the flattest candidate seen. Crates no longer settle
        /// on steep hillsides.
        /// </summary>
        private WorldPosition FindFlatLanding(float x, float y, float fallbackZ)
        {
            var first = Extinction.WorldGeometry.TryGetOpenLanding(x, y, fallbackZ);
            if (AirdropPolicy.IsFlatEnough(first.Z, SlopeSamples(first.X, first.Y, fallbackZ), _dropConfig.MaxSlopeDz))
                return first;
            WorldPosition best = first;
            float bestSpread = SlopeSpread(first.Z, SlopeSamples(first.X, first.Y, fallbackZ));
            for (float r = 10f; r <= 100f; r += 10f)
            {
                for (int k = 0; k < 8; k++)
                {
                    double a = k * Math.PI / 4.0;
                    float cx = x + (float)Math.Cos(a) * r;
                    float cy = y + (float)Math.Sin(a) * r;
                    float cdx = cx - x;
                    float cdy = cy - y;
                    if (cdx * cdx + cdy * cdy > 150f * 150f) continue;
                    WorldPosition c;
                    try { c = Extinction.WorldGeometry.TryGetOpenLanding(cx, cy, fallbackZ); }
                    catch { continue; }
                    var samples = SlopeSamples(c.X, c.Y, fallbackZ);
                    if (AirdropPolicy.IsFlatEnough(c.Z, samples, _dropConfig.MaxSlopeDz))
                    {
                        Logger.Info("Event: drop landing adjusted to flat ground {0:F0}m away.", Math.Sqrt(cdx * cdx + cdy * cdy));
                        return c;
                    }
                    float spread = SlopeSpread(c.Z, samples);
                    if (spread < bestSpread) { bestSpread = spread; best = c; }
                }
            }
            Logger.Warning("Event: no flat landing near fall point; using flattest (spread {0:F1}m).", bestSpread);
            return best;
        }

        private float[] SlopeSamples(float x, float y, float fallbackZ)
        {
            var samples = new float[8];
            for (int k = 0; k < 8; k++)
            {
                double a = k * Math.PI / 4.0;
                try { samples[k] = Extinction.WorldGeometry.GroundClamp(x + (float)Math.Cos(a) * 8f, y + (float)Math.Sin(a) * 8f, fallbackZ).Z; }
                catch { samples[k] = fallbackZ; }
            }
            return samples;
        }

        private static float SlopeSpread(float centerZ, float[] samples)
        {
            float spread = 0f;
            if (samples == null) return spread;
            foreach (var z in samples)
            {
                float dz = z - centerZ;
                if (dz < 0f) dz = -dz;
                if (dz > spread) spread = dz;
            }
            return spread;
        }

        private bool LandPackage(ActiveEvent active, Ped player, long nowMs)
        {
            try
            {
                if (active.Crate == null || !active.Crate.Exists())
                {
                    Logger.Warning("Event: supply drop landed without crate.");
                    return false;
                }
                var fallPos = active.Crate.Position;
                var ground = FindFlatLanding(fallPos.X, fallPos.Y, active.Target.Z);
                active.Target = ground;
                active.Crate.Position = new Vector3(ground.X, ground.Y, ground.Z + 0.05f);
                try { active.Crate.IsPositionFrozen = true; } catch { }
                try { Function.Call(Hash.SET_ENTITY_LOD_DIST, active.Crate, 1000); } catch { }
                try
                {
                    var cmodel = new Model(active.Crate.Model.Hash);
                    cmodel.MarkAsNoLongerNeeded();
                }
                catch { }
                active.Phase = 2;
            }
            catch (Exception ex)
            {
                Logger.Warning("Event: supply drop landing failed: {0}.", ex.Message);
                return false;
            }
            if (active.Chute != null)
            {
                try { if (active.Chute.Exists()) active.Chute.Delete(); } catch { }
                active.Chute = null;
            }
            SpawnFlareOnGround(active);
            ThrowFlare(player, active.Target);
            active.LastFlareMs = nowMs;
            SpawnDropGuards(active);
            BlipDropGuards(active);
            MaybeSpawnDropHostiles(active, player, nowMs);
            UpdateDropBlips(active, player, nowMs);
            try
            {
                var loot = Loot();
                if (loot != null && !string.IsNullOrEmpty(active.SpotName))
                {
                    loot.RemoveSpot(active.SpotName);
                    loot.AddDynamicSpot(active.SpotName, active.Target, _dropConfig.SpotRadius,
                        active.TierTable, _dropConfig.SpotLifeMs, active.DropRolls, oneShot: true, bonusWeapons: active.BonusWeapons);
                    if (!loot.IsSpotAvailable(active.SpotName, nowMs))
                    {
                        Logger.Warning("Event: supply drop loot spot did not register; retrying.");
                        loot.AddDynamicSpot(active.SpotName, active.Target, _dropConfig.SpotRadius,
                            active.TierTable, _dropConfig.SpotLifeMs, active.DropRolls, oneShot: true, bonusWeapons: active.BonusWeapons);
                    }
                    if (!loot.IsSpotAvailable(active.SpotName, nowMs))
                    {
                        Logger.Warning("Event: supply drop loot spot missing; aborting.");
                        return false;
                    }
                }
            }
            catch (Exception ex)
            {
                Logger.Warning("Event: supply drop spot failed: {0}.", ex.Message);
                return false;
            }
            active.ExpireMs = nowMs + _dropConfig.SpotLifeMs;
            active.Warned60 = false;
            _dropAbortStreak = 0;
            Logger.Info("Event: supply drop ({0}) landed.", active.TierTable);
            NotifyEvent(_dropConfig.NotifyLanded);
            CueAudio("SELECT", GameAudio.FrontendSet);
            return true;
        }

        private void BlipDropGuards(ActiveEvent active)
        {
            foreach (var ped in active.Peds)
            {
                try
                {
                    if (ped == null || !ped.Exists()) continue;
                    var blip = Function.Call<Blip>(Hash.ADD_BLIP_FOR_ENTITY, ped.Handle);
                    blip.Color = ParseBlipColor(_dropConfig.BlipColorName, BlipColor.Yellow);
                    blip.Name = "Militar hostil";
                    try { blip.IsFlashing = false; } catch { }
                    active.GuardBlips.Add(blip);
                }
                catch (Exception ex) { Logger.Debug("Drop guard blip failed: {0}", ex.Message); }
            }
        }

        /// <summary>
        /// Swaps the route blip for an entity blip that follows the crate
        /// from release to landing. IsShortRange off so it stays visible
        /// until the event ends or expires. On failure the coord blip is
        /// kept as fallback (never delete before the new one exists).
        /// </summary>
        private void SwapToCrateBlip(ActiveEvent active)
        {
            try
            {
                if (active.CrateBlipped) return;
                if (active.Crate == null || !active.Crate.Exists()) return;
                Blip blip = null;
                try { blip = Function.Call<Blip>(Hash.ADD_BLIP_FOR_ENTITY, active.Crate.Handle); } catch { return; }
                if (blip == null) return;
                blip.Sprite = ParseBlipSprite(_dropConfig.CrateBlipSprite, BlipSprite.CrateDrop);
                blip.Color = ParseBlipColor(_dropConfig.BlipColorName, BlipColor.Yellow);
                try { blip.IsShortRange = false; } catch { }
                blip.Name = "Supply Drop";
                active.ExtraBlips.Add(blip);
                if (active.Blip != null)
                {
                    try { active.Blip.Delete(); } catch { }
                    active.Blip = null;
                }
                active.CrateBlipped = true;
                Logger.Info("Event: supply drop crate blipped.");
            }
            catch (Exception ex) { Logger.Debug("Drop blip swap failed: {0}", ex.Message); }
        }

        private void UpdateDropBlips(ActiveEvent active, Ped player, long nowMs)
        {
            try
            {
                if (active.Crate == null || !active.Crate.Exists() || player == null || !player.Exists()) return;
                if (nowMs - active.LastBlipNameMs > 15000)
                {
                    active.LastBlipNameMs = nowMs;
                    string name = "Supply Drop " + SupplyDropPolicy.FormatTimer(active.ExpireMs - nowMs);
                    foreach (var blip in active.ExtraBlips)
                    {
                        try { if (blip != null) blip.Name = name; } catch { }
                    }
                }
            }
            catch (Exception ex) { Logger.Debug("Drop blip update failed: {0}", ex.Message); }
        }

        /// <summary>
        /// Staged expiry: the signal dies immediately (smoke, blips, crate
        /// and loot spot are removed as "recovered"), but surviving guards
        /// board the Jeep and drive off instead of being deleted in front of
        /// the player. Returns false when there is no escort to stage, so the
        /// caller falls back to instant cleanup.
        /// </summary>
        private bool StartEvacuation(ActiveEvent active, WorldPosition playerPos, long nowMs)
        {
            try
            {
                Ped firstAlive = null;
                foreach (var ped in active.Peds)
                {
                    try { if (ped != null && ped.Exists() && !ped.IsDead) { firstAlive = ped; break; } } catch { }
                }
                Vehicle jeep = null;
                foreach (var veh in active.Vehicles)
                {
                    try { if (veh != null && veh.Exists() && !veh.IsDead) { jeep = veh; break; } } catch { }
                }
                NotifyEvent(_dropConfig.NotifyExpired);
                if (firstAlive == null || jeep == null)
                {
                    Logger.Info("Event: supply drop expired with no escort to stage.");
                    return false;
                }
                StopDropSmoke(active);
                if (active.Crate != null)
                {
                    try { if (active.Crate.Exists()) active.Crate.Delete(); } catch { }
                    active.Crate = null;
                }
                if (active.Chute != null)
                {
                    try { if (active.Chute.Exists()) active.Chute.Delete(); } catch { }
                    active.Chute = null;
                }
                if (active.FlareProp != null)
                {
                    try { if (active.FlareProp.Exists()) active.FlareProp.Delete(); } catch { }
                    active.FlareProp = null;
                }
                if (active.Blip != null)
                {
                    try { active.Blip.Delete(); } catch { }
                    active.Blip = null;
                }
                foreach (var blip in active.ExtraBlips)
                {
                    try { if (blip != null) blip.Delete(); } catch { }
                }
                active.ExtraBlips.Clear();
                try { if (!string.IsNullOrEmpty(active.SpotName)) Loot()?.RemoveSpot(active.SpotName); } catch { }
                AirdropPolicy.EvacDestination(active.Target.X, active.Target.Y,
                    playerPos.X, playerPos.Y, _dropConfig.EvacDriveM,
                    out float dx, out float dy);
                active.EvacDestX = dx;
                active.EvacDestY = dy;
                active.EvacUntilMs = nowMs + _dropConfig.EvacTimeoutMs;
                active.LastRetaskMs = 0;
                active.Phase = 4;
                BoardEvac(active, jeep);
                Logger.Info("Event: supply drop expired; escort evacuating to ({0:F0},{1:F0}).", dx, dy);
                return true;
            }
            catch (Exception ex) { Logger.Debug("Drop evac start failed: {0}", ex.Message); return false; }
        }

        private void BoardEvac(ActiveEvent active, Vehicle jeep)
        {
            int seat = 0;
            foreach (var ped in active.Peds)
            {
                try
                {
                    if (ped == null || !ped.Exists() || ped.IsDead) continue;
                    Vehicle cur = null;
                    try { cur = ped.CurrentVehicle; } catch { }
                    if (cur != null && cur.Exists()) continue;
                    var target = seat < ConvoyCrewSeats.Length ? ConvoyCrewSeats[seat] : VehicleSeat.Any;
                    seat++;
                    try { ped.Task.EnterVehicle(jeep, target); } catch { }
                }
                catch { }
            }
        }

        /// <summary>
        /// Drives the evacuating escort until the Jeep is far enough from the
        /// crate or the evacuation times out. Retasks every 20s because the
        /// survivor AI may reclaim peds for combat near the player.
        /// Returns true when the event is cleaned up.
        /// </summary>
        private bool UpdateEvacuation(ActiveEvent active, long nowMs)
        {
            try
            {
                Vehicle jeep = null;
                foreach (var veh in active.Vehicles)
                {
                    try { if (veh != null && veh.Exists() && !veh.IsDead) { jeep = veh; break; } } catch { }
                }
                if (jeep == null)
                {
                    Logger.Info("Event: evacuation ride lost; cleaning up.");
                    CleanupActive(active);
                    return true;
                }
                float jdx = jeep.Position.X - active.Target.X;
                float jdy = jeep.Position.Y - active.Target.Y;
                float jdist = (float)Math.Sqrt(jdx * jdx + jdy * jdy);
                if (AirdropPolicy.ShouldFinishEvac(jdist, nowMs, active.EvacUntilMs, _dropConfig.EvacFinishM))
                {
                    Logger.Info("Event: escort evacuated ({0:F0}m out); cleaning up.", jdist);
                    CleanupActive(active);
                    return true;
                }
                if (nowMs - active.LastRetaskMs >= 20000)
                {
                    active.LastRetaskMs = nowMs;
                    float destZ = active.Target.Z;
                    try { destZ = Extinction.WorldGeometry.GroundClamp(active.EvacDestX, active.EvacDestY, active.Target.Z).Z; } catch { }
                    var dest = new Vector3(active.EvacDestX, active.EvacDestY, destZ);
                    bool driving = false;
                    foreach (var ped in active.Peds)
                    {
                        try
                        {
                            if (ped == null || !ped.Exists() || ped.IsDead) continue;
                            Vehicle cur = null;
                            try { cur = ped.CurrentVehicle; } catch { }
                            if (cur != null && cur.Exists() && cur == jeep)
                            {
                                if (!driving)
                                {
                                    driving = true;
                                    try { ped.Task.DriveTo(jeep, dest, 25f, 5f, DrivingStyle.Rushed); } catch { }
                                }
                                continue;
                            }
                            if (cur != null && cur.Exists()) continue;
                            try { ped.Task.EnterVehicle(jeep, VehicleSeat.Any); } catch { }
                        }
                        catch { }
                    }
                }
                return false;
            }
            catch (Exception ex) { Logger.Debug("Drop evac update failed: {0}", ex.Message); return false; }
        }

        private void PruneGuardBlips(ActiveEvent active)
        {
            try
            {
                for (int i = active.GuardBlips.Count - 1; i >= 0; i--)
                {
                    bool alive = i < active.Peds.Count;
                    try
                    {
                        var ped = alive ? active.Peds[i] : null;
                        alive = ped != null && ped.Exists() && !ped.IsDead;
                    }
                    catch { alive = false; }
                    if (alive) continue;
                    try
                    {
                        var blip = active.GuardBlips[i];
                        if (blip != null) blip.Delete();
                    }
                    catch { }
                    active.GuardBlips.RemoveAt(i);
                }
            }
            catch { }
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
            for (int i = _active.Count - 1; i >= 0; i--)
            {
                var active = _active[i];
                if (EventPolicy.IsExpired(nowMs, active.ExpireMs))
                {
                    // Landed (unlooted) drops evacuate in stages instead of
                    // vanishing; evacuating escorts own their lifetime until
                    // ShouldFinishEvac; everything else cleans up immediately.
                    if (active.Type == WorldEventType.SupplyDrop && active.Phase == 2
                        && StartEvacuation(active, playerPos, nowMs))
                    {
                        continue;
                    }
                    if (active.Type == WorldEventType.SupplyDrop && active.Phase == 4)
                    {
                        continue;
                    }
                    if (active.Type == WorldEventType.SupplyDrop)
                        Logger.Info("Event: supply drop ended (phase {0}).", active.Phase);
                    CleanupActive(active);
                    _active.RemoveAt(i);
                    continue;
                }
                try
                {
                    if (active.Type == WorldEventType.Helicopter)
                    {
                        if (UpdateHelicopter(active, player, playerPos, nowMs)) _active.RemoveAt(i);
                    }
                    else if (active.Type == WorldEventType.Looters)
                    {
                        UpdateLooters(active, player, nowMs);
                    }
                    else if (active.Type == WorldEventType.Rescue)
                    {
                        UpdateRescue(active, player, playerPos, nowMs);
                    }
                    else if (active.Type == WorldEventType.SupplyDrop)
                    {
                        if (UpdateSupplyDrop(active, player, nowMs)) _active.RemoveAt(i);
                    }
                    else if (active.Type == WorldEventType.Raiders)
                    {
                        if (UpdateRaiders(active, player, nowMs)) _active.RemoveAt(i);
                    }
                    else if (active.Type == WorldEventType.Hunters)
                    {
                        if (UpdateHunters(active, player, playerPos, nowMs)) _active.RemoveAt(i);
                    }
                    else if (active.Type == WorldEventType.Convoy)
                    {
                        if (UpdateConvoy(active, player, playerPos, nowMs)) _active.RemoveAt(i);
                    }
                }
                catch (Exception ex) { Logger.Debug("Event update failed: {0}", ex.Message); }
            }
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
            try
            {
                StopDropSmoke(active);
                if (active.Blip != null)
                {
                    try { active.Blip.Delete(); } catch { }
                    active.Blip = null;
                }
                foreach (var blip in active.ExtraBlips)
                {
                    try { if (blip != null) blip.Delete(); } catch { }
                }
                active.ExtraBlips.Clear();
                foreach (var blip in active.GuardBlips)
                {
                    try { if (blip != null) blip.Delete(); } catch { }
                }
                active.GuardBlips.Clear();
                if (active.Crate != null)
                {
                    try { if (active.Crate.Exists()) active.Crate.Delete(); } catch { }
                    active.Crate = null;
                }
                if (active.Chute != null)
                {
                    try { if (active.Chute.Exists()) active.Chute.Delete(); } catch { }
                    active.Chute = null;
                }
                if (active.FlareProp != null)
                {
                    try { if (active.FlareProp.Exists()) active.FlareProp.Delete(); } catch { }
                    active.FlareProp = null;
                }
                if (!string.IsNullOrEmpty(active.SpotName))
                {
                    try { Loot()?.RemoveSpot(active.SpotName); } catch { }
                }
                Survivors.SurvivorManager survivors = null;
                try { survivors = _context.Services.Resolve<Survivors.SurvivorManager>(); } catch { }
                foreach (var ped in active.Peds)
                {
                    try
                    {
                        if (ped == null) continue;
                        int handle = ped.Handle;
                        if (ped.Exists()) ped.Delete();
                        survivors?.UnregisterPed(handle);
                    }
                    catch { }
                }
                if (active.Pilot != null)
                {
                    try { if (active.Pilot.Exists()) active.Pilot.Delete(); } catch { }
                    active.Pilot = null;
                }
                foreach (var veh in active.Vehicles)
                {
                    try { if (veh != null && veh.Exists()) veh.Delete(); } catch { }
                }
            }
            catch { }
        }

        private void Cleanup()
        {
            long nowMs = Environment.TickCount;
            for (int i = _active.Count - 1; i >= 0; i--)
            {
                if (EventPolicy.IsExpired(nowMs, _active[i].ExpireMs))
                {
                    CleanupActive(_active[i]);
                    _active.RemoveAt(i);
                }
            }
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

        private sealed class ActiveEvent
        {
            public WorldEventType Type;
            public long ExpireMs;
            public Ped TargetPed;
            public Ped Pilot;
            public Prop Crate;
            public Prop Chute;
            public Prop FlareProp;
            public long FallStartMs;
            public long LastPhysMs;
            public long LastFlareMs;
            public long FlyStartMs;
            public Vector3 FlyVelocity;
            public float FlyDirX = 1f;
            public float FlyDirY;
            public float PrevAlong;
            public bool PrevAlongValid;
            public bool Prepared;
            public int ReleaseAttempts;
            public long ReleaseTriggerMs;
            public long LastReleaseMs;
            public float RouteStartX;
            public float RouteStartY;
            public float RouteStartZ;
            public bool CrateSettled;
            public long EvacUntilMs;
            public float EvacDestX;
            public float EvacDestY;
            public Vector3 CrateVelocity;
            public int SmokeHandle = -1;
            public string TierTable;
            public int DropRolls;
            public int BonusWeapons;
            public long LastCombatMs;
            public bool Warned60;
            public bool WarnedZone;
            public bool CrateBlipped;
            public long LastBlipNameMs;
            public List<Ped> Peds = new List<Ped>();
            public List<Vehicle> Vehicles = new List<Vehicle>();
            public List<Blip> ExtraBlips = new List<Blip>();
            public List<Blip> GuardBlips = new List<Blip>();
            public Blip Blip;
            public string SpotName;
            public WorldPosition Target;
            public int Phase;
            public long LastNoiseMs;
            public long LastRetaskMs;
            public int WaypointIndex;
            public bool BlipRevealed;
            public int RouteIndex;
        }

        public void Shutdown()
        {
            for (int i = _active.Count - 1; i >= 0; i--) CleanupActive(_active[i]);
            _active.Clear();
            try
            {
                foreach (var p in _raiderGarrison)
                {
                    try { if (p != null && p.Exists()) p.Delete(); } catch { }
                }
                _raiderGarrison.Clear();
                foreach (var c in _raiderCrates)
                {
                    try { if (c != null && c.Exists()) c.Delete(); } catch { }
                }
                _raiderCrates.Clear();
                foreach (var b in _raiderBlips)
                {
                    try { if (b != null) b.Delete(); } catch { }
                }
                _raiderBlips.Clear();
                try
                {
                    var loot = Loot();
                    if (loot != null)
                    {
                        foreach (var table in _raiders.CrateTables)
                        {
                            try { loot.RemoveSpot("RaidersBase-" + table); } catch { }
                        }
                    }
                }
                catch { }
            }
            catch { }
            Logger.Debug("Event system shut down.");
        }
    }
}
