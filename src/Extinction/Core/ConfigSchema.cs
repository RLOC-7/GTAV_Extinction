using System;
using System.Collections.Generic;
using System.Globalization;

namespace Extinction.Core
{
    /// <summary>Declared value shape of a config key.</summary>
    public enum ConfigValueKind
    {
        /// <summary>Free text (model lists, labels, notify templates, keys).</summary>
        Text,
        /// <summary>Bool in Configuration.GetBool syntax.</summary>
        Bool,
        /// <summary>Invariant-culture number (int or double formats).</summary>
        Number
    }

    /// <summary>What the audit found wrong with a key.</summary>
    public enum ConfigIssueKind
    {
        /// <summary>Section matches no exact or patterned rule.</summary>
        UnknownSection,
        /// <summary>Key is not declared for its section (likely typo).</summary>
        UnknownKey,
        /// <summary>Value does not parse as the declared kind.</summary>
        Unparseable,
        /// <summary>Number outside the declared range.</summary>
        OutOfRange
    }

    /// <summary>One audit finding.</summary>
    public sealed class ConfigIssue
    {
        public ConfigIssue(ConfigIssueKind kind, string section, string key, string message)
        {
            Kind = kind;
            Section = section;
            Key = key;
            Message = message;
        }

        public ConfigIssueKind Kind { get; }
        public string Section { get; }
        public string Key { get; }
        public string Message { get; }

        public override string ToString()
        {
            if (string.IsNullOrEmpty(Key)) return "[" + Section + "]: " + Message;
            return "[" + Section + "] " + Key + ": " + Message;
        }
    }

    /// <summary>
    /// Declared shape of extinction.ini. Fixed sections list every key;
    /// patterned sections ("Zone.*") validate any matching section;
    /// free-form data (loot table weights, trader stock, recipe ingredients)
    /// is exempt via AllowExtraKeys. Ranges only reject nonsense (negative
    /// cooldowns, chances &gt; 1) — balance stays a design choice.
    /// </summary>
    public static class ConfigSchema
    {
        private sealed class Entry
        {
            public string Key;
            public ConfigValueKind Kind;
            public double Min;
            public double Max;
            public bool HasRange;
            public string[] Allowed;
        }

        private sealed class Section
        {
            public string Pattern;
            public bool IsPrefix;
            public bool AllowExtra;
            public readonly Dictionary<string, Entry> Keys =
                new Dictionary<string, Entry>(StringComparer.OrdinalIgnoreCase);
        }

        private static readonly List<Section> Sections = new List<Section>();

        static ConfigSchema()
        {
            Build();
        }

        private static Section Add(string pattern, bool allowExtra = false)
        {
            var section = new Section();
            section.Pattern = pattern;
            section.IsPrefix = pattern.EndsWith(".*", StringComparison.Ordinal);
            if (section.IsPrefix) section.Pattern = pattern.Substring(0, pattern.Length - 2);
            section.AllowExtra = allowExtra;
            Sections.Add(section);
            return section;
        }

        private static Section Last() => Sections[Sections.Count - 1];

        private static void Text(string key, params string[] allowed)
        {
            var entry = new Entry { Key = key, Kind = ConfigValueKind.Text };
            if (allowed != null && allowed.Length > 0) entry.Allowed = allowed;
            Last().Keys[key] = entry;
        }

        private static void Flag(string key)
        {
            Last().Keys[key] = new Entry { Key = key, Kind = ConfigValueKind.Bool };
        }

        private static void Num(string key, double min = 0.0, double max = double.MaxValue)
        {
            Last().Keys[key] = new Entry { Key = key, Kind = ConfigValueKind.Number, Min = min, Max = max, HasRange = true };
        }

        private static void Chance(string key)
        {
            Num(key, 0.0, 1.0);
        }

        private static void Ms(string key)
        {
            Num(key, 0.0, 86400000.0);
        }

        private static void Dist(string key)
        {
            Num(key, 0.0, 100000.0);
        }

