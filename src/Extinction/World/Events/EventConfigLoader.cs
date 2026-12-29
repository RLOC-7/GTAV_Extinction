using System;
using System.Collections.Generic;
using Extinction.Core;
using Extinction.Survival;
using GTA;

namespace Extinction.World.Events
{
    /// <summary>
    /// Parsed [Events], [Event.*] and [Airdrop.*] configuration for the event
    /// scheduler. Built once at init by <see cref="EventConfigLoader"/>.
    /// </summary>
    public sealed class EventConfig
    {
        public bool Enabled;
        public bool RaidersEnabled;
        public EventDirectorConfig Director;
        public OutbreakConfig Outbreak;
        public LootersConfig Looters;
        public RescueConfig Rescue;
        public RaidersConfig Raiders;
        public HuntersConfig Hunters;
        public ConvoyConfig Convoy;
        public SupplyDropConfig Drop;
        public HelicopterConfig Helicopter;
        public long RaidersRestockMs;
        public WeaponHash[] RaiderGuns;
        public WeaponHash[] ConvoyGuns;
        public IReadOnlyList<AirdropLocation> AirdropLocations;
        // Logica hostil compartilhada (Hunters/Raiders/Convoy).
        public bool HostileBlipEnabled = true;
        public int HostilePedGroupMax = HostileMotorizedPolicy.DefaultPedGroupMax;
        public string HostileRelationshipGroup = HostileMotorizedPolicy.DefaultRelationshipGroup;
    }

