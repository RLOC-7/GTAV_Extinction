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
        private Events.LootersEvent _lootersEvent;
        private Events.RescueEvent _rescueEvent;
        private Events.HuntersEvent _huntersEvent;
        private Events.ConvoyEvent _convoyEvent;
        private Events.HelicopterEvent _heliEvent;
        private Events.SupplyDropEvent _dropEvent;
        private Events.RaidersEvent _raidersEvent;
        private long _spotSeq;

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
            _lootersEvent = new Events.LootersEvent(_context, _looters, new LootersWorldAdapter(this));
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
            _rescueEvent = new Events.RescueEvent(_context, _rescue, new RescueWorldAdapter(this));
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
                CrateMaxSlopeDz = Math.Max(0f, (float)cfg.GetDouble("Event.Raiders", "CrateMaxSlopeDz", raidersDefaults.CrateMaxSlopeDz)),
                CrateSettleTries = RaidersPolicy.ClampSettleTries(cfg.GetInt("Event.Raiders", "CrateSettleTries", raidersDefaults.CrateSettleTries)),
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
            _huntersEvent = new Events.HuntersEvent(_context, _hunters, _rng, new HuntersWorldAdapter(this));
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
            _convoyEvent = new Events.ConvoyEvent(_context, _convoy, _rng, new ConvoyWorldAdapter(this));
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
                ModdedChance = Survival.WeaponModPolicy.ClampChance(cfg.GetDouble("Events", "DropModdedChance", 0.35)),
                DropWeaponMin = Math.Max(0, cfg.GetInt("Events", "DropWeaponMin", 3)),
                DropWeaponMax = Math.Max(0, cfg.GetInt("Events", "DropWeaponMax", 5)),
                PlaneModel = cfg.GetString("Events", "DropPlaneModel", "TITAN"),
                FlybyDistance = Math.Max(300f, (float)cfg.GetDouble("Events", "DropFlybyDistance", 2500.0)),
                FlybySpeed = Math.Max(20f, (float)cfg.GetDouble("Events", "DropFlybySpeed", 60.0)),
                FlybyAltitude = Math.Max(60f, (float)cfg.GetDouble("Events", "DropFlybyAltitude", 150.0)),
                FlyClearanceM = Math.Max(0f, (float)cfg.GetDouble("Events", "DropFlyClearanceM", 80.0)),
                ReleaseRadius = Math.Max(10f, (float)cfg.GetDouble("Events", "DropReleaseRadius", 40.0)),
                ReleaseDamp = Math.Min(1.0, Math.Max(0.0, cfg.GetDouble("Events", "DropReleaseDamp", 0.15))),
                FlybyTimeoutMs = Math.Max(30000, cfg.GetInt("Events", "DropFlybyTimeoutMs", 150000)),
                StreamGraceMs = Math.Max(1000, cfg.GetInt("Events", "DropStreamGraceMs", 5000)),
                Gravity = Math.Max(1f, (float)cfg.GetDouble("Events", "DropGravity", 9.8)),
                TerminalVelocity = Math.Max(2f, (float)cfg.GetDouble("Events", "DropTerminalVelocity", 8.0)),
                ChuteDelayMs = Math.Max(0, cfg.GetInt("Events", "DropChuteDelayMs", 1500)),
                MaxFallStepM = Math.Max(1f, (float)cfg.GetDouble("Events", "DropMaxFallStepM", 4.0)),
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
            _dropEvent = new Events.SupplyDropEvent(_context, _dropConfig, _rng, new SupplyDropWorldAdapter(this));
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
                WreckLootTable = cfg.GetString("Events", "HeliLootTable", "Military"),
                GuardCount = HelicopterPolicy.ClampGuards(cfg.GetInt("Events", "HeliGuards", 3)),
                GuardLeashM = Math.Max(0f, (float)cfg.GetDouble("Events", "HeliGuardLeashM", 25.0)),
                WreckRolls = HelicopterPolicy.ClampNonNegative(cfg.GetInt("Events", "HeliRolls", 2)),
                WreckBonusWeapons = HelicopterPolicy.ClampNonNegative(cfg.GetInt("Events", "HeliBonusWeapons", 1)),
                ModdedChance = Survival.WeaponModPolicy.ClampChance(cfg.GetDouble("Events", "HeliModdedChance", 0.35))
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
            _heliEvent = new Events.HelicopterEvent(_context, _heliConfig, new HelicopterWorldAdapter(this));
            _raiderRestockMs = Math.Max(60000, cfg.GetInt("Events", "RaidersRestockMs", 1800000));
            _raidersEvent = new Events.RaidersEvent(_context, _raiders, _rng, new RaidersWorldAdapter(this));
            _raidersEvent.StartBase();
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

        public void Tick()
        {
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
            try { _raidersEvent?.TickBase(player, playerPos, nowMs); } catch { }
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
                if (type == WorldEventType.Looters && _lootersEvent != null)
                {
                    active = _lootersEvent.ActiveCount;
                }
                else if (type == WorldEventType.Rescue && _rescueEvent != null)
                {
                    active = _rescueEvent.ActiveCount;
                }
                else if (type == WorldEventType.Hunters && _huntersEvent != null)
                {
                    active = _huntersEvent.ActiveCount;
                }
                else if (type == WorldEventType.Convoy && _convoyEvent != null)
                {
                    active = _convoyEvent.ActiveCount;
                }
                else if (type == WorldEventType.Helicopter && _heliEvent != null)
                {
                    active = _heliEvent.ActiveCount;
                }
                else if (type == WorldEventType.SupplyDrop && _dropEvent != null)
                {
                    active = _dropEvent.ActiveCount;
                }
                else if (type == WorldEventType.Raiders && _raidersEvent != null)
                {
                    active = _raidersEvent.ActiveCount;
                }
                else
                {
                    active = 0;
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
                    case WorldEventType.Outbreak: return FireOutbreak(playerPos, nowMs);
                    case WorldEventType.Convoy: return FireConvoy(player, playerPos, nowMs);
                    case WorldEventType.Helicopter: return FireHelicopter(player, playerPos, nowMs);
                    case WorldEventType.Looters: return FireLooters(player, playerPos, nowMs);
                    case WorldEventType.Rescue: return FireRescue(playerPos, nowMs);
                    case WorldEventType.Raiders: return FireRaiders(player, playerPos, nowMs);
                    case WorldEventType.Hunters: return FireHunters(player, playerPos, nowMs);
                }
                return false;
            }
            catch (Exception ex) { Logger.Debug("Event {0} failed: {1}", type, ex.Message); return false; }
        }

        private bool FireSupplyDrop(WorldPosition playerPos, long nowMs)
        {
            if (_dropEvent == null) return false;
            return _dropEvent.Fire(null, playerPos, nowMs);
        }

        public static string RollSupplyTier(double roll)
        {
            return SupplyDropPolicy.TierTable(SupplyDropPolicy.TierForRoll(roll, 0.15, 0.25));
        }

        /// <summary>Unique loot-spot name for an event (shared sequence).</summary>
        private string NextSpotName(string prefix, long nowMs)
        {
            return prefix + "-" + (nowMs % 100000) + "-" + (_spotSeq++ % 1000);
        }

        private sealed class SupplyDropWorldAdapter : Events.ISupplyDropWorld
        {
            private readonly EventManager _manager;

            public SupplyDropWorldAdapter(EventManager manager) { _manager = manager; }

            private SupplyDropConfig Drop => _manager._dropConfig;
            private Logger Logger => _manager._context.Logger;

            public WorldPosition OpenLanding(float x, float y, float z)
            {
                return Extinction.WorldGeometry.TryGetOpenLanding(x, y, z);
            }

            public WorldPosition? Ground(float x, float y, float z)
            {
                return Extinction.WorldGeometry.TryGetGround(x, y, z);
            }

            public WorldPosition? OutdoorGround(float x, float y, float z)
            {
                return Extinction.WorldGeometry.TryGetOutdoorGround(x, y, z, true);
            }

            public WorldPosition GroundClamp(float x, float y, float z)
            {
                return Extinction.WorldGeometry.GroundClamp(x, y, z);
            }

            public bool IsWaterAt(WorldPosition pos) => EventManager.IsWaterAt(pos);

            public bool HasLoot() => _manager.Loot() != null;

            public System.Collections.Generic.IReadOnlyList<AirdropLocation> FixedLocations()
            {
                return _manager.AirdropLocations;
            }

            public WorldPosition? RingPoint(WorldPosition center, float minD, float maxD)
            {
                return _manager.RingPoint(center, minD, maxD);
            }

            public WorldPosition? RandomMapPoint()
            {
                var rng = _manager._rng;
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

            public string NextSpotName(string prefix, long nowMs) => _manager.NextSpotName(prefix, nowMs);

            public string RegionName(WorldPosition pos) => _manager.RegionName(pos);

            public void PreloadModels(string tierTable)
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

            public Vehicle SpawnPlane(WorldPosition start)
            {
                return _manager.SpawnVehicle(Drop.PlaneModel, start, 0f);
            }

            public Ped SpawnPilot(WorldPosition start)
            {
                return _manager.SpawnPed("S_M_M_PILOT_01", start, 0f);
            }

            public void MakeMission(Entity entity)
            {
                try { Function.Call(Hash.SET_ENTITY_AS_MISSION_ENTITY, entity, true, true); } catch { }
            }

            public void SeatPilot(Ped pilot, Vehicle plane)
            {
                try { pilot.SetIntoVehicle(plane, VehicleSeat.Driver); } catch { }
            }

            public void SetPlaneVelocity(Vehicle plane, float vx, float vy)
            {
                try { plane.Velocity = new Vector3(vx, vy, 0f); } catch { }
            }

            public void SetPlaneHeading(Vehicle plane, float heading)
            {
                try { plane.Heading = heading; } catch { }
            }

            public bool SetEntityPos(Entity entity, Vector3 pos)
            {
                try { entity.Position = pos; return true; } catch { return false; }
            }

            public void KeepEngineOn(Vehicle plane, float speed)
            {
                try { Function.Call(Hash.SET_VEHICLE_ENGINE_ON, plane, true, true, false); } catch { }
                try { Function.Call(Hash.SET_VEHICLE_FORWARD_SPEED, plane, speed); } catch { }
            }

            public Vector3 PlanePos(Vehicle plane) => plane.Position;
            public Vector3 PlaneVel(Vehicle plane) => plane.Velocity;

            public bool ExistsVehicle(Vehicle veh)
            {
                try { return veh != null && veh.Exists(); } catch { return false; }
            }

            public void DeleteVehicle(Vehicle veh)
            {
                try { if (veh != null && veh.Exists()) veh.Delete(); } catch { }
            }

            public void DeletePed(Ped ped)
            {
                try { if (ped != null && ped.Exists()) ped.Delete(); } catch { }
            }

            public System.Collections.Generic.List<Ped> SpawnGuards(WorldPosition target)
            {
                if (Drop.GuardCount <= 0) return new System.Collections.Generic.List<Ped>();
                Survivors.SurvivorManager survivors = null;
                try { survivors = _manager._context.Services.Resolve<Survivors.SurvivorManager>(); } catch { }
                if (survivors == null) return null;
                var guards = new System.Collections.Generic.List<Ped>();
                for (int i = 0; i < Drop.GuardCount; i++)
                {
                    try
                    {
                        var p = _manager.RingPoint(target, 3f, 10f) ?? target;
                        string sniper = i == 0 && Drop.SniperFirst ? "WEAPON_SNIPERRIFLE" : null;
                        var ped = survivors.SpawnAt(p, Survivors.SurvivorType.Military, true, hostile: true, weaponOverride: sniper, leashRadius: Drop.GuardLeashM);
                        if (ped != null) guards.Add(ped);
                    }
                    catch (Exception ex) { Logger.Debug("Drop guard failed: {0}", ex.Message); }
                }
                return guards;
            }

            public Vehicle SpawnJeep(WorldPosition target)
            {
                if (!Drop.EscapeVehicle) return null;
                try
                {
                    var vp = _manager.RingPoint(target, 20f, 30f) ?? target;
                    var street = GTA.World.GetNextPositionOnStreet(new Vector3(vp.X, vp.Y, vp.Z).Around(25f));
                    var veh = _manager.SpawnVehicle(Drop.JeepModel, ToWorld(street), _manager._rng.Next(360));
                    if (veh != null)
                    {
                        try { Function.Call(Hash.SET_ENTITY_AS_MISSION_ENTITY, veh, true, true); } catch { }
                        return veh;
                    }
                }
                catch (Exception ex) { Logger.Debug("Drop escape vehicle failed: {0}", ex.Message); }
                return null;
            }

            public double HostilesChance()
            {
                return _manager._context.Configuration.GetDouble("Events", "DropHostilesChance", 0.35);
            }

            public System.Collections.Generic.List<Ped> SpawnHostiles(WorldPosition target, int count)
            {
                Survivors.SurvivorManager survivors = null;
                try { survivors = _manager._context.Services.Resolve<Survivors.SurvivorManager>(); } catch { }
                if (survivors == null) return null;
                var hostiles = new System.Collections.Generic.List<Ped>();
                for (int i = 0; i < count; i++)
                {
                    try
                    {
                        // SP parity: hostiles close to crate (10f), not 60f away
                        var p = _manager.RingPoint(target, 8f, 12f) ?? target;
                        var ped = survivors.SpawnAt(p, Survivors.SurvivorType.Bandit, false);
                        if (ped != null) hostiles.Add(ped);
                    }
                    catch (Exception ex) { Logger.Debug("Drop hostile failed: {0}", ex.Message); }
                }
                return hostiles;
            }

            public Prop SpawnCrateAt(WorldPosition pos, string[] models)
            {
                var candidates = new System.Collections.Generic.List<string>();
                if (models != null) candidates.AddRange(models);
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

            public bool ExistsProp(Prop prop)
            {
                try { return prop != null && prop.Exists(); } catch { return false; }
            }

            public Vector3 PropPos(Prop prop) => prop.Position;

            public void SetPropPos(Prop prop, Vector3 pos)
            {
                try { prop.Position = pos; } catch { }
            }

            public void SetCrateFrozen(Prop crate, bool frozen)
            {
                try { crate.IsPositionFrozen = frozen; } catch { }
            }

            public void SetLodDist(Prop crate, int dist)
            {
                try { Function.Call(Hash.SET_ENTITY_LOD_DIST, crate, dist); } catch { }
            }

            public void ReleaseCrateModel(Prop crate)
            {
                try
                {
                    var cmodel = new Model(crate.Model.Hash);
                    cmodel.MarkAsNoLongerNeeded();
                }
                catch { }
            }

            public Prop SpawnChute(WorldPosition pos)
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

            public Prop SpawnFlare(Prop crate, WorldPosition cratePos)
            {
                if (crate == null || !crate.Exists()) return null;
                try
                {
                    Vector3 flarePos = new Vector3(cratePos.X + 0.6f, cratePos.Y + 0.6f, cratePos.Z);
                    string[] candidates = { "weapon_flare", "prop_flare_01b", "prop_flare_01", "prop_flare_02" };
                    Prop flare = null;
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
                            flare = prop;
                            break;
                        }
                        catch { }
                    }
                    StartGroundFlarePtfx(flare, crate, flarePos);
                    return flare;
                }
                catch (Exception ex) { Logger.Debug("Spawn flare on ground failed: {0}", ex.Message); return null; }
            }

            private void StartGroundFlarePtfx(Prop flare, Prop crate, Vector3 flarePos)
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
                    Entity targetEntity = flare != null && flare.Exists() ? (Entity)flare : crate;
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

            public void DeleteProp(Prop prop)
            {
                try { if (prop != null && prop.Exists()) prop.Delete(); } catch { }
            }

            public int StartSmoke(Prop crate)
            {
                if (!Drop.Smoke || crate == null || !crate.Exists()) return -1;
                int handle = TryStartSmokePtfx(crate);
                if (handle > 0) return handle;
                try
                {
                    Function.Call(Hash.START_ENTITY_FIRE, crate);
                    return -2;
                }
                catch (Exception ex) { Logger.Debug("Drop smoke failed: {0}", ex.Message); return -1; }
            }

            private int TryStartSmokePtfx(Prop crate)
            {
                try
                {
                    string asset = string.IsNullOrWhiteSpace(Drop.SmokeAsset) ? "core" : Drop.SmokeAsset;
                    string effect = string.IsNullOrWhiteSpace(Drop.SmokeEffect) ? "exp_grd_flare" : Drop.SmokeEffect;
                    Function.Call(Hash.REQUEST_NAMED_PTFX_ASSET, asset);
                    long start = Environment.TickCount;
                    while (!Function.Call<bool>(Hash.HAS_NAMED_PTFX_ASSET_LOADED, asset) && Environment.TickCount - start < 2000)
                    {
                        GTA.Script.Yield();
                    }
                    if (!Function.Call<bool>(Hash.HAS_NAMED_PTFX_ASSET_LOADED, asset)) return -1;
                    Function.Call(Hash.USE_PARTICLE_FX_ASSET, asset);
                    int handle = Function.Call<int>(Hash.START_PARTICLE_FX_LOOPED_ON_ENTITY,
                        effect, crate, 0f, 0f, 0.5f, 0f, 0f, 0f, 1.5f, false, false, false);
                    if (handle == 0) return -1;
                    Function.Call(Hash.SET_PARTICLE_FX_LOOPED_COLOUR, handle, 1f, 0f, 0f);
                    Function.Call(Hash.REMOVE_NAMED_PTFX_ASSET, asset);
                    return handle;
                }
                catch (Exception ex) { Logger.Debug("Drop ptfx failed: {0}", ex.Message); return -1; }
            }

            public void StopSmoke(Prop crate, int handle)
            {
                if (handle < 0 && handle != -2) return;
                try
                {
                    if (handle >= 0) Function.Call(Hash.STOP_PARTICLE_FX_LOOPED, handle, false);
                    if (crate != null && crate.Exists())
                        Function.Call(Hash.STOP_ENTITY_FIRE, crate);
                }
                catch { }
            }

            public void RestartFire(Prop crate)
            {
                try { Function.Call(Hash.START_ENTITY_FIRE, crate); } catch { }
            }

            public void ThrowFlare(Ped player, WorldPosition target)
            {
                try
                {
                    uint flareHash = (uint)WeaponHash.Flare;
                    if (player != null && player.Exists())
                    {
                        Function.Call(Hash.SHOOT_SINGLE_BULLET_BETWEEN_COORDS,
                            target.X, target.Y, target.Z + 3f, target.X, target.Y, target.Z - 1f,
                            0, true, flareHash, player, false, false, 10f);
                    }
                }
                catch (Exception ex) { Logger.Debug("Supply flare throw failed: {0}", ex.Message); }
            }

            public Blip CreateAreaBlip(WorldPosition ground)
            {
                try
                {
                    var areaBlip = GTA.World.CreateBlip(new Vector3(ground.X, ground.Y, ground.Z).Around(45f), Drop.ZoneRadius);
                    areaBlip.Color = _manager.ParseBlipColor(Drop.BlipColorName, BlipColor.Yellow);
                    areaBlip.Alpha = 150;
                    try { areaBlip.IsShortRange = false; } catch { }
                    return areaBlip;
                }
                catch (Exception ex) { Logger.Debug("Drop area blip failed: {0}", ex.Message); return null; }
            }

            public Blip AttachDropBlip(WorldPosition ground)
            {
                try
                {
                    var blip = Function.Call<Blip>(Hash.ADD_BLIP_FOR_COORD, ground.X, ground.Y, ground.Z);
                    blip.Sprite = BlipSprite.Standard;
                    blip.Color = _manager.ParseBlipColor(Drop.BlipColorName, BlipColor.Yellow);
                    blip.ShowRoute = true;
                    try { blip.IsFlashing = true; } catch { }
                    try { blip.IsShortRange = false; } catch { }
                    blip.Name = "Supply Drop";
                    return blip;
                }
                catch (Exception ex) { Logger.Debug("Supply blip failed: {0}", ex.Message); return null; }
            }

            public Blip AttachCrateBlip(Prop crate)
            {
                try
                {
                    Blip blip = Function.Call<Blip>(Hash.ADD_BLIP_FOR_ENTITY, crate.Handle);
                    if (blip == null) return null;
                    blip.Sprite = _manager.ParseBlipSprite(Drop.CrateBlipSprite, BlipSprite.CrateDrop);
                    blip.Color = _manager.ParseBlipColor(Drop.BlipColorName, BlipColor.Yellow);
                    try { blip.IsShortRange = false; } catch { }
                    blip.Name = "Supply Drop";
                    return blip;
                }
                catch { return null; }
            }

            public Blip AttachGuardBlip(Ped ped)
            {
                try
                {
                    var blip = Function.Call<Blip>(Hash.ADD_BLIP_FOR_ENTITY, ped.Handle);
                    blip.Color = _manager.ParseBlipColor(Drop.BlipColorName, BlipColor.Yellow);
                    blip.Name = "Militar hostil";
                    try { blip.IsFlashing = false; } catch { }
                    return blip;
                }
                catch (Exception ex) { Logger.Debug("Drop guard blip failed: {0}", ex.Message); return null; }
            }

            public void DeleteBlip(Blip blip)
            {
                try { if (blip != null) blip.Delete(); } catch { }
            }

            public void RenameBlip(Blip blip, string name)
            {
                try { if (blip != null) blip.Name = name; } catch { }
            }

            public void ReleasePed(Ped ped) => DeleteAndUnregister(_manager, ped);

            public void AddSpot(string name, WorldPosition target, float radius, string table, long lifeMs, int rolls, bool oneShot, int bonusWeapons, double moddedChance)
            {
                var loot = _manager.Loot();
                loot?.AddDynamicSpot(name, target, radius, table, lifeMs, rolls, oneShot: oneShot, bonusWeapons: bonusWeapons, moddedChance: moddedChance);
            }

            public void MoveSpot(string name, WorldPosition target, float radius, string table, long lifeMs, int rolls, bool oneShot, int bonusWeapons, double moddedChance)
            {
                var loot = _manager.Loot();
                if (loot == null) return;
                loot.RemoveSpot(name);
                loot.AddDynamicSpot(name, target, radius, table, lifeMs, rolls, oneShot: oneShot, bonusWeapons: bonusWeapons, moddedChance: moddedChance);
            }

            public void RemoveSpot(string name)
            {
                try { _manager.Loot()?.RemoveSpot(name); } catch { }
            }

            public bool IsSpotAvailable(string name, long nowMs)
            {
                var loot = _manager.Loot();
                if (loot == null) return false;
                return loot.IsSpotAvailable(name, nowMs);
            }

            public void EmitNoise(NoiseType type, WorldPosition pos, float radius)
            {
                try { _manager.Noise()?.Emit(type, pos, radius); } catch { }
            }

            public WorldPosition PlayerPos(Ped player) => ToWorld(player.Position);

            public bool IsAlivePed(Ped ped)
            {
                try { return ped != null && ped.Exists() && !ped.IsDead; } catch { return false; }
            }

            public bool ExistsPed(Ped ped)
            {
                try { return ped != null && ped.Exists(); } catch { return false; }
            }

            public bool IsAliveVehicle(Vehicle veh)
            {
                try { return veh != null && veh.Exists() && !veh.IsDead; } catch { return false; }
            }

            public WorldPosition VehiclePos(Vehicle veh) => ToWorld(veh.Position);

            public Vehicle CurrentVehicle(Ped ped)
            {
                try { return ped.CurrentVehicle; } catch { return null; }
            }

            public void EnterVehicle(Ped ped, Vehicle veh, VehicleSeat seat)
            {
                try { ped.Task.EnterVehicle(veh, seat); } catch { }
            }

            public void DriveTo(Ped driver, Vehicle veh, WorldPosition dest, float speed)
            {
                try { driver.Task.DriveTo(veh, new Vector3(dest.X, dest.Y, dest.Z), speed, 5f, DrivingStyle.Rushed); } catch { }
            }

            public void RefundCooldown()
            {
                try { _manager._lastMs.Remove(WorldEventType.SupplyDrop); } catch { }
            }

            public void Notify(string text) => _manager.NotifyEvent(text);

            public void Cue(string sound, string soundSet) => _manager.CueAudio(sound, soundSet);

            public void ShowToast(string text)
            {
                GTA.UI.Notification.Show(text);
            }
        }

        private bool FireOutbreak(WorldPosition playerPos, long nowMs)
        {
            var outbreak = new Events.OutbreakEvent(
                _context,
                _outbreak,
                _rng,
                new OutbreakSpawnAdapter(this),
                RingPoint,
                IsNightNow,
                IsShelterProtected,
                NotifyEvent);
            return outbreak.Fire(null, playerPos, nowMs);
        }

        private bool IsShelterProtected(WorldPosition pos)
        {
            try
            {
                var shelter = _context.Services.Resolve<Shelter.ShelterManager>();
                if (shelter != null && shelter.IsProtected(pos)) return true;
            }
            catch { }
            return false;
        }

        private sealed class OutbreakSpawnAdapter : Events.IOutbreakSpawns
        {
            private readonly EventManager _manager;

            public OutbreakSpawnAdapter(EventManager manager) { _manager = manager; }

            public bool HasZombies => _manager.Zombies() != null;

            public int Headroom
            {
                get
                {
                    var zombies = _manager.Zombies();
                    if (zombies == null) return 0;
                    return zombies.MaxGlobal - zombies.ZombieCount - zombies.QueuedSpawnCount;
                }
            }

            public ZombieType PickThreatType() => _manager.Zombies().PickThreatType();

            public bool QueueSpawn(ZombieType type, WorldPosition position)
            {
                return _manager.Zombies().QueueSpawn(type, position, isHordeMember: false);
            }

            public void Scream(WorldPosition position, float radius)
            {
                _manager.Noise()?.Emit(NoiseType.Scream, position, radius);
            }
        }

        private bool FireConvoy(Ped player, WorldPosition playerPos, long nowMs)
        {
            if (_convoyEvent == null) return false;
            return _convoyEvent.Fire(player, playerPos, nowMs);
        }

        private sealed class ConvoyWorldAdapter : Events.IConvoyWorld
        {
            private readonly EventManager _manager;

            public ConvoyWorldAdapter(EventManager manager) { _manager = manager; }

            public long GetLifeMs()
            {
                return Math.Max(300000, _manager._context.Configuration.GetInt("Events", "ConvoyLifeMs", 1800000));
            }

            public Events.ConvoyUpdateTuning GetUpdateTuning()
            {
                var cfg = _manager._context.Configuration;
                return new Events.ConvoyUpdateTuning
                {
                    DetectM = Math.Max(20f, (float)cfg.GetDouble("Events", "ConvoyDetectionM", 100.0)),
                    RevealM = Math.Max(50f, (float)cfg.GetDouble("Events", "ConvoyBlipRevealM", 150.0)),
                    RetaskMs = Math.Max(1000, cfg.GetInt("Events", "ConvoyRetaskMs", 5000)),
                    WaypointRadius = Math.Max(10f, (float)cfg.GetDouble("Events", "ConvoyWaypointRadius", 30.0)),
                    EscapeRadius = Math.Max(10f, (float)cfg.GetDouble("Events", "ConvoyEscapeRadius", 30.0))
                };
            }

            public WorldPosition FormationGround(WorldPosition slot)
            {
                return Extinction.WorldGeometry.TryGetGround(slot.X, slot.Y, slot.Z) ?? slot;
            }

            public int PickHeading() => _manager._rng.Next(360);

            public Vehicle SpawnVehicle(string model, WorldPosition pos, int heading)
            {
                return _manager.SpawnVehicle(model, pos, heading);
            }

            public void MakeMission(Entity entity)
            {
                try { Function.Call(Hash.SET_ENTITY_AS_MISSION_ENTITY, entity, true, true); } catch { }
            }

            public bool IsSeatFree(Vehicle veh, VehicleSeat seat)
            {
                try { return veh.IsSeatFree(seat); } catch { return false; }
            }

            public Ped SpawnTrooper(WorldPosition pos)
            {
                try { return _manager.SpawnPed(_manager._convoy.CrewModel, pos, 0f); } catch { return null; }
            }

            public WeaponHash PickGun(int index) => _manager._convoyGuns[index % _manager._convoyGuns.Length];

            public bool ArmTrooper(Ped ped, WeaponHash gun)
            {
                try
                {
                    Function.Call(Hash.GIVE_WEAPON_TO_PED, ped, (uint)gun, _manager._convoy.Ammo, false, false);
                    return true;
                }
                catch { return false; }
            }

            public bool SeatPed(Ped ped, Vehicle veh, VehicleSeat seat)
            {
                try
                {
                    ped.SetIntoVehicle(veh, seat);
                    return true;
                }
                catch (Exception ex) { _manager.Logger.Debug("Convoy board failed: {0}", ex.Message); return false; }
            }

            public Ped GetDriver(Vehicle veh)
            {
                try { return veh.Driver; } catch { return null; }
            }

            public void DriveTo(Ped driver, Vehicle veh, WorldPosition dest, float speed)
            {
                try { driver.Task.DriveTo(veh, new Vector3(dest.X, dest.Y, dest.Z), speed, 5f, DrivingStyle.Rushed); }
                catch (Exception ex) { _manager.Logger.Debug("Convoy drive failed: {0}", ex.Message); }
            }

            public string RegionName(WorldPosition pos) => _manager.RegionName(pos);

            public Blip CreateCargoBlip(Vehicle cargo)
            {
                if (cargo == null || !cargo.Exists()) return null;
                try
                {
                    var blip = Function.Call<Blip>(Hash.ADD_BLIP_FOR_ENTITY, cargo.Handle);
                    blip.Sprite = BlipSprite.Standard;
                    blip.Color = _manager.ParseBlipColor(_manager._convoy.BlipColor, BlipColor.Red);
                    blip.Name = EventText.OrDefault(_manager._convoy.BlipName, "Comboio militar");
                    return blip;
                }
                catch (Exception ex) { _manager.Logger.Debug("Convoy blip failed: {0}", ex.Message); return null; }
            }

            public void DeleteBlip(Blip blip)
            {
                try { if (blip != null) blip.Delete(); } catch { }
            }

            public bool ExistsVehicle(Vehicle veh)
            {
                try { return veh != null && veh.Exists(); } catch { return false; }
            }

            public bool IsAliveVehicle(Vehicle veh)
            {
                try { return veh != null && veh.Exists() && !veh.IsDead; } catch { return false; }
            }

            public bool IsVehicleGone(Vehicle veh)
            {
                try { return veh == null || !veh.Exists() || veh.IsDead; } catch { return true; }
            }

            public WorldPosition VehiclePos(Vehicle veh) => ToWorld(veh.Position);

            public bool IsAlivePed(Ped ped)
            {
                try { return ped != null && ped.Exists() && !ped.IsDead; } catch { return false; }
            }

            public bool IsInVehicle(Ped ped)
            {
                try { return ped != null && ped.IsInVehicle(); } catch { return false; }
            }

            public void DismountPed(Ped ped)
            {
                try
                {
                    if (ped == null || !ped.Exists() || ped.IsDead) return;
                    Vehicle v = null;
                    try { v = ped.CurrentVehicle; } catch { }
                    if (v != null && v.Exists()) Function.Call(Hash.TASK_LEAVE_VEHICLE, ped, v, 0);
                }
                catch { }
            }

            public void CombatPed(Ped ped, Ped target)
            {
                try { Function.Call(Hash.TASK_COMBAT_PED, ped, target, 0, 16); } catch { }
            }

            public Ped GetPlayerPed()
            {
                try
                {
                    var me = GamePlayer.TryGetPed();
                    if (me != null && me.Exists() && !me.IsDead) return me;
                }
                catch { }
                return null;
            }

            public void BlastNoise(WorldPosition anchor, float radius)
            {
                try { _manager.Noise()?.Emit(NoiseType.Gunshot, anchor, radius); } catch { }
            }

            public void DeleteVehicle(Vehicle veh)
            {
                try { if (veh != null && veh.Exists()) veh.Delete(); } catch { }
            }

            public void ReleasePed(Ped ped) => DeleteAndUnregister(_manager, ped);

            public void Notify(string text) => _manager.NotifyEvent(text);

            public void Cue(string sound, string soundSet) => _manager.CueAudio(sound, soundSet);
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

        #region Base raiders (Merryweather squad from Camp Altruist)

        private bool FireRaiders(Ped player, WorldPosition playerPos, long nowMs)
        {
            if (_raidersEvent == null) return false;
            return _raidersEvent.Fire(player, playerPos, nowMs);
        }

        private sealed class RaidersWorldAdapter : Events.IRaidersWorld
        {
            private readonly EventManager _manager;

            public RaidersWorldAdapter(EventManager manager) { _manager = manager; }

            private RaidersConfig Raiders => _manager._raiders;
            private Logger Logger => _manager._context.Logger;

            public WorldPosition OpenLanding(float x, float y, float z)
            {
                return Extinction.WorldGeometry.TryGetOpenLanding(x, y, z);
            }

            public WorldPosition? Ground(float x, float y, float z)
            {
                return Extinction.WorldGeometry.TryGetGround(x, y, z);
            }

            public WorldPosition? OutdoorGround(float x, float y, float z)
            {
                return Extinction.WorldGeometry.TryGetOutdoorGround(x, y, z, true);
            }

            public WorldPosition GroundClamp(float x, float y, float z)
            {
                return Extinction.WorldGeometry.GroundClamp(x, y, z);
            }

            public bool IsWaterAt(WorldPosition pos) => EventManager.IsWaterAt(pos);

            public string BaseConfigRaw()
            {
                return _manager._context.Configuration.GetString("Events", "RaidersBase", "-970,4795,80");
            }

            public Ped SpawnRaider(WorldPosition pos, float heading, int loadoutIndex)
            {
                string[] models = Raiders.Models.Length > 0 ? Raiders.Models : new[] { "S_M_M_SECURITY_01" };
                foreach (var model in models)
                {
                    try
                    {
                        var ped = _manager.SpawnPed(model, pos, heading);
                        if (ped == null) continue;
                        try { Function.Call(Hash.SET_ENTITY_AS_MISSION_ENTITY, ped, true, true); } catch { }
                        try
                        {
                            var gun = _manager._raiderGuns[loadoutIndex % _manager._raiderGuns.Length];
                            Function.Call(Hash.GIVE_WEAPON_TO_PED, ped, (uint)gun, Raiders.Ammo, false, false);
                        }
                        catch (Exception ex) { Logger.Debug("Raider arm failed: {0}", ex.Message); }
                        return ped;
                    }
                    catch { }
                }
                return null;
            }

            public int PickHeading() => _manager._rng.Next(360);

            public Blip CreateBaseBlip(WorldPosition home)
            {
                try
                {
                    var blip = Function.Call<Blip>(Hash.ADD_BLIP_FOR_COORD, home.X, home.Y, home.Z);
                    blip.Sprite = BlipSprite.Standard;
                    blip.Color = BlipColor.Red;
                    blip.Name = EventText.OrDefault(Raiders.BaseBlipName, "Base saqueadora");
                    return blip;
                }
                catch (Exception ex) { Logger.Debug("Raider base blip failed: {0}", ex.Message); return null; }
            }

            public Prop SpawnCrate(WorldPosition pos, string model)
            {
                return _manager.SpawnCrate(pos, model);
            }

            public void SettleCrate(Prop crate, WorldPosition pos)
            {
                try
                {
                    var ground = Extinction.WorldGeometry.GroundClamp(pos.X, pos.Y, pos.Z);
                    float wantZ = ground.Z + 0.05f;
                    try { crate.IsPositionFrozen = false; } catch { }
                    crate.Position = new Vector3(ground.X, ground.Y, wantZ);
                    try { crate.IsPositionFrozen = true; } catch { }
                }
                catch (Exception ex) { Logger.Debug("Raider crate settle failed: {0}", ex.Message); }
            }

            public void AddCrateSpot(string spotName, WorldPosition pos, float radius, string table, long restockMs)
            {
                var loot = _manager.Loot();
                if (loot == null) return;
                loot.RemoveSpot(spotName);
                loot.AddDynamicSpot(spotName, pos, radius, table, restockMs, 0, oneShot: false, bonusWeapons: 0);
            }

            public void RemoveSpot(string name)
            {
                try { _manager.Loot()?.RemoveSpot(name); } catch { }
            }

            public Blip AttachCrateBlip(Prop crate, string table)
            {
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
                    return blip;
                }
                catch (Exception ex) { Logger.Debug("Raider crate blip failed: {0}", ex.Message); return null; }
            }

            public void DeleteBlip(Blip blip)
            {
                try { if (blip != null) blip.Delete(); } catch { }
            }

            public bool ExistsPed(Ped ped)
            {
                try { return ped != null && ped.Exists(); } catch { return false; }
            }

            public bool IsAlivePed(Ped ped)
            {
                try { return ped != null && ped.Exists() && !ped.IsDead; } catch { return false; }
            }

            public bool ExistsProp(Prop prop)
            {
                try { return prop != null && prop.Exists(); } catch { return false; }
            }

            public void ReleasePed(Ped ped) => DeleteAndUnregister(_manager, ped);

            public void DeletePed(Ped ped)
            {
                try { if (ped != null && ped.Exists()) ped.Delete(); } catch { }
            }

            public void DeleteProp(Prop prop)
            {
                try { if (prop != null && prop.Exists()) prop.Delete(); } catch { }
            }

            public WorldPosition? RingPoint(WorldPosition center, float minD, float maxD)
            {
                return _manager.RingPoint(center, minD, maxD);
            }

            public WorldPosition? ShelterTarget()
            {
                try
                {
                    var shelter = _manager._context.Services.Resolve<Shelter.ShelterManager>();
                    if (shelter != null && shelter.HasShelter) return shelter.Position;
                }
                catch { }
                return null;
            }

            public Vehicle SpawnVehicle(string model, WorldPosition pos)
            {
                return _manager.SpawnVehicle(model, pos, 0f);
            }

            public void MakeMission(Entity entity)
            {
                try { Function.Call(Hash.SET_ENTITY_AS_MISSION_ENTITY, entity, true, true); } catch { }
            }

            public Blip CreateRaidBlip(Vehicle veh)
            {
                try
                {
                    var vblip = Function.Call<Blip>(Hash.ADD_BLIP_FOR_ENTITY, veh.Handle);
                    vblip.Sprite = BlipSprite.Standard;
                    vblip.Color = _manager.ParseBlipColor(Raiders.BlipColor, BlipColor.Red);
                    vblip.Name = EventText.OrDefault(Raiders.BlipName, "Saqueadores");
                    return vblip;
                }
                catch (Exception ex) { Logger.Debug("Raiders blip failed: {0}", ex.Message); return null; }
            }

            public bool IsSeatFree(Vehicle veh, VehicleSeat seat)
            {
                try { return veh.IsSeatFree(seat); } catch { return false; }
            }

            public bool BoardPed(Ped ped, Vehicle veh, VehicleSeat seat)
            {
                try
                {
                    ped.SetIntoVehicle(veh, seat);
                    return true;
                }
                catch (Exception ex) { Logger.Debug("Raiders board failed: {0}", ex.Message); return false; }
            }

            public Ped GetDriver(Vehicle veh)
            {
                try { return veh.Driver; } catch { return null; }
            }

            public void DriveTo(Ped driver, Vehicle veh, WorldPosition dest, float speed)
            {
                try { driver.Task.DriveTo(veh, new Vector3(dest.X, dest.Y, dest.Z), speed, 5f, DrivingStyle.Rushed); }
                catch (Exception ex) { Logger.Debug("Raiders drive failed: {0}", ex.Message); }
            }

            public bool IsAliveVehicle(Vehicle veh)
            {
                try { return veh != null && veh.Exists() && !veh.IsDead; } catch { return false; }
            }

            public bool ExistsVehicle(Vehicle veh)
            {
                try { return veh != null && veh.Exists(); } catch { return false; }
            }

            public WorldPosition VehiclePos(Vehicle veh) => ToWorld(veh.Position);

            public void LeaveVehicle(Ped ped)
            {
                try
                {
                    if (ped == null || !ped.Exists() || ped.IsDead) return;
                    Vehicle v = null;
                    try { v = ped.CurrentVehicle; } catch { }
                    if (v != null && v.Exists()) Function.Call(Hash.TASK_LEAVE_VEHICLE, ped, v, 0);
                }
                catch { }
            }

            public void DeleteVehicle(Vehicle veh)
            {
                try { if (veh != null && veh.Exists()) veh.Delete(); } catch { }
            }

            public bool IsInVehicle(Ped ped)
            {
                try { return ped != null && ped.IsInVehicle(); } catch { return false; }
            }

            public void CombatPed(Ped ped, Ped target)
            {
                try { Function.Call(Hash.TASK_COMBAT_PED, ped, target, 0, 16); } catch { }
            }

            public Ped GetPlayerPed()
            {
                try
                {
                    var me = GamePlayer.TryGetPed();
                    if (me != null && me.Exists() && !me.IsDead) return me;
                }
                catch { }
                return null;
            }

            public long CrateRestockMs() => _manager._raiderRestockMs;

            public void Notify(string text) => _manager.NotifyEvent(text);

            public void Cue(string sound, string soundSet) => _manager.CueAudio(sound, soundSet);
        }


        /// <summary>
        /// Motorized bandit squad hunting the player: common car + armed crew,
        /// drives to the player, dismounts on arrival and assaults on foot.
        /// Dissolves when wiped or outrun.
        /// </summary>
        private bool FireHunters(Ped player, WorldPosition playerPos, long nowMs)
        {
            if (_huntersEvent == null) return false;
            return _huntersEvent.Fire(player, playerPos, nowMs);
        }

        /// <summary>Shared ped release: delete + unregister from survivors.</summary>
        private static void DeleteAndUnregister(EventManager manager, Ped ped)
        {
            try
            {
                if (ped == null) return;
                int handle = ped.Handle;
                if (ped.Exists()) ped.Delete();
                Survivors.SurvivorManager survivors = null;
                try { survivors = manager._context.Services.Resolve<Survivors.SurvivorManager>(); } catch { }
                survivors?.UnregisterPed(handle);
            }
            catch { }
        }

        private sealed class HuntersWorldAdapter : Events.IHuntersWorld
        {
            private readonly EventManager _manager;

            public HuntersWorldAdapter(EventManager manager) { _manager = manager; }

            public bool HasSurvivors
            {
                get
                {
                    Survivors.SurvivorManager survivors = null;
                    try { survivors = _manager._context.Services.Resolve<Survivors.SurvivorManager>(); } catch { }
                    return survivors != null;
                }
            }

            public Events.HuntersFireTuning GetFireTuning()
            {
                var cfg = _manager._context.Configuration;
                float ringMin = Math.Max(40f, (float)cfg.GetDouble("Events", "HuntersRingMin", 150.0));
                int squadMin = Math.Max(1, cfg.GetInt("Events", "HuntersSquadMin", 3));
                return new Events.HuntersFireTuning
                {
                    RingMin = ringMin,
                    RingMax = Math.Max(ringMin + 10f, (float)cfg.GetDouble("Events", "HuntersRingMax", 400.0)),
                    SquadMin = squadMin,
                    SquadMax = Math.Max(squadMin, cfg.GetInt("Events", "HuntersSquadMax", 4)),
                    LifeMs = Math.Max(60000, cfg.GetInt("Events", "HuntersLifeMs", 600000))
                };
            }

            public Events.HuntersUpdateTuning GetUpdateTuning()
            {
                var cfg = _manager._context.Configuration;
                return new Events.HuntersUpdateTuning
                {
                    DissolveDistance = Math.Max(100f, (float)cfg.GetDouble("Events", "HuntersDissolveDistance", 500.0)),
                    ArriveRadius = Math.Max(5f, (float)cfg.GetDouble("Events", "HuntersArriveRadius", 25.0)),
                    RetaskMs = Math.Max(1000, cfg.GetInt("Events", "HuntersRetaskMs", 5000))
                };
            }

            public WorldPosition? RingPoint(WorldPosition center, float minD, float maxD)
            {
                return _manager.RingPoint(center, minD, maxD);
            }

            public WorldPosition SnapForVehicle(WorldPosition ring, float refZ)
            {
                var ground = Extinction.WorldGeometry.TryGetOpenLanding(ring.X, ring.Y, refZ);
                // Snap vehicle to nearest street so it can drive (fixes off-road spawns)
                try
                {
                    var street = GTA.World.GetNextPositionOnStreet(new Vector3(ground.X, ground.Y, ground.Z));
                    if (street != Vector3.Zero) ground = ToWorld(street);
                }
                catch { }
                return ground;
            }

            public string PickCarModel(string[] models) => models[_manager._rng.Next(models.Length)];

            public int PickHeading() => _manager._rng.Next(360);

            public Vehicle SpawnVehicle(string model, WorldPosition pos, int heading)
            {
                return _manager.SpawnVehicle(model, pos, heading);
            }

            public void MakeMission(Entity entity)
            {
                try { Function.Call(Hash.SET_ENTITY_AS_MISSION_ENTITY, entity, true, true); } catch { }
            }

            public Blip CreateVehicleBlip(Vehicle veh)
            {
                try
                {
                    var vblip = Function.Call<Blip>(Hash.ADD_BLIP_FOR_ENTITY, veh.Handle);
                    vblip.Sprite = BlipSprite.Standard;
                    vblip.Color = _manager.ParseBlipColor(_manager._hunters.BlipColor, BlipColor.Red);
                    vblip.Name = EventText.OrDefault(_manager._hunters.BlipName, "Caçadores");
                    return vblip;
                }
                catch (Exception ex) { _manager.Logger.Debug("Hunters blip failed: {0}", ex.Message); return null; }
            }

            public void DeleteBlip(Blip blip)
            {
                try { if (blip != null) blip.Delete(); } catch { }
            }

            public bool IsSeatFree(Vehicle veh, VehicleSeat seat)
            {
                try { return veh.IsSeatFree(seat); } catch { return false; }
            }

            public Ped SpawnHunter(WorldPosition pos)
            {
                Survivors.SurvivorManager survivors = null;
                try { survivors = _manager._context.Services.Resolve<Survivors.SurvivorManager>(); } catch { }
                if (survivors == null) return null;
                try { return survivors.SpawnAt(pos, Survivors.SurvivorType.Bandit, false); } catch { return null; }
            }

            public bool BoardPed(Ped ped, Vehicle veh, VehicleSeat seat)
            {
                try
                {
                    ped.SetIntoVehicle(veh, seat);
                    return true;
                }
                catch (Exception ex) { _manager.Logger.Debug("Hunters board failed: {0}", ex.Message); return false; }
            }

            public Ped GetDriver(Vehicle veh)
            {
                try { return veh.Driver; } catch { return null; }
            }

            public void DriveTo(Ped driver, Vehicle veh, WorldPosition dest, float speed)
            {
                try { driver.Task.DriveTo(veh, new Vector3(dest.X, dest.Y, dest.Z), speed, 5f, DrivingStyle.Rushed); }
                catch (Exception ex) { _manager.Logger.Debug("Hunters drive failed: {0}", ex.Message); }
            }

            public bool IsAlivePed(Ped ped)
            {
                try { return ped != null && ped.Exists() && !ped.IsDead; } catch { return false; }
            }

            public bool IsAliveVehicle(Vehicle veh)
            {
                try { return veh != null && veh.Exists() && !veh.IsDead; } catch { return false; }
            }

            public WorldPosition VehiclePos(Vehicle veh) => ToWorld(veh.Position);

            public void LeaveVehicle(Ped ped)
            {
                try
                {
                    if (ped == null || !ped.Exists() || ped.IsDead) return;
                    Vehicle v = null;
                    try { v = ped.CurrentVehicle; } catch { }
                    if (v != null && v.Exists()) Function.Call(Hash.TASK_LEAVE_VEHICLE, ped, v, 0);
                }
                catch { }
            }

            public void DeleteVehicle(Vehicle veh)
            {
                try { if (veh != null && veh.Exists()) veh.Delete(); } catch { }
            }

            public void ReleasePed(Ped ped) => DeleteAndUnregister(_manager, ped);

            public void Notify(string text) => _manager.NotifyEvent(text);

            public void Cue(string sound, string soundSet) => _manager.CueAudio(sound, soundSet);
        }

        #endregion

        private bool FireHelicopter(Ped player, WorldPosition playerPos, long nowMs)
        {
            if (_heliEvent == null) return false;
            return _heliEvent.Fire(player, playerPos, nowMs);
        }

        private sealed class HelicopterWorldAdapter : Events.IHelicopterWorld
        {
            private readonly EventManager _manager;

            public HelicopterWorldAdapter(EventManager manager) { _manager = manager; }

            public WorldPosition? RingPoint(WorldPosition center, float minD, float maxD)
            {
                return _manager.RingPoint(center, minD, maxD);
            }

            public Vehicle SpawnVehicle(string model, WorldPosition pos)
            {
                return _manager.SpawnVehicle(model, pos, 0f);
            }

            public Ped SpawnPilot(WorldPosition pos)
            {
                return _manager.SpawnPed(_manager._heliConfig.PilotModel, pos, 0f);
            }

            public void DeleteVehicle(Vehicle heli)
            {
                try { if (heli != null && heli.Exists()) heli.Delete(); } catch { }
            }

            public void MakeMission(Entity entity)
            {
                try { Function.Call(Hash.SET_ENTITY_AS_MISSION_ENTITY, entity, true, true); } catch { }
            }

            public void SeatPilot(Ped pilot, Vehicle heli)
            {
                try { pilot.SetIntoVehicle(heli, VehicleSeat.Driver); } catch { }
            }

            public void FlyToward(Vehicle heli, WorldPosition from, WorldPosition dest, float speed)
            {
                try
                {
                    var dir = new Vector3(dest.X - from.X, dest.Y - from.Y, 0f);
                    float len = dir.Length();
                    if (len > 0.01f) dir /= len;
                    heli.Velocity = dir * speed;
                }
                catch { }
            }

            public bool ExistsVehicle(Vehicle heli)
            {
                try { return heli != null && heli.Exists(); } catch { return false; }
            }

            public WorldPosition VehiclePos(Vehicle heli) => ToWorld(heli.Position);

            public void EmitNoise(NoiseType type, WorldPosition pos, float radius)
            {
                try { _manager.Noise()?.Emit(type, pos, radius); } catch { }
            }

            public Events.HeliCrashState GetCrashState(Vehicle heli)
            {
                try
                {
                    bool dead = heli.IsDead;
                    bool driveable = true;
                    float health = 1000f;
                    try { driveable = heli.IsDriveable; } catch { }
                    try { health = heli.Health; } catch { }
                    return new Events.HeliCrashState { Exists = true, Dead = dead, Driveable = driveable, Health = health };
                }
                catch { return new Events.HeliCrashState { Exists = false, Dead = false, Driveable = true, Health = 1000f }; }
            }

            public WorldPosition CrashGround(Vehicle heli, WorldPosition fallback)
            {
                try
                {
                    var p = heli.Position;
                    return Extinction.WorldGeometry.GroundClamp(p.X, p.Y, p.Z);
                }
                catch { return fallback; }
            }

            public Prop SpawnCrate(WorldPosition ground)
            {
                return _manager.SpawnCrate(ground, "ch_prop_ch_crate_01a", "prop_mil_crate_01", "ex_prop_crate_closed_bc", "prop_box_wood05a");
            }

            public void DeleteCrate(Prop crate)
            {
                try { if (crate != null && crate.Exists()) crate.Delete(); } catch { }
            }

            public string RegisterWreckSpot(WorldPosition ground, long nowMs)
            {
                var cfg = _manager._heliConfig;
                string spotName = _manager.NextSpotName("HeliWreck", nowMs);
                try
                {
                    var loot = _manager.Loot();
                    loot?.AddDynamicSpot(spotName, ground, cfg.WreckSpotRadius, cfg.WreckLootTable, cfg.WreckLifeMs, cfg.WreckRolls, oneShot: true, bonusWeapons: cfg.WreckBonusWeapons, moddedChance: cfg.ModdedChance);
                }
                catch (Exception ex) { _manager.Logger.Debug("Heli wreck spot failed: {0}", ex.Message); }
                return spotName;
            }

            public void RemoveSpot(string spotName)
            {
                try { _manager.Loot()?.RemoveSpot(spotName); } catch { }
            }

            public System.Collections.Generic.List<Ped> SpawnGuards(WorldPosition target)
            {
                var cfg = _manager._heliConfig;
                int count = HelicopterPolicy.ClampGuards(cfg.GuardCount);
                if (count <= 0) return new System.Collections.Generic.List<Ped>();
                Survivors.SurvivorManager survivors = null;
                try { survivors = _manager._context.Services.Resolve<Survivors.SurvivorManager>(); } catch { }
                if (survivors == null) return null;
                var guards = new System.Collections.Generic.List<Ped>();
                for (int i = 0; i < count; i++)
                {
                    try
                    {
                        var p = _manager.RingPoint(target, 3f, 10f) ?? target;
                        var ped = survivors.SpawnAt(p, Survivors.SurvivorType.Military, true, hostile: true, leashRadius: cfg.GuardLeashM);
                        if (ped != null) guards.Add(ped);
                    }
                    catch (Exception ex) { _manager.Logger.Debug("Heli guard failed: {0}", ex.Message); }
                }
                return guards;
            }

            public Blip AttachCrashBlip(WorldPosition target)
            {
                try
                {
                    var blip = Function.Call<Blip>(Hash.ADD_BLIP_FOR_COORD, target.X, target.Y, target.Z);
                    blip.Sprite = _manager.ParseBlipSprite(_manager._heliConfig.CrashBlipSprite, BlipSprite.Dead);
                    blip.Color = _manager.ParseBlipColor(_manager._heliConfig.CrashBlipColor, BlipColor.Red);
                    blip.ShowRoute = true;
                    try { blip.IsFlashing = true; } catch { }
                    blip.Name = EventText.OrDefault(_manager._heliConfig.CrashBlipName, "Queda de helicoptero");
                    return blip;
                }
                catch (Exception ex) { _manager.Logger.Debug("Heli crash blip failed: {0}", ex.Message); return null; }
            }

            public void DeleteBlip(Blip blip)
            {
                try { if (blip != null) blip.Delete(); } catch { }
            }

            public void ReleasePed(Ped ped) => DeleteAndUnregister(_manager, ped);

            public void Notify(string text) => _manager.NotifyEvent(text);

            public void Cue(string sound, string soundSet) => _manager.CueAudio(sound, soundSet);
        }


        private bool FireLooters(Ped player, WorldPosition playerPos, long nowMs)
        {
            if (_lootersEvent == null) return false;
            return _lootersEvent.Fire(player, playerPos, nowMs);
        }

        private sealed class LootersWorldAdapter : Events.ILootersWorld
        {
            private readonly EventManager _manager;

            public LootersWorldAdapter(EventManager manager) { _manager = manager; }

            public WorldPosition? NearestSpot(WorldPosition playerPos, float radius)
            {
                var loot = _manager.Loot();
                if (loot == null) return null;
                return loot.NearestSpotPosition(playerPos, radius);
            }

            public WorldPosition? RingPoint(WorldPosition center, float minD, float maxD)
            {
                return _manager.RingPoint(center, minD, maxD);
            }

            public Ped SpawnPed(string model, WorldPosition pos)
            {
                return _manager.SpawnPed(model, pos, 0f);
            }

            public void MakeMission(Ped ped)
            {
                try { Function.Call(Hash.SET_ENTITY_AS_MISSION_ENTITY, ped, true, true); } catch { }
            }

            public bool IsAlive(Ped ped)
            {
                try { return ped != null && ped.Exists() && !ped.IsDead; } catch { return false; }
            }

            public WorldPosition PedPos(Ped ped) => ToWorld(ped.Position);

            public void OrderCombat(Ped ped, Ped player)
            {
                try { Function.Call(Hash.TASK_COMBAT_PED, ped, player, 0, 16); } catch { }
            }

            public void OrderGo(Ped ped, WorldPosition target, float speed)
            {
                try { Function.Call(Hash.TASK_GO_STRAIGHT_TO_COORD, ped, target.X, target.Y, target.Z, speed, 10000, 0f, 0.5f); } catch { }
            }

            public void Wander(Ped ped)
            {
                try { ped.Task.WanderAround(); } catch { }
            }

            public void Release(Ped ped) => DeleteAndUnregister(_manager, ped);

            public bool StripSpot(WorldPosition target, long nowMs, float radius)
            {
                var loot = _manager.Loot();
                if (loot == null) return false;
                return loot.ForceCooldownNearest(target, nowMs, radius);
            }

            public void Notify(string text) => _manager.NotifyEvent(text);
        }

        private bool FireRescue(WorldPosition playerPos, long nowMs)
        {
            if (_rescueEvent == null) return false;
            return _rescueEvent.Fire(null, playerPos, nowMs);
        }

        private sealed class RescueWorldAdapter : Events.IRescueWorld
        {
            private readonly EventManager _manager;

            public RescueWorldAdapter(EventManager manager) { _manager = manager; }

            public bool HasServices
            {
                get
                {
                    Survivors.SurvivorManager survivors = null;
                    try { survivors = _manager._context.Services.Resolve<Survivors.SurvivorManager>(); } catch { }
                    return survivors != null && _manager.Zombies() != null;
                }
            }

            public WorldPosition? RingPoint(WorldPosition center, float minD, float maxD)
            {
                return _manager.RingPoint(center, minD, maxD);
            }

            public int Headroom
            {
                get
                {
                    var zombies = _manager.Zombies();
                    if (zombies == null) return 0;
                    return zombies.MaxGlobal - zombies.ZombieCount - zombies.QueuedSpawnCount;
                }
            }

            public Ped SpawnTarget(WorldPosition pos, long nowMs)
            {
                Survivors.SurvivorManager survivors = null;
                try { survivors = _manager._context.Services.Resolve<Survivors.SurvivorManager>(); } catch { }
                if (survivors == null) return null;
                try { return survivors.SpawnRescueTarget(pos, nowMs); } catch { return null; }
            }

            public ZombieType PickThreatType() => _manager.Zombies().PickThreatType();

            public bool QueueSpawn(ZombieType type, WorldPosition position)
            {
                return _manager.Zombies().QueueSpawn(type, position, isHordeMember: false);
            }

            public void Scream(WorldPosition position, float radius)
            {
                _manager.Noise()?.Emit(NoiseType.Scream, position, radius);
            }

            public Blip CreateBlip(WorldPosition pos)
            {
                try
                {
                    var rblip = Function.Call<Blip>(Hash.ADD_BLIP_FOR_COORD, pos.X, pos.Y, pos.Z);
                    rblip.Sprite = _manager.ParseBlipSprite(_manager._rescue.BlipSprite, BlipSprite.Standard);
                    rblip.Color = _manager.ParseBlipColor(_manager._rescue.BlipColor, BlipColor.Green);
                    rblip.ShowRoute = true;
                    try { rblip.IsShortRange = false; } catch { }
                    rblip.Name = EventText.OrDefault(_manager._rescue.BlipName, "Resgate");
                    return rblip;
                }
                catch (Exception ex) { _manager.Logger.Debug("Rescue blip failed: {0}", ex.Message); return null; }
            }

            public void DeleteBlip(Blip blip)
            {
                try { if (blip != null) blip.Delete(); } catch { }
            }

            public bool TargetAlive(Ped target)
            {
                try { return target != null && target.Exists() && !target.IsDead; } catch { return false; }
            }

            public WorldPosition TargetPos(Ped target) => ToWorld(target.Position);

            public bool HasConvertedThreat(WorldPosition around, float radius)
            {
                var zombies = _manager.Zombies();
                if (zombies == null) return false;
                try
                {
                    foreach (var ped in GTA.World.GetNearbyPeds(ToVector(around), radius))
                    {
                        try
                        {
                            if (ped != null && ped.Exists() && !ped.IsDead && zombies.IsPedConverted(ped))
                            {
                                return true;
                            }
                        }
                        catch { }
                    }
                }
                catch { }
                return false;
            }

            public void Reward(int gold, int bandages)
            {
                try
                {
                    var survival = _manager._context.Services.Resolve<Survival.SurvivalManager>();
                    if (survival != null)
                    {
                        if (gold > 0) survival.TryAddCapped("Gold", gold);
                        if (bandages > 0) survival.TryAddCapped("Bandage", bandages);
                    }
                }
                catch { }
            }

            public void AddRescueXp()
            {
                try
                {
                    var progression = _manager._context.Services.Resolve<Progression.ProgressionManager>();
                    progression?.AddRescueXp();
                }
                catch { }
            }

            public void ReleaseTarget(Ped target)
            {
                Survivors.SurvivorManager survivors = null;
                try { survivors = _manager._context.Services.Resolve<Survivors.SurvivorManager>(); } catch { }
                try
                {
                    if (target == null) return;
                    int handle = target.Handle;
                    bool follower = false;
                    try { follower = survivors != null && survivors.IsFollower(handle); } catch { }
                    if (!follower && target.Exists()) target.Delete();
                    if (!follower) survivors?.UnregisterPed(handle);
                }
                catch { }
            }

            public void Notify(string text) => _manager.NotifyEvent(text);

            public void Cue(string sound, string soundSet) => _manager.CueAudio(sound, soundSet);

            private static Vector3 ToVector(WorldPosition pos)
            {
                return new Vector3(pos.X, pos.Y, pos.Z);
            }
        }

        private void UpdateActives(Ped player, WorldPosition playerPos, long nowMs)
        {
            // Each event owns its live set; a throwing event must not block
            // the rest (mirrors the old per-active isolation).
            try { _heliEvent?.Update(player, playerPos, nowMs); }
            catch (Exception ex) { Logger.Debug("Event update failed: {0}", ex.Message); }
            try { _lootersEvent?.Update(player, playerPos, nowMs); }
            catch (Exception ex) { Logger.Debug("Event update failed: {0}", ex.Message); }
            try { _rescueEvent?.Update(player, playerPos, nowMs); }
            catch (Exception ex) { Logger.Debug("Event update failed: {0}", ex.Message); }
            try { _dropEvent?.Update(player, playerPos, nowMs); }
            catch (Exception ex) { Logger.Debug("Event update failed: {0}", ex.Message); }
            try { _raidersEvent?.Update(player, playerPos, nowMs); }
            catch (Exception ex) { Logger.Debug("Event update failed: {0}", ex.Message); }
            try { _huntersEvent?.Update(player, playerPos, nowMs); }
            catch (Exception ex) { Logger.Debug("Event update failed: {0}", ex.Message); }
            try { _convoyEvent?.Update(player, playerPos, nowMs); }
            catch (Exception ex) { Logger.Debug("Event update failed: {0}", ex.Message); }
        }

        /// <summary>Streaming budget for event models (heavy scenes stall loads).</summary>
        private const int ModelRequestMs = 5000;

        private static bool IsWaterAt(WorldPosition pos)
        {
            try
            {
                float wh = Function.Call<float>(Hash.GET_WATER_HEIGHT, pos.X, pos.Y, pos.Z);
                return wh > -1000f && wh > pos.Z - 0.5f;
            }
            catch { return false; }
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

        private static WorldPosition ToWorld(Vector3 v)
        {
            return new WorldPosition(v.X, v.Y, v.Z);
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

        public void Shutdown()
        {
            try { _lootersEvent?.Reset(); } catch { }
            try { _rescueEvent?.Reset(); } catch { }
            try { _huntersEvent?.Reset(); } catch { }
            try { _convoyEvent?.Reset(); } catch { }
            try { _heliEvent?.Reset(); } catch { }
            try { _dropEvent?.Reset(); } catch { }
            try { _raidersEvent?.Reset(); } catch { }
            try { _raidersEvent?.StopBase(); } catch { }
            try
            {
            }
            catch { }
            Logger.Debug("Event system shut down.");
        }
    }
}