        private static void Build()
        {
            Add("General");
            Flag("Debug"); Text("LogLevel", "Trace", "Debug", "Info", "Warning", "Error", "Fatal");
            Flag("LogToFile"); Text("Version");

            Add("Loop");
            Ms("SlowMs"); Ms("RegularMs"); Ms("InfrequentMs");
            Ms("SlowTickIntervalMs"); Ms("SlowTick2IntervalMs"); Ms("RegularTickIntervalMs");

            Add("Debug");
            Flag("DrawOverlay"); Text("MenuKey"); Text("SystemKey");

            Add("Zombie");
            ZombieKeys();
            Ms("AudioGlobalCooldownMs");

            Add("Type.*");
            ZombieKeys();
            Text("PedModels"); Chance("Chance"); Dist("ScreamRadius"); Ms("ScreamCooldownMs");
            Flag("PlayAudio"); Chance("JumpAttackChance"); Num("NightTackleMult", 0.0, 100.0);
            Text("ScreamSpeech"); Text("ScreamSpeechParam");

            Add("Spawn");
            Ms("SpawnIntervalMs"); Dist("MinSpawnDistance"); Dist("MaxSpawnDistance");
            Dist("ProximityMinSpawnDistanceM");
            Chance("AmbientModelChance");

            Add("DistantTraffic");
            Flag("Enabled"); Num("Count", 0.0, 100.0); Dist("RingMin"); Dist("RingMax");
            Dist("DespawnDistance"); Ms("SpawnIntervalMs"); Text("Models");

            Add("Population");
            Flag("AmbientSpawnEnabled"); Flag("AmbientWithInfection"); Flag("ProximityBoostEnabled");
            Num("MaxGlobal", 1.0, 10000.0);
            Num("MaxLocal", 0.0, 10000.0); Dist("LocalCheckRadius");
            Num("ProximityMinZombies", 0.0, 1000.0); Dist("ProximityRadiusM");

            Add("Despawn");
            Ms("DeadDespawnDelayMs"); Dist("CullDistance"); Ms("CorpseLootGraceMs");
            Ms("CorpseLootCapMs"); Dist("CorpseCullDistance"); Ms("SeenGraceMs"); Ms("ExHordeGraceMs"); Ms("ImportantDespawnTimeoutMs");

            Add("Revive");
            Flag("Enabled"); Chance("GetUpChance"); Ms("GetUpDelayMs");
            Num("MaxRevives", 0.0, 100.0); Dist("PauseRadiusM");

            Add("Noise");
            Flag("Enabled"); Dist("GunshotRadius"); Ms("GunshotCooldownMs"); Dist("SilencerRadius");
            Dist("FootstepRadius"); Ms("FootstepCooldownMs"); Dist("VehicleRadius"); Ms("VehicleCooldownMs");
            Dist("VehicleIdleRadius"); Ms("VehicleIdleCooldownMs"); Dist("VehicleAccelRadius"); Ms("VehicleAccelCooldownMs");
            Dist("VehicleSpeedRadius"); Ms("VehicleSpeedCooldownMs"); Dist("VehicleHonkRadius"); Ms("VehicleHonkCooldownMs");
            Dist("VehicleCrashRadius"); Ms("VehicleCrashCooldownMs");
            Dist("HearingDistance"); Ms("EventLifetimeMs"); Dist("FlareRadius"); Ms("FlareLifetimeMs");
            Ms("FlareRefreshMs"); Dist("FlareThrowDistance");

            Add("Horde");
            Num("MaxActive", 0.0, 100.0); Num("MinMembers", 0.0, 1000.0); Num("MaxMembers", 0.0, 1000.0);
            Num("SpawnBatchSize", 1.0, 100.0); Dist("SpawnRingMin"); Dist("SpawnRingMax"); Dist("Radius");
            Num("MigrationSpeed", 0.0, 100.0); Dist("MigrationRange"); Dist("DispersalProximity");
            Dist("ScatterRadius"); Dist("MaxHordePlayerDistance"); Ms("DispersalGraceMs");

            Add("Director");
            Num("SunriseHour", 0.0, 23.0); Num("SunsetHour", 0.0, 23.0);
            Num("PopulationDay", 0.0, 10000.0); Num("PopulationNight", 0.0, 10000.0);
            Chance("DayHordeChance"); Chance("NightHordeChance");

            Add("Infection");
            Flag("Enabled"); Dist("Radius"); Ms("IntervalMs"); Chance("ChancePerCandidate");
            Num("NightConvertMult", 0.0, 100.0); Num("MaxConvertsPerTick", 1.0, 1000.0);
            Dist("MinSpawnDistance"); Chance("MaxConvertFraction");
            Flag("SeedEnabled"); Ms("SeedIntervalMs"); Num("SeedBatchSize", 1.0, 1000.0);
            Num("SeedBatchSizeLowPopulation", 1.0, 1000.0); Ms("SeedIntervalLowPopulationMs");
            Dist("SeedProximityRadiusM"); Num("SeedProximityMinZombies", 0.0, 1000.0);
            Num("PedDensityMultiplier", 0.0, 100.0);
            Flag("TotalInfection"); Flag("DeleteTrafficVehicles"); Flag("ClearCops");
            Num("WantedLevel", 0.0, 5.0); Dist("CleanupRadius"); Ms("CleanupIntervalMs");
            Flag("KillTrafficScripts"); Text("TrafficScripts"); Flag("TrainsAsWrecks"); Flag("AircraftCleanup");
            Flag("BiteTurnEnabled"); Chance("BiteTurnThreshold");
            Num("MaxVisibleSweeps", 1.0, 100.0);
            Dist("MaxSpeedRadiusBonus"); Dist("SpeedThresholdMps");
            Num("MaxCandidatesPerTick", 1.0, 1000.0);

            Add("DeadWorld");
            Flag("Enabled");
            Dist("GlobalCleanupRadiusM");
            Flag("DeleteOnScreenVehicles");
            Flag("DisableAbandonedVehicles");
            Flag("DisableDistantTraffic");
            Flag("DisableAnimalSpawner");
            Flag("RemoveShockingEvents");

            Add("Survival");
            Flag("Enabled");
            Num("HungerDrainPerSec", 0.0, 100.0); Num("ThirstDrainPerSec", 0.0, 100.0);
            Num("FatigueGainPerSecSprinting", 0.0, 100.0); Num("SymptomaticFatigueMultiplier", 0.0, 100.0);
            Num("FatigueRecoveryPerSecIdle", 0.0, 100.0); Num("FatigueRecoveryPerSecWalking", 0.0, 100.0);
            Num("FatigueRecoveryPerSecRunning", 0.0, 100.0);
            Num("StarvationDamagePerSec", 0.0, 1000.0); Num("DehydrationDamagePerSec", 0.0, 1000.0);
            Num("ExhaustionDamagePerSec", 0.0, 1000.0); Num("ExhaustionThreshold", 0.0, 100.0);
            Num("InitialHunger", 0.0, 100.0); Num("InitialThirst", 0.0, 100.0); Num("InitialFatigue", 0.0, 100.0);
            Text("FatigueMode", "Native", "Custom"); Num("StaminaRegenBoost", 0.0, 1000.0);
            Flag("SprintLockedWhenExhausted");
            Chance("BleedChance"); Num("BleedDamagePerSec", 0.0, 1000.0); Ms("BleedDurationMs");
            Num("BleedMaxStacks", 1.0, 100.0);
            Num("LowBloodHealthThreshold", 0.0, 100.0); Num("LowBloodDamagePerSec", 0.0, 1000.0);
            Num("LowBloodSprintThreshold", 0.0, 100.0);
            Num("IronTickPercent", 0.0, 100.0); Ms("IronTickMs"); Ms("IronDurationMs");
            Chance("InfectionChance"); Chance("ImmunityChance");
            Ms("ExposedMs"); Ms("IncubatingMs"); Ms("SymptomaticMs");
            Num("SymptomaticDamagePerSec", 0.0, 1000.0); Num("CriticalDamagePerSec", 0.0, 1000.0);
            Flag("CriticalBlocksSprint");
            Num("InitialBandages", 0.0, 100.0); Num("InitialAntibiotics", 0.0, 100.0);
            Num("MorphineHealPercent", 0.0, 100.0); Flag("RespawnRandom");
            Ms("DeathRespawnCooldownMs"); Flag("BackpackVisualEnabled"); Text("BackpackVisualProp");
            Num("BackpackParachuteTint", -1.0, 13.0);
            Num("BackpackVisualComponent", -1.0, 11.0);
            Num("BackpackVisualDrawable", -1.0, 500.0); Num("BackpackVisualTexture", 0.0, 50.0);
            Flag("BackpackVisualAutoDetect");
            Flag("VestVisualEnabled");
            Num("VestVisualComponent", -1.0, 11.0);
            Num("VestVisualDrawable", -1.0, 500.0); Num("VestVisualTexture", 0.0, 50.0);
            Flag("VestVisualAutoDetect");
            Num("BackpackOffsetX", -2.0, 2.0); Num("BackpackOffsetY", -2.0, 2.0); Num("BackpackOffsetZ", -2.0, 2.0);
            Num("BackpackRotX", -360.0, 360.0); Num("BackpackRotY", -360.0, 360.0); Num("BackpackRotZ", -360.0, 360.0);

            Add("FreemodePlayer");
            Flag("Enabled"); Text("MaleModel"); Text("FemaleModel"); Text("PreferredGender", "Male", "Female", "None");
            Flag("PreserveInventory"); Flag("PreserveHealth"); Ms("SpawnDelayMs");
            Flag("AutoRestoreAppearance"); Num("DeathPenaltyXpPercent", 0.0, 100.0); Flag("DeathClearInventoryOnNewLife");

            Add("SafeArea");
            Num("HealPerSec", 0.0, 1000.0); Ms("CombatGraceMs"); Dist("TentRadius");

            Add("Hud");
            Flag("Enabled"); Num("Scale", 0.1, 10.0); Num("Opacity", 0.0, 255.0); Flag("ShowValues");
            Num("OffsetX", -10000.0, 10000.0); Num("OffsetY", -10000.0, 10000.0);
            Flag("Icons"); Num("IconScale", 0.1, 10.0);
            Text("Layout", "IconOnlyRight", "HorizontalCenter", "VerticalLeft");
            Text("IconMode", "Percent", "DayZ", "None"); Flag("HideVanillaBars"); Flag("FuelBar");

            Add("Notify");
            Flag("Enabled"); Ms("DurationMs"); Num("Max", 1.0, 100.0);

            Add("Gps");
            Flag("Enabled"); Num("Scale", 0.1, 10.0); Num("Opacity", 0.0, 255.0);
            Num("OffsetX", -10000.0, 10000.0); Num("OffsetY", -10000.0, 10000.0);
            Flag("ShowZone"); Flag("ShowThreat"); Flag("ShowHeading"); Num("Decimals", 0.0, 10.0);

            Add("Audio"); Flag("Enabled");
            Add("Anims"); Flag("Enabled");

            Add("Menu");
            Num("AccentR", 0.0, 255.0); Num("AccentG", 0.0, 255.0); Num("AccentB", 0.0, 255.0);
            Num("BgOpacity", 0.0, 255.0); Num("SlotOpacity", 0.0, 255.0); Num("Scale", 0.1, 10.0);

            Add("Survivors");
            Flag("Enabled"); Flag("StreetRecruitmentEnabled"); Num("MaxSurvivors", 0.0, 1000.0); Num("MaxFollowers", 0.0, 1000.0);
            Ms("SpawnIntervalMs"); Dist("SpawnRingMin"); Dist("SpawnRingMax");
            Dist("OrderRadius"); Dist("FollowerVehicleRadius");
            Chance("PatrolChance"); Dist("PatrolRadius");
            Num("PatrolGroupMin", 0.0, 100.0); Num("PatrolGroupMax", 0.0, 100.0);

            Add("SurvivorEvents");
            Flag("Enabled"); Ms("IntervalSeconds"); Chance("SpawnChance");
            Ms("MerryweatherTimeoutSeconds");
            Flag("AllowFriendly"); Flag("AllowHostile"); Flag("AllowMerryweather");

            Add("Survivor.*");
            Text("Models"); Chance("Chance"); Text("Faction", "Friendly", "Neutral", "Hostile");
            Text("Weapon"); Num("MaxHealth", 1.0, 100000.0);

            Add("HostileLoadout");
            Text("Weapons"); Num("AmmoMin", 0.0, 100000.0); Num("AmmoMax", 0.0, 100000.0);

            Add("Loot");
            Dist("PromptRadius"); Ms("ScanMs"); Ms("SpotCooldownMs"); Ms("RepairMs");
            Flag("WeaponCrateEnabled");
            Num("DefaultAmmo", 0.0, 100000.0); Num("MaxPerItem", 1.0, 100000.0);
            Text("LootKey"); Text("InventoryKey"); Text("InventoryCloseKey");
            Num("GridCols", 1.0, 100.0); Num("GridRows", 1.0, 100.0);
            Text("ShelfModels"); Dist("ShelfScanRadius"); Dist("ShelfInteractRadius");
            Ms("ShelfScanMs"); Chance("ShelfFoodChance"); Text("ShelfFoodItem"); Text("ShelfWaterItem");

            Add("Shelter");
            Dist("SleepEnemyRadius"); Num("SleepHours", 0.0, 24.0); Flag("SleepWarnBlip");

            Add("ShelterHud");
            Num("GridCols", 1.0, 8.0); Num("GridRows", 1.0, 6.0);
            Num("SlotWidth", 60.0, 200.0); Num("SlotHeight", 80.0, 220.0);
            Num("SlotGapX", 0.0, 30.0); Num("SlotGapY", 0.0, 30.0);
            Num("SlotStartY", 40.0, 200.0);
            Num("PanelWidth", 300.0, 900.0); Num("PanelGap", 0.0, 60.0);
            Num("DragThreshold", 1.0, 40.0); Num("DoubleClickMs", 100.0, 1000.0);
            Num("OverlayAlpha", 128.0, 255.0); Num("StorageRadius", 1.0, 10.0);

            Add("RotaVHud");
            Flag("Enabled");
            Num("GapAboveMinimapPx", 0.0, 1000.0);

            Add("RotaVGps");
            Flag("Enabled"); Flag("ShowCityName"); Flag("ShowZoneName"); Flag("ShowStreetName");
            Flag("ShowCompass"); Flag("ShowCoordinates"); Flag("ShowWaypoint");

            Add("RotaVFuel");
            Flag("Enabled"); Flag("SegmentedFuelBar"); Flag("ShowPercentage");
            Flag("ShowRange"); Flag("ShowWarningText"); Flag("ShowVehicleLabel");
            Flag("ShowSpeed"); Flag("ShowGear"); Flag("UseMph");
            Text("Style", "bar", "compact");
            Num("LowThreshold", 0.0, 100.0); Num("CriticalThreshold", 0.0, 100.0);

            Add("Progression");
            Flag("Enabled"); Num("XpBase", 1.0, 1000000.0); Num("XpExponent", 0.0, 10.0);
            Num("SkillMax", 1.0, 1000.0); Num("SkillStep", 0.0, 1.0);
            Num("DifficultyScale", 0.0, 10.0); Num("DifficultyCap", 0.0, 10.0);
            Num("XpWalker", 0.0, 1000000.0); Num("XpRunner", 0.0, 1000000.0);
            Num("XpBrute", 0.0, 1000000.0); Num("XpSoldier", 0.0, 1000000.0);
            Num("XpScreamer", 0.0, 1000000.0); Num("XpLoot", 0.0, 1000000.0);
            Num("XpCraft", 0.0, 1000000.0); Num("XpDiscovery", 0.0, 1000000.0);
            Num("XpRescue", 0.0, 1000000.0); Num("XpSurvivalPerMin", 0.0, 1000000.0);

            Add("Fuel");
            Flag("Enabled"); Text("FuelKey"); Num("TankCapacity", 1.0, 1000000.0);
            Num("DrainIdlePerSec", 0.0, 1000.0); Num("DrainPerMps", 0.0, 1000.0);
            Num("MultCar", 0.0, 100.0); Num("MultMoto", 0.0, 100.0); Num("MultTruck", 0.0, 100.0);
            Num("MultOffroad", 0.0, 100.0); Num("MultHeli", 0.0, 100.0); Num("MultPlane", 0.0, 100.0);
            Num("MultBoat", 0.0, 100.0); Num("LowWarnPct", 0.0, 100.0);
            Num("JerryCanLiters", 0.0, 1000000.0); Num("SiphonUnits", 0.0, 1000000.0);
            Chance("UnlockChance"); Dist("AlarmNoiseRadius");

            Add("Abandoned");
            Flag("Enabled"); Num("Count", 0.0, 1000.0); Dist("RingMin"); Dist("RingMax");
            Dist("DespawnDistance"); Ms("SpawnIntervalMs"); Dist("SpotSpawnDistance");
            Chance("WreckedChance");

            Add("Abandoned.*");
            Text("Kind", "Land", "Air", "Water"); Text("Models"); Chance("Chance");
            Num("MaxActive", 0.0, 1000.0); Num("FuelMin", 0.0, 100.0); Num("FuelMax", 0.0, 100.0);
            Chance("LockedChance"); Chance("AlarmChance");

            Add("Hunt");
            Flag("Enabled"); Dist("DespawnDistance"); Ms("RespawnMs");

            Add("HuntSpot.*");
            Text("Pos"); Dist("Radius"); Text("Models"); Num("Count", 0.0, 1000.0);

            Add("Helipad.*");
            Text("Pos"); Num("Heading", -360.0, 360.0); Dist("Radius"); Text("Models");

            Add("Airdrop.*");
            Text("Pos"); Num("Heading", -360.0, 360.0); Dist("DropRadius"); Num("AircraftHeading", -360.0, 360.0);

            Add("Marina.*");
            Text("Pos"); Num("Heading", -360.0, 360.0); Dist("Radius"); Text("Models");

            Add("Events");
            EventsKeys();

            Add("Event.SupplyDrop");
            Text("BlipColor"); Text("CrateBlipSprite");
            Text("NotifyPlaced"); Text("NotifyNoSite"); Text("NotifyFailed"); Text("NotifyLaunched");
            Text("NotifyLanded"); Text("NotifyEmptied"); Text("NotifyExpiring"); Text("NotifyHostileZone");
            Text("NotifyHostiles"); Text("NotifyAnnounced"); Text("NotifyExpired");

            Add("Event.Helicopter");
            Text("Model"); Text("PilotModel"); Dist("CrashNoiseRadius");
            Text("CrashBlipSprite"); Text("CrashBlipColor"); Text("CrashBlipName");
            Text("NotifyRecon"); Text("NotifyCrash");

            Add("Event.Outbreak");
            Num("CountMin", 0.0, 10000.0); Num("CountMax", 0.0, 10000.0);
            Dist("RingMin"); Dist("RingMax"); Dist("ClusterRadius"); Dist("ScreamRadius");
            Num("NightCountMult", 0.0, 100.0); Text("NotifyAlert");

            Add("Event.Looters");
            Text("Models"); Num("Count", 0.0, 1000.0); Dist("SpotSearchRadius");
            Dist("RingMin"); Dist("RingMax"); Dist("AggroM"); Dist("ArriveM"); Dist("StripRadiusM");
            Ms("LifeMs"); Num("WalkSpeed", 0.0, 100.0); Text("NotifyAlert"); Text("NotifyStrip");

            Add("Event.Rescue");
            Dist("RingMin"); Dist("RingMax"); Num("AttackersMax", 0.0, 1000.0);
            Dist("AttackerRingMin"); Dist("AttackerRingMax"); Dist("ScreamRadius"); Ms("LifeMs");
            Dist("ThreatScanM"); Dist("RescueRadiusM");
            Num("RewardGold", 0.0, 1000000.0); Num("RewardBandage", 0.0, 1000000.0);
            Text("BlipSprite"); Text("BlipColor"); Text("BlipName");
            Text("NotifyAlert"); Text("NotifyLost"); Text("NotifySaved");

            Add("Event.Raiders");
            Text("Models"); Text("Loadout"); Num("Ammo", 0.0, 1000000.0);
            Num("Garrison", 0.0, 1000.0); Num("SquadMin", 1.0, 4.0); Num("SquadMax", 1.0, 4.0);
            Text("Vehicle"); Dist("GarrisonRingMin"); Dist("GarrisonRingMax");
            Dist("CrateRingMin"); Dist("CrateRingMax"); Text("CrateModel"); Text("CrateTables");
            Dist("CrateSpotRadius"); Dist("CrateMaxSlopeDz"); Num("CrateSettleTries", 0.0, 1000.0);
            Ms("RaidLifeMs"); Num("RaidSpeed", 0.0, 1000.0); Dist("ArriveM"); Ms("RetaskMs");
            Ms("BaseCheckMs"); Dist("GarrisonRespawnM");
            Text("BlipColor"); Text("BlipName"); Text("BaseBlipName");
            Text("NotifyRaid"); Text("NotifyBaseRaid"); Text("NotifyArrived"); Dist("HostileDeleteRangeM");

            Add("Event.Hunters");
            Text("CarModels"); Num("Speed", 0.0, 1000.0);
            Text("BlipColor"); Text("BlipName"); Text("NotifyAlert"); Text("NotifyArrived"); Dist("HostileDeleteRangeM");

            Add("Event.Convoy");
            Text("Models"); Text("CrewModel"); Num("CrewPerVehicle", 0.0, 100.0);
            Num("Speed", 0.0, 1000.0); Dist("FormationSpacing"); Text("Loadout");
            Num("Ammo", 0.0, 1000000.0); Text("Routes"); Ms("CombatRetaskMs"); Dist("CargoBlastNoiseRadius");
            Text("BlipColor"); Text("BlipName");
            Text("NotifySighted"); Text("NotifyAlert"); Text("NotifyCargo"); Text("NotifyEscaped");
            Dist("HostileDeleteRangeM");

            Add("Shops");
            Flag("Enabled"); Num("ShopZombies", 0.0, 1000.0); Chance("ShopLockpickChance"); Ms("ShopRestockMs");

            Add("Shop.*");
            Text("Type"); Text("Label"); Text("Pos");
            Text("DoorModel"); Text("DoorPos"); Text("DoorModel2"); Text("DoorPos2");

            Add("Zone.*");
            Text("Center"); Dist("Radius"); Text("Threat", "Safe", "Low", "Medium", "High", "Extreme");
            Num("ZombieDensity", 0.0, 100.0); Num("LootMultiplier", 0.0, 100.0);
            Num("HordeChance", 0.0, 1.0); Chance("SurvivorChance");

            Add("NoSpawn.*");
            Text("Center"); Dist("Radius");

            Add("LootSpot.*");
            Text("Pos"); Dist("Radius"); Text("Table"); Ms("CooldownMs");

            Add("ShelfSpot.*");
            Text("Pos"); Dist("Radius"); Text("Table"); Ms("CooldownMs");

            Add("Loot.Corpse", true); Add("Loot.Vehicle", true); Add("Loot.Store", true);
            Add("Loot.Hospital", true); Add("Loot.Military", true); Add("Loot.Ammo", true);
            Add("Loot.AirdropBase", true); Add("Loot.AirdropMedical", true);
            Add("Loot.ShopLiquor", true); Add("Loot.ShopClothes", true); Add("Loot.ShopBarber", true);
            Add("Loot.*", true);

            Add("Recipe.*", true);
            Text("Result"); Num("Count", 1.0, 1000000.0); Flag("Basic"); Text("Station");

            Add("Trader", true);
            Add("Trader.Sell", true);

            Add("WeaponDurability", true);
            Num("InitialDurability", 0.0, 100.0);
            Num("WearPerShot", 0.0, 10.0);
            Num("WearPerShotHeavy", 0.0, 10.0);
            Num("RepairPerKit", 0.0, 100.0);
            Num("RepairScrapCost", 0.0, 1000.0);
            Num("RepairMetalCost", 0.0, 1000.0);

            Add("ShelterMaintenance", true);
            Num("MaintenanceScrap", 0.0, 10000.0);
            Num("MaintenanceMetal", 0.0, 10000.0);
            Num("MaintenancePlank", 0.0, 10000.0);
            Num("MaintenanceCloth", 0.0, 10000.0);
            Ms("MaintenanceIntervalMs");

            Add("Vehicles", true);
            Text("VehicleStorageKey", "B");
            Num("VehicleStorageRadius", 0.0, 1000.0);
        }