    /// <summary>
    /// INI parsing for the event scheduler: defaults, clamps and cross-field
    /// fixes live here, so <see cref="EventManager"/> keeps only scheduling and
    /// dispatch. No game API calls; unit-testable.
    /// </summary>
    public static class EventConfigLoader
    {
        public static EventConfig Load(Configuration cfg, Logger logger)
        {
            bool enabled = cfg.GetBool("Events", "Enabled", true);
            bool hostileBlipEnabled = cfg.GetBool("Events", "HostileBlipEnabled", true);
            int hostilePedGroupMax = HostileMotorizedPolicy.ClampPedGroupMax(
                cfg.GetInt("Events", "HostilePedGroupMax", HostileMotorizedPolicy.DefaultPedGroupMax));
            string hostileRelationshipGroup = HostileMotorizedPolicy.RelationshipGroupName(
                cfg.GetString("Events", "HostileRelationshipGroup", HostileMotorizedPolicy.DefaultRelationshipGroup));
            var airdropLocations = LoadAirdropLocations(cfg, logger);
            var director = new EventDirectorConfig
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
            var outbreak = new OutbreakConfig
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
            if (outbreak.RingMax < outbreak.RingMin) outbreak.RingMax = outbreak.RingMin + 1f;
            var lootersDefaults = new LootersConfig();
            int lootersCount = Math.Max(0, cfg.GetInt("Event.Looters", "Count", lootersDefaults.Count));
            var looters = new LootersConfig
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
            if (looters.RingMax < looters.RingMin) looters.RingMax = looters.RingMin + 1f;
            var rescueDefaults = new RescueConfig();
            int attackersMax = Math.Max(0, cfg.GetInt("Event.Rescue", "AttackersMax", rescueDefaults.AttackersMax));
            var rescue = new RescueConfig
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
            if (rescue.RingMax < rescue.RingMin) rescue.RingMax = rescue.RingMin + 1f;
            if (rescue.AttackerRingMax < rescue.AttackerRingMin) rescue.AttackerRingMax = rescue.AttackerRingMin + 1f;
            var raidersDefaults = new RaidersConfig();
            int raiderSquadMin = Math.Max(1, Math.Min(
                RaidersPolicy.MaxVehicleCrew,
                cfg.GetInt("Event.Raiders", "SquadMin", raidersDefaults.SquadMin)));
            var raiders = new RaidersConfig
            {
                Models = LootersPolicy.ParseModels(cfg.GetString("Event.Raiders", "Models", null), raidersDefaults.Models),
                Loadout = LootersPolicy.ParseModels(cfg.GetString("Event.Raiders", "Loadout", null), new string[0]),
                Ammo = Math.Max(1, cfg.GetInt("Event.Raiders", "Ammo", raidersDefaults.Ammo)),
                Garrison = Math.Max(0, cfg.GetInt("Event.Raiders", "Garrison", raidersDefaults.Garrison)),
                SquadMin = raiderSquadMin,
                SquadMax = Math.Max(raiderSquadMin, Math.Min(
                    RaidersPolicy.MaxVehicleCrew,
                    cfg.GetInt("Event.Raiders", "SquadMax", raidersDefaults.SquadMax))),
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
                NotifyArrived = cfg.GetString("Event.Raiders", "NotifyArrived", raidersDefaults.NotifyArrived),
                HostileBlipEnabled = hostileBlipEnabled,
                HostileDeleteRangeM = HostileMotorizedPolicy.ClampDeleteRangeM(
                    (float)cfg.GetDouble("Event.Raiders", "HostileDeleteRangeM", raidersDefaults.HostileDeleteRangeM)),
                HostilePedGroupMax = hostilePedGroupMax
            };
            if (string.IsNullOrWhiteSpace(raiders.Vehicle)) raiders.Vehicle = raidersDefaults.Vehicle;
            if (string.IsNullOrWhiteSpace(raiders.CrateModel)) raiders.CrateModel = raidersDefaults.CrateModel;
            if (raiders.GarrisonRingMax < raiders.GarrisonRingMin) raiders.GarrisonRingMax = raiders.GarrisonRingMin + 1f;
            if (raiders.CrateRingMax < raiders.CrateRingMin) raiders.CrateRingMax = raiders.CrateRingMin + 1f;
            var raiderGuns = ParseLoadout(raiders.Loadout, new WeaponHash[]
            {
                WeaponHash.CarbineRifleMk2,
                WeaponHash.SpecialCarbineMk2,
                WeaponHash.CombatMGMk2,
                WeaponHash.AssaultrifleMk2
            }, logger);
            var huntersDefaults = new HuntersConfig();
            var hunters = new HuntersConfig
            {
                CarModels = LootersPolicy.ParseModels(cfg.GetString("Event.Hunters", "CarModels", null), huntersDefaults.CarModels),
                Speed = Math.Max(5f, (float)cfg.GetDouble("Event.Hunters", "Speed", huntersDefaults.Speed)),
                BlipColor = cfg.GetString("Event.Hunters", "BlipColor", huntersDefaults.BlipColor),
                BlipName = cfg.GetString("Event.Hunters", "BlipName", huntersDefaults.BlipName),
                NotifyAlert = cfg.GetString("Event.Hunters", "NotifyAlert", huntersDefaults.NotifyAlert),
                NotifyArrived = cfg.GetString("Event.Hunters", "NotifyArrived", huntersDefaults.NotifyArrived),
                HostileBlipEnabled = hostileBlipEnabled,
                HostileDeleteRangeM = HostileMotorizedPolicy.ClampDeleteRangeM(
                    (float)cfg.GetDouble("Event.Hunters", "HostileDeleteRangeM", huntersDefaults.HostileDeleteRangeM)),
                HostilePedGroupMax = hostilePedGroupMax
            };
            var convoyDefaults = new ConvoyConfig();
            var convoy = new ConvoyConfig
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
                NotifyEscaped = cfg.GetString("Event.Convoy", "NotifyEscaped", convoyDefaults.NotifyEscaped),
                HostileBlipEnabled = hostileBlipEnabled,
                HostileDeleteRangeM = HostileMotorizedPolicy.ClampDeleteRangeM(
                    (float)cfg.GetDouble("Event.Convoy", "HostileDeleteRangeM", convoyDefaults.HostileDeleteRangeM)),
                HostilePedGroupMax = hostilePedGroupMax
            };
            if (string.IsNullOrWhiteSpace(convoy.CrewModel)) convoy.CrewModel = convoyDefaults.CrewModel;
            var convoyGuns = ParseLoadout(convoy.Loadout, new WeaponHash[]
            {
                WeaponHash.CarbineRifle,
                WeaponHash.CombatMG,
                WeaponHash.AssaultRifle
            }, logger);
            var drop = new SupplyDropConfig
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
                ModdedChance = WeaponModPolicy.ClampChance(cfg.GetDouble("Events", "DropModdedChance", 0.35)),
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
            if (string.IsNullOrWhiteSpace(drop.JeepModel)) drop.JeepModel = "MESA3";
            if (drop.RingMax < drop.RingMin) drop.RingMax = drop.RingMin + 10f;
            if (drop.LocateMaxM < drop.LocateMinM) drop.LocateMaxM = drop.LocateMinM;
            if (drop.HostileMax < drop.HostileMin) drop.HostileMax = drop.HostileMin;
            if (drop.DropWeaponMax < drop.DropWeaponMin) drop.DropWeaponMax = drop.DropWeaponMin;
            var dropDefaults = new SupplyDropConfig();
            drop.BlipColorName = cfg.GetString("Event.SupplyDrop", "BlipColor", dropDefaults.BlipColorName);
            drop.CrateBlipSprite = cfg.GetString("Event.SupplyDrop", "CrateBlipSprite", dropDefaults.CrateBlipSprite);
            drop.NotifyPlaced = cfg.GetString("Event.SupplyDrop", "NotifyPlaced", dropDefaults.NotifyPlaced);
            drop.NotifyNoSite = cfg.GetString("Event.SupplyDrop", "NotifyNoSite", dropDefaults.NotifyNoSite);
            drop.NotifyFailed = cfg.GetString("Event.SupplyDrop", "NotifyFailed", dropDefaults.NotifyFailed);
            drop.NotifyLaunched = cfg.GetString("Event.SupplyDrop", "NotifyLaunched", dropDefaults.NotifyLaunched);
            drop.NotifyLanded = cfg.GetString("Event.SupplyDrop", "NotifyLanded", dropDefaults.NotifyLanded);
            drop.NotifyEmptied = cfg.GetString("Event.SupplyDrop", "NotifyEmptied", dropDefaults.NotifyEmptied);
            drop.NotifyExpiring = cfg.GetString("Event.SupplyDrop", "NotifyExpiring", dropDefaults.NotifyExpiring);
            drop.NotifyHostileZone = cfg.GetString("Event.SupplyDrop", "NotifyHostileZone", dropDefaults.NotifyHostileZone);
            drop.NotifyHostiles = cfg.GetString("Event.SupplyDrop", "NotifyHostiles", dropDefaults.NotifyHostiles);
            drop.NotifyAnnounced = cfg.GetString("Event.SupplyDrop", "NotifyAnnounced", dropDefaults.NotifyAnnounced);
            drop.NotifyExpired = cfg.GetString("Event.SupplyDrop", "NotifyExpired", dropDefaults.NotifyExpired);
            var heli = new HelicopterConfig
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
                ModdedChance = WeaponModPolicy.ClampChance(cfg.GetDouble("Events", "HeliModdedChance", 0.35))
            };
            if (string.IsNullOrWhiteSpace(heli.WreckLootTable)) heli.WreckLootTable = "Military";
            if (heli.RingMax < heli.RingMin) heli.RingMax = heli.RingMin + 50f;
            var heliDefaults = new HelicopterConfig();
            heli.Model = cfg.GetString("Event.Helicopter", "Model", heliDefaults.Model);
            heli.PilotModel = cfg.GetString("Event.Helicopter", "PilotModel", heliDefaults.PilotModel);
            heli.CrashNoiseRadius = Math.Max(0f, (float)cfg.GetDouble("Event.Helicopter", "CrashNoiseRadius", heliDefaults.CrashNoiseRadius));
            heli.CrashBlipSprite = cfg.GetString("Event.Helicopter", "CrashBlipSprite", heliDefaults.CrashBlipSprite);
            heli.CrashBlipColor = cfg.GetString("Event.Helicopter", "CrashBlipColor", heliDefaults.CrashBlipColor);
            heli.CrashBlipName = cfg.GetString("Event.Helicopter", "CrashBlipName", heliDefaults.CrashBlipName);
            heli.NotifyRecon = cfg.GetString("Event.Helicopter", "NotifyRecon", heliDefaults.NotifyRecon);
            heli.NotifyCrash = cfg.GetString("Event.Helicopter", "NotifyCrash", heliDefaults.NotifyCrash);
            if (string.IsNullOrWhiteSpace(heli.Model)) heli.Model = heliDefaults.Model;
            if (string.IsNullOrWhiteSpace(heli.PilotModel)) heli.PilotModel = heliDefaults.PilotModel;
            long raiderRestockMs = Math.Max(60000, cfg.GetInt("Events", "RaidersRestockMs", 1800000));