        private static void ZombieKeys()
        {
            Num("MaxHealth", 1.0, 100000.0); Num("AttackDamage", 0.0, 100000.0);
            Text("MovementClipSet"); Dist("VisionDistance"); Dist("AcquisitionDistance");
            Dist("AttackRange"); Dist("LoseTargetDistance");
            Ms("LoseSightMs"); Ms("FeedTimeoutMs"); Ms("InvestigateTimeoutMs"); Ms("SearchTimeoutMs");
            Ms("AttackCooldownMs"); Num("WalkSpeed", 0.0, 100.0); Num("ChaseSpeed", 0.0, 100.0);
            Dist("ChaseRetaskDistance"); Ms("ChaseRetaskIntervalMs");
            Text("AttackAnimDict"); Text("AttackAnimName"); Flag("AllowClimbing");
            Dist("StuckDistance"); Ms("StuckTimeMs"); Dist("OrbitRadius"); Ms("OrbitSwitchMs");
            Ms("OrbitTimeoutMs"); Dist("HeightGiveUpZ"); Ms("HeightGiveUpMs");
            Ms("EngagedUpdateMs"); Ms("DistantIdleUpdateMs"); Num("MaxUpdatesPerTick", 1.0, 1000.0); Dist("DistantThreshold");
            Dist("SensingRange"); Ms("TargetScanIntervalMs"); Flag("HunterBlipEnabled");
            Num("SneakArcDeg", 0.0, 360.0); Dist("SneakRevealDistance");
            Text("CombatMovement", "Stationary", "Defensive", "Offensive", "Suicidal");
            Text("CombatRange", "Near", "Medium", "Far");
            Num("RunnerNightWeight", 0.0, 100.0); Dist("PackCallRadius"); Chance("GrabChance");
            Text("FeedAnimDict"); Text("FeedAnimName");
            Flag("MuteSpeech"); Ms("SpeechMuteMs");
        }

        private static void EventsKeys()
        {
            Flag("Enabled"); Flag("NotifyEnabled"); Flag("EventAudioEnabled"); Flag("SafeAllowsRescue");
            Num("NightChanceMult", 0.0, 100.0); Num("MinPlayerSpeedMps", 0.0, 1000.0);
            Num("ThreatChanceMult_Safe", 0.0, 100.0); Num("ThreatChanceMult_Low", 0.0, 100.0);
            Num("ThreatChanceMult_Medium", 0.0, 100.0); Num("ThreatChanceMult_High", 0.0, 100.0);
            Num("ThreatChanceMult_Extreme", 0.0, 100.0); Num("ThreatChanceMult_Wilderness", 0.0, 100.0);
            Flag("SupplyDropEnabled"); Chance("SupplyDropChance"); Ms("SupplyDropCooldownMs"); Ms("SupplyDropSpotMs");
            Dist("DropRingMin"); Dist("DropRingMax"); Dist("DropSkyHeight"); Ms("DropFallMs");
            Dist("DropSpotRadius"); Ms("DropSpotLifeMs"); Ms("DropFlareMs"); Ms("DropWarnMs");
            Num("DropGuards", 0.0, 1000.0); Num("DropHostileMin", 0.0, 1000.0); Num("DropHostileMax", 0.0, 1000.0);
            Chance("DropHostilesChance"); Num("DropMedicalW", 0.0, 1.0); Num("DropBaseW", 0.0, 1.0);
            Num("DropRolls", 0.0, 1000.0); Num("DropWeaponMin", 0.0, 1000.0); Num("DropWeaponMax", 0.0, 1000.0);
            Chance("DropModdedChance"); Text("DropPlaneModel");
            Dist("DropFlybyDistance"); Dist("DropFlyClearanceM"); Ms("DropStreamGraceMs");
            Num("DropFlybySpeed", 0.0, 1000.0); Dist("DropFlybyAltitude"); Dist("DropReleaseRadius");
            Num("DropReleaseDamp", 0.0, 1.0); Ms("DropFlybyTimeoutMs");
            Num("DropGravity", 0.0, 1000.0); Num("DropTerminalVelocity", 0.0, 1000.0); Ms("DropChuteDelayMs");
            Dist("DropMaxFallStepM"); Num("DropWindX", -1000.0, 1000.0); Num("DropWindY", -1000.0, 1000.0);
            Flag("DropSmoke"); Text("DropSmokeAsset"); Text("DropSmokeEffect");
            Dist("DropHostileRadius"); Dist("DropCrateBlipRadius");
            Ms("SupplyDropSpotMs");
            Flag("DropSniperFirst"); Flag("DropEscapeVehicle"); Flag("DropFlybyEnabled");
            Dist("DropAircraftTriggerDistance"); Dist("DropZoneRadius"); Text("DropJeepModel");
            Num("DropReleaseRetryMax", 0.0, 1000.0); Ms("DropReleaseRetryEveryMs"); Ms("DropReleaseRetryWindowMs");
            Dist("DropReleaseClampM"); Dist("DropLocateMinM"); Dist("DropLocateMaxM"); Dist("DropMaxSlopeDz");
            Dist("DropGuardLeashM"); Dist("DropEvacDriveM"); Dist("DropEvacFinishM"); Ms("DropEvacTimeoutMs");
            Flag("OutbreakEnabled"); Chance("OutbreakChance"); Ms("OutbreakCooldownMs");
            Flag("ConvoyEnabled"); Chance("ConvoyChance"); Ms("ConvoyCooldownMs");
            Ms("ConvoyLifeMs"); Dist("ConvoyDetectionM"); Dist("ConvoyBlipRevealM"); Ms("ConvoyRetaskMs");
            Dist("ConvoyWaypointRadius"); Dist("ConvoyEscapeRadius");
            Flag("HelicopterEnabled"); Chance("HelicopterChance"); Ms("HelicopterCooldownMs");
            Dist("HeliRingMin"); Dist("HeliRingMax"); Dist("HeliAltitude"); Num("HeliSpeed", 0.0, 1000.0);
            Ms("HeliLifeMs"); Ms("HeliNoiseMs"); Dist("HeliNoiseRadius"); Dist("HeliDespawnDistance");
            Ms("HeliWreckLifeMs"); Dist("HeliSpotRadius"); Text("HeliLootTable");
            Num("HeliGuards", 0.0, 100.0); Dist("HeliGuardLeashM");
            Num("HeliRolls", 0.0, 1000.0); Num("HeliBonusWeapons", 0.0, 1000.0); Chance("HeliModdedChance");
            Flag("LootersEnabled"); Chance("LootersChance"); Ms("LootersCooldownMs");
            Flag("RescueEnabled"); Chance("RescueChance"); Ms("RescueCooldownMs");
            Flag("RaidersEnabled"); Chance("RaidersChance"); Ms("RaidersCooldownMs");
            Text("RaidersBase"); Ms("RaidersRestockMs");
            Flag("HuntersEnabled"); Chance("HuntersChance"); Ms("HuntersCooldownMs");
            Dist("HuntersRingMin"); Dist("HuntersRingMax");
            Num("HuntersSquadMin", 1.0, 4.0); Num("HuntersSquadMax", 1.0, 4.0);
            Dist("HuntersDissolveDistance"); Dist("HuntersArriveRadius"); Ms("HuntersRetaskMs"); Ms("HuntersLifeMs");
            Flag("HostileBlipEnabled"); Num("HostilePedGroupMax", 0.0, 12.0);
            Text("HostileRelationshipGroup");
        }