            return new EventConfig
            {
                Enabled = enabled,
                RaidersEnabled = cfg.GetBool("Events", "RaidersEnabled", true),
                Director = director,
                Outbreak = outbreak,
                Looters = looters,
                Rescue = rescue,
                Raiders = raiders,
                Hunters = hunters,
                Convoy = convoy,
                Drop = drop,
                Helicopter = heli,
                RaidersRestockMs = raiderRestockMs,
                RaiderGuns = raiderGuns,
                ConvoyGuns = convoyGuns,
                AirdropLocations = airdropLocations,
                HostileBlipEnabled = hostileBlipEnabled,
                HostilePedGroupMax = hostilePedGroupMax,
                HostileRelationshipGroup = hostileRelationshipGroup
            };
        }

        /// <summary>
        /// Fixed airdrop points from [Airdrop.*] (Pos/Center, Heading,
        /// DropRadius, AircraftHeading). Invalid entries are skipped with a
        /// warning; an empty list keeps the legacy ring.
        /// </summary>
        public static List<AirdropLocation> LoadAirdropLocations(Configuration cfg, Logger logger)
        {
            var locations = new List<AirdropLocation>();
            try
            {
                foreach (var section in cfg.GetSectionNames())
                {
                    if (!section.StartsWith("Airdrop.", StringComparison.OrdinalIgnoreCase)) continue;
                    var name = section.Substring(8).Trim();
                    if (string.IsNullOrEmpty(name)) continue;
                    var raw = cfg.GetString(section, "Pos", cfg.GetString(section, "Center", null));
                    if (!Zones.ZonePolicy.TryParseCenter(raw ?? string.Empty, out var pos))
                    {
                        logger.Warning("Airdrop {0}: invalid Pos '{1}' skipped.", name, raw);
                        continue;
                    }
                    float heading = Math.Max(0f, (float)cfg.GetDouble(section, "Heading", 0.0));
                    float dropRadius = Math.Max(10f, (float)cfg.GetDouble(section, "DropRadius", 50.0));
                    float airHeading = (float)cfg.GetDouble(section, "AircraftHeading", heading);
                    locations.Add(new AirdropLocation
                    {
                        Name = name,
                        Position = pos,
                        Heading = heading,
                        DropRadius = dropRadius,
                        AircraftHeading = airHeading
                    });
                }
                logger.Info("Airdrop locations loaded ({0} fixed).", locations.Count);
            }
            catch (Exception ex) { logger.Debug("Airdrop locations failed: {0}", ex.Message); }
            return locations;
        }

        /// <summary>
        /// Resolves a configured weapon-name list to hashes. Unknown names are
        /// skipped with a debug line; an empty resolution keeps the legacy set
        /// so a typo never disarms an event.
        /// </summary>
        public static WeaponHash[] ParseLoadout(string[] configured, WeaponHash[] legacy, Logger logger)
        {
            if (configured != null && configured.Length > 0)
            {
                var guns = new List<WeaponHash>();
                foreach (var name in configured)
                {
                    try
                    {
                        if (string.IsNullOrWhiteSpace(name)) continue;
                        if (Enum.TryParse<WeaponHash>(WeaponNames.Normalize(name.Trim()), true, out var hash))
                        {
                            guns.Add(hash);
                            continue;
                        }
                        if (uint.TryParse(name.Trim(), out var raw)) { guns.Add((WeaponHash)raw); continue; }
                    }
                    catch { }
                    logger.Debug("Event loadout '{0}' unknown; skipped.", name);
                }
                if (guns.Count > 0) return guns.ToArray();
                logger.Warning("Event loadout has no valid weapon; keeping legacy set.");
            }
            return legacy;
        }
    }
}