        /// <summary>Finds the rule for a section (exact first, then prefix).</summary>
        private static Section FindSection(string section)
        {
            foreach (var candidate in Sections)
            {
                if (!candidate.IsPrefix && string.Equals(candidate.Pattern, section, StringComparison.OrdinalIgnoreCase))
                    return candidate;
            }
            Section best = null;
            foreach (var candidate in Sections)
            {
                if (!candidate.IsPrefix) continue;
                if (section != null && section.Length > candidate.Pattern.Length
                    && section.StartsWith(candidate.Pattern + ".", StringComparison.OrdinalIgnoreCase))
                {
                    if (best == null || candidate.Pattern.Length > best.Pattern.Length) best = candidate;
                }
            }
            return best;
        }

        private static bool ParseBool(string raw)
        {
            if (string.IsNullOrWhiteSpace(raw)) return false;
            bool parsed;
            if (bool.TryParse(raw.Trim(), out parsed)) return true;
            string v = raw.Trim().ToLowerInvariant();
            return v == "1" || v == "0" || v == "yes" || v == "no" || v == "y" || v == "n"
                || v == "on" || v == "off";
        }

        /// <summary>
        /// Audits a loaded configuration without marking keys as read.
        /// Returns findings sorted by section/key for stable output.
        /// </summary>
        public static List<ConfigIssue> Audit(Configuration config)
        {
            var issues = new List<ConfigIssue>();
            if (config == null) return issues;

            foreach (var section in config.GetSectionNames())
            {
                var rule = FindSection(section);
                if (rule == null)
                {
                    issues.Add(new ConfigIssue(ConfigIssueKind.UnknownSection, section, null,
                        "unknown section (typo or retired feature?)"));
                    continue;
                }
                foreach (var key in config.GetKeys(section))
                {
                    Entry entry;
                    if (!rule.Keys.TryGetValue(key, out entry))
                    {
                        if (!rule.AllowExtra)
                        {
                            issues.Add(new ConfigIssue(ConfigIssueKind.UnknownKey, section, key,
                                "unknown key (typo?)"));
                        }
                        continue;
                    }
                    string raw;
                    if (!config.TryGetRaw(section, key, out raw)) continue;
                    raw = (raw ?? string.Empty).Trim();
                    switch (entry.Kind)
                    {
                        case ConfigValueKind.Text:
                            if (entry.Allowed != null && entry.Allowed.Length > 0)
                            {
                                bool ok = false;
                                foreach (var allowed in entry.Allowed)
                                {
                                    if (string.Equals(allowed, raw, StringComparison.OrdinalIgnoreCase)) { ok = true; break; }
                                }
                                if (!ok)
                                {
                                    issues.Add(new ConfigIssue(ConfigIssueKind.Unparseable, section, key,
                                        "expected one of: " + string.Join("/", entry.Allowed)));
                                }
                            }
                            break;
                        case ConfigValueKind.Bool:
                            if (!ParseBool(raw))
                            {
                                issues.Add(new ConfigIssue(ConfigIssueKind.Unparseable, section, key,
                                    "expected a bool (true/false/on/off/yes/no/1/0)"));
                            }
                            break;
                        case ConfigValueKind.Number:
                            double number;
                            if (!double.TryParse(raw, NumberStyles.Float, CultureInfo.InvariantCulture, out number))
                            {
                                issues.Add(new ConfigIssue(ConfigIssueKind.Unparseable, section, key,
                                    "expected a number"));
                            }
                            else if (entry.HasRange && (number < entry.Min || number > entry.Max))
                            {
                                issues.Add(new ConfigIssue(ConfigIssueKind.OutOfRange, section, key,
                                    "expected " + entry.Min + ".." + entry.Max + ", got " + raw));
                            }
                            break;
                    }
                }
            }

            issues.Sort((a, b) =>
            {
                int c = string.Compare(a.Section, b.Section, StringComparison.OrdinalIgnoreCase);
                if (c != 0) return c;
                return string.Compare(a.Key ?? string.Empty, b.Key ?? string.Empty, StringComparison.OrdinalIgnoreCase);
            });
            return issues;
        }

        /// <summary>How many section rules exist (for tests/docs).</summary>
        public static int SectionRuleCount() => Sections.Count;
    }
}
