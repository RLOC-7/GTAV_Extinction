using System;
using System.Collections.Generic;
using Extinction.Core;
using Extinction.Loot;
using GTA;
using GTA.Native;
using GTA.UI;

namespace Extinction.Survival
{
    public sealed class SurvivalManager : IGameSystem, IFrequencyTickable
    {
        private readonly GameContext _context;
        private SurvivalConfig _config = new SurvivalConfig();
        private SurvivalStats _stats = new SurvivalStats();
        private long _lastTickMs;
        private bool _firstTick = true;
        private readonly System.Random _rng = new System.Random();
        private readonly Loot.Inventory _inventory = new Loot.Inventory();

        public Loot.Inventory Inventory => _inventory;

        private string _savePath;
        private long _lastSaveMs;
        private int _savedInventoryVersion = -1;
        private string _savedVitals = string.Empty;
        private Zones.ZoneManager _zoneManager;
        private float _lastPlayerHealth = -1f;
        private long _lastCombatMs;
        private double _safeHealPerSec = 1.4;
        private long _safeCombatGraceMs = 10000;

        public SurvivalManager(GameContext context) { _context = context; }

        public TickFrequency TickFrequency => TickFrequency.Slow;

        public SurvivalStats Stats => _stats;

        public SurvivalConfig Config => _config;

        private Logger Logger => _context.Logger;

        public void Initialize()
        {
            var cfg = _context.Configuration;
            _config = new SurvivalConfig
            {
                Enabled = cfg.GetBool("Survival", "Enabled", true),
                HungerDrainPerSec = cfg.GetDouble("Survival", "HungerDrainPerSec", 0.08333333333333333),
                ThirstDrainPerSec = cfg.GetDouble("Survival", "ThirstDrainPerSec", 0.125),
                FatigueGainPerSecSprinting = cfg.GetDouble("Survival", "FatigueGainPerSecSprinting", 1.38),
                SymptomaticFatigueMultiplier = cfg.GetDouble("Survival", "SymptomaticFatigueMultiplier", 1.5),
                FatigueRecoveryPerSecIdle = cfg.GetDouble("Survival", "FatigueRecoveryPerSecIdle", 0.96),
                FatigueRecoveryPerSecWalking = cfg.GetDouble("Survival", "FatigueRecoveryPerSecWalking", 0.92),
                FatigueRecoveryPerSecRunning = cfg.GetDouble("Survival", "FatigueRecoveryPerSecRunning", 0.88),
                StarvationDamagePerSec = cfg.GetDouble("Survival", "StarvationDamagePerSec", 2.0),
                DehydrationDamagePerSec = cfg.GetDouble("Survival", "DehydrationDamagePerSec", 3.0),
                ExhaustionDamagePerSec = cfg.GetDouble("Survival", "ExhaustionDamagePerSec", 1.0),
                ExhaustionThreshold = cfg.GetDouble("Survival", "ExhaustionThreshold", 100.0),
                FatigueMode = cfg.GetEnum("Survival", "FatigueMode", FatigueMode.Custom),
                StaminaRegenBoost = cfg.GetDouble("Survival", "StaminaRegenBoost", 8.0),
                SprintLockedWhenExhausted = cfg.GetBool("Survival", "SprintLockedWhenExhausted", true),
                BleedChance = cfg.GetDouble("Survival", "BleedChance", 0.35),
                BleedDamagePerSec = cfg.GetDouble("Survival", "BleedDamagePerSec", 1.5),
                BleedDurationMs = cfg.GetInt("Survival", "BleedDurationMs", 30000),
                BleedMaxStacks = cfg.GetInt("Survival", "BleedMaxStacks", 5),
                LowBloodHealthThreshold = cfg.GetDouble("Survival", "LowBloodHealthThreshold", 20.0),
                LowBloodDamagePerSec = cfg.GetDouble("Survival", "LowBloodDamagePerSec", 2.0),
                LowBloodSprintThreshold = cfg.GetDouble("Survival", "LowBloodSprintThreshold", 50.0),
                IronTickPercent = cfg.GetDouble("Survival", "IronTickPercent", 10.0),
                IronTickMs = cfg.GetInt("Survival", "IronTickMs", 10000),
                IronDurationMs = cfg.GetInt("Survival", "IronDurationMs", 60000),
                InfectionChance = cfg.GetDouble("Survival", "InfectionChance", 0.25),
                ImmunityChance = cfg.GetDouble("Survival", "ImmunityChance", 0.05),
                ExposedMs = cfg.GetInt("Survival", "ExposedMs", 30000),
                IncubatingMs = cfg.GetInt("Survival", "IncubatingMs", 60000),
                SymptomaticMs = cfg.GetInt("Survival", "SymptomaticMs", 90000),
                SymptomaticDamagePerSec = cfg.GetDouble("Survival", "SymptomaticDamagePerSec", 1.0),
                CriticalDamagePerSec = cfg.GetDouble("Survival", "CriticalDamagePerSec", 4.0),
                MorphineHealPercent = cfg.GetDouble("Survival", "MorphineHealPercent", 30.0),
                CriticalBlocksSprint = cfg.GetBool("Survival", "CriticalBlocksSprint", true),
                InitialBandages = cfg.GetInt("Survival", "InitialBandages", 1),
                InitialAntibiotics = cfg.GetInt("Survival", "InitialAntibiotics", 0),
                RespawnRandom = cfg.GetBool("Survival", "RespawnRandom", true)
            };

            _baseMaxPerItem = cfg.GetInt("Loot", "MaxPerItem", 99);
            _inventory.MaxPerItem = _baseMaxPerItem + _backpackBonus;
            _inventory.Add("Bandage", _config.InitialBandages);
            _inventory.Add("Antibiotic", _config.InitialAntibiotics);

            _safeHealPerSec = Math.Max(0, cfg.GetDouble("SafeArea", "HealPerSec", 1.4));
            _safeCombatGraceMs = Math.Max(0, cfg.GetInt("SafeArea", "CombatGraceMs", 10000));

            var configPath = cfg.FilePath;
            _savePath = !string.IsNullOrEmpty(configPath) ? System.IO.Path.Combine(System.IO.Path.GetDirectoryName(configPath), "extinction_save.ini") : null;
            LoadSave();
            MarkSaved((long)System.Environment.TickCount);

            _stats = new SurvivalStats
            {
                Hunger = Clamp01(cfg.GetDouble("Survival", "InitialHunger", 100.0)),
                Thirst = Clamp01(cfg.GetDouble("Survival", "InitialThirst", 100.0)),
                Fatigue = Clamp01(cfg.GetDouble("Survival", "InitialFatigue", 0.0))
            };

            Logger.Info("Survival system initialized (enabled={0}, fatigue={1}, hunger={2:F3}/s, thirst={3:F3}/s, regenBoost={4:F1}).",
                _config.Enabled, _config.FatigueMode, _config.HungerDrainPerSec, _config.ThirstDrainPerSec, _config.StaminaRegenBoost);
        }

        public void Tick()
        {
            if (!_config.Enabled) return;

            var nowMs = (long)Environment.TickCount;
            if (_firstTick) { _firstTick = false; _lastTickMs = nowMs; return; }

            double deltaSec = (nowMs - _lastTickMs) / 1000.0;
            _lastTickMs = nowMs;
            if (deltaSec <= 0 || deltaSec > 5.0) deltaSec = 1.0;

            var player = GamePlayer.TryGetPed(_context.Logger);
            if (player == null || !player.Exists()) return;

            try
            {
                if (player.IsDead) { _wasDead = true; return; }
            }
            catch { return; }
            if (_wasDead)
            {
                _wasDead = false;
                CureAll();
                _ironUntilMs = 0;
                _vitUntilMs = 0;
                _ivTargetBlood = -1;
                try
                {
                    player.Health = player.MaxHealth;
                    player.Armor = 0;
                    Game.Player.WantedLevel = 0;
                }
                catch { }
                TeleportToRandomLand(player, nowMs);
                SaveNow(nowMs);
                Logger.Info("Respawned: vitals, bleeding and infection reset.");
                try { GTA.UI.Notification.Show("Voce morreu - status resetados"); } catch { }
            }
            if (!_spawnRestored)
            {
                _spawnRestored = true;
                TeleportToSavedSpawn(player);
            }
            if (nowMs - _lastPosSaveMs > 30000)
            {
                _lastPosSaveMs = nowMs;
                SaveSpawnPosition(player);
            }

            bool isMoving = false;
            bool isSprinting = false;
            bool isWalking = false;
            bool isRunning = false;
            try
            {
                isSprinting = player.IsSprinting;
                isWalking = player.IsWalking && !isSprinting;
                isRunning = player.IsRunning && !isSprinting;
                isMoving = isSprinting || isRunning || isWalking;
                if (player.IsInVehicle()) { isMoving = false; isSprinting = false; isWalking = false; isRunning = false; }
            }
            catch { }

            double nativeStamina = double.NaN;
            if (_config.FatigueMode == FatigueMode.Native)
            {
                nativeStamina = TryGetNativeStamina();
            }

            double drainScale = SurvivalSkillScale();
            if (_config.FatigueMode == FatigueMode.Custom)
            {
                SurvivalPolicy.ApplyDrains(_stats, _config, deltaSec, isMoving, isSprinting, isWalking, isRunning, _stats.InfectionStage, drainScale);
            }
            else
            {
                _stats.Hunger -= _config.HungerDrainPerSec * deltaSec * drainScale;
                _stats.Thirst -= _config.ThirstDrainPerSec * deltaSec * drainScale;
                _stats.Clamp();
                if (!double.IsNaN(nativeStamina))
                {
                    _stats.Fatigue = SurvivalPolicy.ResolveFatigue(FatigueMode.Native, nativeStamina, _stats.Fatigue);
                }
            }

            if (_config.FatigueMode == FatigueMode.Native && !double.IsNaN(nativeStamina))
            {
                double normStamina = SurvivalPolicy.NormalizeNativeStamina(nativeStamina);
                bool rawIs01 = nativeStamina >= 0 && nativeStamina <= 1.0;
                double scale = rawIs01 ? 0.01 : 1.0;
                bool stuck = normStamina < 5.0;
                if ((!isSprinting && normStamina < 100) || stuck)
                {
                    bool wellFed = _stats.Hunger > 20 && _stats.Thirst > 20;
                    double rate = (wellFed && _config.StaminaRegenBoost > 0) ? _config.StaminaRegenBoost : 3.0;
                    if (stuck && isSprinting) rate = Math.Min(rate, 3.0);
                    TryRestoreStamina(rate * deltaSec * scale);
                }
            }
            else if (_config.FatigueMode != FatigueMode.Native && !isMoving && !isSprinting && !double.IsNaN(nativeStamina))
            {
                bool wellFed = _stats.Hunger > 20 && _stats.Thirst > 20;
                if (wellFed && _config.StaminaRegenBoost > 0 && nativeStamina < 100)
                {
                    TryRestoreStamina(_config.StaminaRegenBoost * deltaSec);
                }
            }

            BleedPolicy.ExpireStacks(_stats.BleedExpiries, nowMs);
            UpdateInfection(nowMs);

            if (_stats.BleedStacks > 0 && nowMs - _lastScentMs >= 2000)
            {
                _lastScentMs = nowMs;
                _scentTrail.Add(new ScentDrop { Pos = new WorldPosition(player.Position.X, player.Position.Y, player.Position.Z), Ms = nowMs });
                while (_scentTrail.Count > 20) _scentTrail.RemoveAt(0);
            }

            double bleedDrain = BleedPolicy.DamagePerSec(_stats.BleedStacks, _config.BleedDamagePerSec);
            if (bleedDrain > 0)
            {
                _stats.Blood = SurvivalStats.Clamp01(_stats.Blood - bleedDrain * deltaSec);
            }
            if (nowMs < _ironUntilMs && _config.IronTickPercent > 0 && nowMs >= _ironNextTickMs)
            {
                _stats.Blood = SurvivalStats.Clamp01(_stats.Blood + _config.IronTickPercent);
                _ironNextTickMs = nowMs + _config.IronTickMs;
            }
            if (_ivTargetBlood >= 0)
            {
                if (_stats.Blood >= _ivTargetBlood) _ivTargetBlood = -1;
                else _stats.Blood = SurvivalStats.Clamp01(_stats.Blood + 3.0 * deltaSec);
            }
            if (!isMoving && !isSprinting && _stats.Blood < 100)
            {
                _stats.Blood = SurvivalStats.Clamp01(_stats.Blood + 1.0 * deltaSec);
            }

            bool grabbedNow = nowMs < _grabLockUntilMs;
            if (_config.FatigueMode == FatigueMode.Native)
            {
                TrySetSprintEnabled(!grabbedNow);
            }
            if (_config.FatigueMode != FatigueMode.Native
                && (_config.SprintLockedWhenExhausted || _config.CriticalBlocksSprint || grabbedNow))
            {
                bool exhausted = _config.SprintLockedWhenExhausted && _stats.Fatigue >= _config.ExhaustionThreshold;
                bool criticalStun = _config.CriticalBlocksSprint && _stats.InfectionStage == InfectionStage.Critical;
                bool lowBlood = BloodPolicy.ShouldLockSprint(_stats.Blood, _config.LowBloodSprintThreshold);
                bool grabbed = grabbedNow;
                TrySetSprintEnabled(!exhausted && !criticalStun && !lowBlood && !grabbed);
            }

            double dmgPerSec = SurvivalPolicy.ComputeDamagePerSec(_stats, _config, _config.FatigueMode)
                + PlayerInfectionPolicy.StageDamagePerSec(_stats.InfectionStage, _config.SymptomaticDamagePerSec, _config.CriticalDamagePerSec);
            if (BloodPolicy.ShouldDrainHealth(_stats.Blood, _config.LowBloodHealthThreshold))
            {
                dmgPerSec += _config.LowBloodDamagePerSec;
            }
            if (dmgPerSec > 0)
            {
                int dmg = Math.Max(1, (int)Math.Round(dmgPerSec * deltaSec));
                try { Function.Call(Hash.APPLY_DAMAGE_TO_PED, player, dmg, false, false); } catch (Exception ex) { Logger.Debug("Survival damage failed: {0}", ex.Message); }
            }

            try
            {
                if (_lastPlayerHealth >= 0 && player.Health < _lastPlayerHealth) _lastCombatMs = nowMs;
                _lastPlayerHealth = player.Health;
                if (_safeHealPerSec > 0 && nowMs - _lastCombatMs >= _safeCombatGraceMs && IsPlayerInSafeZone(player)
                    && player.Health < player.MaxHealth)
                {
                    player.Health = Math.Min(player.MaxHealth, (int)(player.Health + _safeHealPerSec * deltaSec + 0.5));
                }
            }
            catch (Exception ex) { Logger.Debug("Safe heal failed: {0}", ex.Message); }

            try { Function.Call(Hash.DISPLAY_RADAR, _inventory.Get("Map") > 0 || AnyPanelOpen()); } catch { }

            SaveIfDirty(nowMs);
        }

        private bool IsPlayerInSafeZone(Ped player)
        {
            try
            {
                var p = player.Position;
                var pos = new WorldPosition(p.X, p.Y, p.Z);
                if (_zoneManager == null) _zoneManager = _context.Services.Resolve<Zones.ZoneManager>();
                if (_zoneManager != null && Zones.ZonePolicy.IsSafePosition(pos, _zoneManager.Zones)) return true;
                var shelter = _context.Services.Resolve<Shelter.ShelterManager>();
                return shelter != null && shelter.IsInTentSafezone(pos);
            }
            catch { return false; }
        }

        private bool AnyPanelOpen()
        {
            try
            {
                var inv = _context.Services.Resolve<Loot.InventoryHud>();
                if (inv != null && inv.IsOpen) return true;
                var trader = _context.Services.Resolve<Survivors.TraderHud>();
                if (trader != null && trader.IsOpen) return true;
                var shelterHud = _context.Services.Resolve<Shelter.ShelterHud>();
                if (shelterHud != null && shelterHud.IsOpen) return true;
                var sysmenu = _context.Services.Resolve<Debug.SystemMenuHud>();
                if (sysmenu != null && sysmenu.IsOpen) return true;
                var admin = _context.Services.Resolve<Debug.DebugMenuHud>();
                if (admin != null && admin.IsOpen) return true;
            }
            catch { }
            return false;
        }

        public void ApplyBite()
        {
            ApplyBiteWithRolls(_rng.NextDouble(), _rng.NextDouble(), _rng.NextDouble(), (long)System.Environment.TickCount);
        }

        public void ApplyBiteWithRolls(double bleedRoll, double infectRoll, double immunityRoll, long nowMs)
        {
            if (!_config.Enabled) return;
            if (BleedPolicy.TryGrantBleed(bleedRoll, _config.BleedChance))
            {
                if (BleedPolicy.AddStack(_stats.BleedExpiries, nowMs, _config.BleedDurationMs, _config.BleedMaxStacks))
                    Logger.Info("Bitten: bleeding (stacks={0}).", _stats.BleedStacks);
            }
            if (PlayerInfectionPolicy.ShouldGrantImmunity(immunityRoll, _config.ImmunityChance, _stats.IsImmune, _stats.InfectionStage))
            {
                _stats.IsImmune = true;
                Logger.Info("Bitten: immune (infection resisted).");
            }
            else if (nowMs < _vitUntilMs)
            {
                Logger.Debug("Infection blocked by multivitamin.");
            }
            else if (PlayerInfectionPolicy.ShouldInfect(infectRoll, _config.InfectionChance, _stats.IsImmune, _stats.InfectionStage))
            {
                _stats.InfectionStage = InfectionStage.Exposed;
                _stats.InfectionStageUntilMs = nowMs + _config.ExposedMs;
                Logger.Info("Bitten: infected (exposed).");
            }
        }

        private void UpdateInfection(long nowMs)
        {
            if (_stats.InfectionStage == InfectionStage.None || _stats.InfectionStage == InfectionStage.Critical) return;
            if (nowMs < _stats.InfectionStageUntilMs) return;
            _stats.InfectionStage = PlayerInfectionPolicy.NextStage(_stats.InfectionStage);
            long duration = PlayerInfectionPolicy.StageDurationMs(_stats.InfectionStage, _config.ExposedMs, _config.IncubatingMs, _config.SymptomaticMs);
            _stats.InfectionStageUntilMs = duration > 0 ? nowMs + duration : 0;
            Logger.Info("Infection progressed: {0}.", _stats.InfectionStage);
        }

        public int Bandages => _inventory.Get("Bandage");

        public int Antibiotics => _inventory.Get("Antibiotic");

        public void AddMedical(MedicalItem item, int count)
        {
            if (count <= 0) return;
            _inventory.Add(item == MedicalItem.Bandage ? "Bandage" : "Antibiotic", count);
        }

        public bool TryEat()
        {
            if (!_inventory.Consume("CannedFood")) return false;
            Logger.Info("Ate canned food from inventory.");
            RestoreHunger(100);
            return true;
        }

        public bool TryDrink()
        {
            if (!_inventory.Consume("WaterBottle")) return false;
            Logger.Info("Drank water bottle from inventory.");
            RestoreThirst(100);
            return true;
        }

        public bool UseBandage(long nowMs)
        {
            if (_stats.BleedStacks <= 0) return false;
            if (!_inventory.Consume("Bandage")) return false;
            BleedPolicy.ExpireStacks(_stats.BleedExpiries, nowMs);
            BleedPolicy.RemoveStacks(_stats.BleedExpiries, 2);
            Logger.Info("Bandage used (stacks={0}, left={1}).", _stats.BleedStacks, Bandages);
            return true;
        }

        public bool UseAntibiotic(long nowMs)
        {
            if (_stats.InfectionStage == InfectionStage.None) return false;
            if (!_inventory.Consume("Antibiotic")) return false;
            switch (_stats.InfectionStage)
            {
                case InfectionStage.Critical:
                    _stats.InfectionStage = InfectionStage.Symptomatic;
                    _stats.InfectionStageUntilMs = nowMs + _config.SymptomaticMs;
                    break;
                case InfectionStage.Symptomatic:
                    _stats.InfectionStage = InfectionStage.Incubating;
                    _stats.InfectionStageUntilMs = nowMs + _config.IncubatingMs;
                    break;
                case InfectionStage.Incubating:
                    _stats.InfectionStage = InfectionStage.Exposed;
                    _stats.InfectionStageUntilMs = nowMs + _config.ExposedMs;
                    break;
                default:
                    _stats.InfectionStage = InfectionStage.None;
                    _stats.InfectionStageUntilMs = 0;
                    break;
            }
            Logger.Info("Antibiotic used (stage={0}, left={1}).", _stats.InfectionStage, Antibiotics);
            return true;
        }

        public bool UseMorphine()
        {
            var player = GamePlayer.TryGetPed();
            if (player == null || !player.Exists() || player.IsDead) return false;
            try
            {
                if (player.Health >= player.MaxHealth) return false;
                if (!_inventory.Consume("Morphine")) return false;
                double pct = _config.MorphineHealPercent * (1.0 + MedicalSkillBonus());
                player.Health = Math.Min(player.MaxHealth, player.Health + SurvivalPolicy.HealAmount(player.MaxHealth, pct));
            }
            catch { return false; }
            Logger.Info("Morphine used.");
            return true;
        }

        private double MedicalSkillBonus()
        {
            try
            {
                if (_progressionManager == null) _progressionManager = _context.Services.Resolve<Progression.ProgressionManager>();
                return _progressionManager != null ? _progressionManager.SkillBonus(Progression.SkillId.Medical) : 0;
            }
            catch { return 0; }
        }

        private int _baseMaxPerItem = 99;
        private int _backpackBonus;
        private long _ironUntilMs;
        private long _ironNextTickMs;
        private double _ivTargetBlood = -1;
        private long _vitUntilMs;
        private Progression.ProgressionManager _progressionManager;

        private double SurvivalSkillScale()
        {
            try
            {
                if (_progressionManager == null) _progressionManager = _context.Services.Resolve<Progression.ProgressionManager>();
                if (_progressionManager == null) return 1.0;
                return Math.Max(0.5, 1.0 - _progressionManager.SkillBonus(Progression.SkillId.Survival));
            }
            catch { return 1.0; }
        }

        public int BackpackBonus => _backpackBonus;

        public bool HasMap => _inventory.Get("Map") > 0;

        public bool UseBackpack()
        {
            if (_backpackBonus >= 200) return false;
            if (!_inventory.Consume("Backpack")) return false;
            _backpackBonus += 50;
            _inventory.MaxPerItem = _baseMaxPerItem + _backpackBonus;
            Logger.Info("Backpack used (cap={0}).", _inventory.MaxPerItem);
            return true;
        }

        public bool TryDrinkDirty()
        {
            if (!_inventory.Consume("DirtyWater")) return false;
            RestoreThirst(30);
            ApplyBiteWithRolls(1.0, _rng.NextDouble() < 0.15 ? 0.0 : 1.0, 1.0, (long)System.Environment.TickCount);
            Logger.Info("Drank dirty water.");
            return true;
        }

        public bool UseMedkit()
        {
            var player = GamePlayer.TryGetPed();
            if (player == null || !player.Exists() || player.IsDead) return false;
            if (!_inventory.Consume("Medkit")) return false;
            try
            {
                player.Health = player.MaxHealth;
                _stats.Blood = 100;
                BleedPolicy.ExpireStacks(_stats.BleedExpiries, (long)System.Environment.TickCount);
                _stats.BleedExpiries.Clear();
            }
            catch { }
            Logger.Info("Medkit used (full heal, blood restored, bleeding cleared).");
            return true;
        }

        public bool UseSalineBag()
        {
            if (_stats.Blood >= 100) return false;
            if (!_inventory.Consume("SalineBag")) return false;
            _stats.Blood = SurvivalStats.Clamp01(_stats.Blood + 50 * (1.0 + MedicalSkillBonus()));
            Logger.Info("Saline bag used (blood={0:F0}).", _stats.Blood);
            return true;
        }

        public bool UseIron()
        {
            if (!_inventory.Consume("IronTablets")) return false;
            long nowMs = System.Environment.TickCount;
            _ironUntilMs = nowMs + _config.IronDurationMs;
            _ironNextTickMs = nowMs + _config.IronTickMs;
            Logger.Info("Iron tablets taken (60s regen).");
            return true;
        }

        public bool UseIVSalineBag()
        {
            if (!_inventory.Consume("IVSalineBag")) return false;
            _ivTargetBlood = Math.Min(100, _stats.Blood + 50);
            Logger.Info("IV saline started (target={0:F0}).", _ivTargetBlood);
            return true;
        }

        public bool UseMultivitamin()
        {
            if (!_inventory.Consume("Multivitamin")) return false;
            _vitUntilMs = System.Environment.TickCount + 60000;
            Logger.Info("Multivitamin taken (60s immunity).");
            return true;
        }

        public bool TryEatRaw()
        {
            if (!_inventory.Consume("RawMeat")) return false;
            RestoreHunger(30);
            ApplyBiteWithRolls(1.0, _rng.NextDouble() < 0.15 ? 0.0 : 1.0, 1.0, (long)System.Environment.TickCount);
            Logger.Info("Ate raw meat (risky).");
            return true;
        }

        public bool TryEatCooked()
        {
            if (!_inventory.Consume("CookedMeat")) return false;
            RestoreHunger(100);
            Logger.Info("Ate cooked meat.");
            return true;
        }

        public bool UsePipeBomb()
        {
            var player = GamePlayer.TryGetPed();
            if (player == null || !player.Exists() || player.IsDead) return false;
            if (!_inventory.Consume("PipeBomb")) return false;
            try
            {
                if (!TryParseWeapon("WEAPON_PIPEBOMB", out var hash)) return false;
                bool owned = Function.Call<bool>(Hash.HAS_PED_GOT_WEAPON, player, (uint)hash, false);
                if (!owned) Function.Call(Hash.GIVE_WEAPON_TO_PED, player, (uint)hash, 1, false, true);
                else Function.Call(Hash.ADD_AMMO_TO_PED, player, (uint)hash, 1);
            }
            catch { return false; }
            Logger.Info("Pipe bomb equipped.");
            return true;
        }

        private static bool TryParseWeapon(string name, out WeaponHash hash)
        {
            if (Enum.TryParse<WeaponHash>(name, true, out hash)) return true;
            if (uint.TryParse(name, out var raw)) { hash = (WeaponHash)raw; return true; }
            hash = default;
            return false;
        }

        public bool IronActive => System.Environment.TickCount < _ironUntilMs;

        private long _grabLockUntilMs;
        private bool _wasDead;
        private bool _spawnRestored;
        private long _lastPosSaveMs;
        private readonly List<ScentDrop> _scentTrail = new List<ScentDrop>();
        private long _lastScentMs;

        private struct ScentDrop
        {
            public WorldPosition Pos;
            public long Ms;
        }

        public WorldPosition? GetFreshScent(WorldPosition pos, float radius, long nowMs)
        {
            WorldPosition? best = null;
            float bestDist = radius;
            foreach (var drop in _scentTrail)
            {
                if (nowMs - drop.Ms > 60000) continue;
                float d = pos.DistanceTo(drop.Pos);
                if (d < bestDist) { bestDist = d; best = drop.Pos; }
            }
            return best;
        }

        public void ApplyGrabEffects()
        {
            long nowMs = System.Environment.TickCount;
            _grabLockUntilMs = nowMs + 3000;
            _stats.Fatigue = SurvivalStats.Clamp01(_stats.Fatigue + 30);
            Logger.Info("Grabbed: sprint locked 3s, +30 fatigue.");
            try { GTA.UI.Notification.Show("Agarrado!"); } catch { }
        }

        public bool ApplySuppressor()
        {
            var player = GamePlayer.TryGetPed();
            if (player == null || !player.Exists() || player.IsDead) return false;
            if (_inventory.Get("Suppressor") <= 0) return false;
            try
            {
                var arg = new OutputArgument();
                Function.Call(Hash.GET_CURRENT_PED_WEAPON, player, arg, true);
                uint current = arg.GetResult<uint>();
                string weaponName = Enum.GetName(typeof(WeaponHash), current);
                if (!WeaponSuppressorPolicy.TryGetComponent(weaponName, out var component))
                {
                    Notification.Show("Arma incompativel ou sem arma!");
                    return false;
                }
                Function.Call(Hash.GIVE_WEAPON_COMPONENT_TO_PED, player, current, component);
                if (!Function.Call<bool>(Hash.HAS_PED_GOT_WEAPON_COMPONENT, player, current, component))
                {
                    Notification.Show("Arma incompativel ou sem arma!");
                    return false;
                }
                _inventory.Consume("Suppressor");
            }
            catch { return false; }
            Logger.Info("Suppressor attached.");
            Notification.Show("Silenciador instalado!");
            return true;
        }

        public bool UseVest()
        {
            var player = GamePlayer.TryGetPed();
            if (player == null || !player.Exists() || player.IsDead) return false;
            try
            {
                if (player.Armor >= 100) return false;
                if (!_inventory.Consume("Vest")) return false;
                player.Armor = 100;
            }
            catch { return false; }
            Logger.Info("Vest equipped (armor 100).");
            return true;
        }

        public void CureAll()
        {
            _stats.ClearAfflictions();
            HealAll();
        }

        private void TeleportToRandomLand(Ped player, long nowMs)
        {
            if (!_config.RespawnRandom) return;
            try
            {
                for (int i = 0; i < 24; i++)
                {
                    float x = (float)(_rng.NextDouble() * 7600.0 - 3800.0);
                    float y = (float)(_rng.NextDouble() * 7600.0 - 3800.0);
                    var ground = Extinction.WorldGeometry.TryGetGround(x, y, 100f);
                    if (ground == null || ground.Value.Z < 1f) continue;
                    player.Position = new GTA.Math.Vector3(ground.Value.X, ground.Value.Y, ground.Value.Z + 1f);
                    Logger.Info("Respawned at random land {0}.", ground.Value);
                    return;
                }
                Logger.Debug("Random respawn found no land; keeping GTA spot.");
            }
            catch (Exception ex) { Logger.Debug("Random respawn failed: {0}", ex.Message); }
        }

        private void TeleportToSavedSpawn(Ped player)
        {
            try
            {
                if (!_spawn.HasValue) return;
                var s = _spawn.Value;
                player.Position = new GTA.Math.Vector3(s.X, s.Y, s.Z + 1f);
                Logger.Info("Spawned at saved position.");
            }
            catch (Exception ex) { Logger.Debug("Saved spawn failed: {0}", ex.Message); }
        }

        private WorldPosition? _spawn;

        private void SaveSpawnPosition(Ped player)
        {
            try
            {
                var p = player.Position;
                _spawn = new WorldPosition(p.X, p.Y, p.Z);
            }
            catch { }
        }

        private string VitalsSnapshot()
        {
            string spawnPart = _spawn.HasValue
                ? "|" + Math.Round(_spawn.Value.X, 0) + "," + Math.Round(_spawn.Value.Y, 0) + "," + Math.Round(_spawn.Value.Z, 0)
                : "|";
            return Math.Round(_stats.Hunger, 1) + "|" + Math.Round(_stats.Thirst, 1) + "|" + Math.Round(_stats.Fatigue, 1)
                + "|" + Math.Round(_stats.Blood, 1) + "|" + _stats.BleedStacks + "|" + _stats.InfectionStage + "|" + _stats.IsImmune + "|" + _backpackBonus
                + spawnPart;
        }

        private void MarkSaved(long nowMs)
        {
            _savedInventoryVersion = _inventory.Version;
            _savedVitals = VitalsSnapshot();
            _lastSaveMs = nowMs;
        }

        private void SaveIfDirty(long nowMs)
        {
            if (string.IsNullOrEmpty(_savePath)) return;
            if (nowMs - _lastSaveMs < 5000) return;
            if (_inventory.Version == _savedInventoryVersion && VitalsSnapshot() == _savedVitals) return;
            SaveNow(nowMs);
        }

        private void SaveNow(long nowMs)
        {
            if (string.IsNullOrEmpty(_savePath)) return;
            try
            {
                float sx = 0f, sy = 0f, sz = 0f;
                bool hasSpawn = _spawn.HasValue;
                if (hasSpawn)
                {
                    sx = _spawn.Value.X;
                    sy = _spawn.Value.Y;
                    sz = _spawn.Value.Z;
                }
                Core.SaveFiles.WriteAtomic(_savePath, SurvivalSave.Serialize(_stats, _inventory.Counts, _backpackBonus, sx, sy, sz, hasSpawn));
                MarkSaved(nowMs);
            }
            catch (Exception ex) { Logger.Debug("Save failed: {0}", ex.Message); }
        }

        private void LoadSave()
        {
            if (string.IsNullOrEmpty(_savePath)) return;
            string text;
            try
            {
                if (!System.IO.File.Exists(_savePath)) return;
                text = System.IO.File.ReadAllText(_savePath, System.Text.Encoding.UTF8);
            }
            catch (Exception ex) { Logger.Debug("Save load failed: {0}", ex.Message); return; }
            var data = new SurvivalSaveData();
            if (!SurvivalSave.TryParse(text, data)) return;
            long nowMs = System.Environment.TickCount;
            _stats.Hunger = SurvivalStats.Clamp01(data.Hunger);
            _stats.Thirst = SurvivalStats.Clamp01(data.Thirst);
            _stats.Fatigue = SurvivalStats.Clamp01(data.Fatigue);
            _stats.Blood = SurvivalStats.Clamp01(data.Blood);
            _stats.IsImmune = data.IsImmune;
            _backpackBonus = Math.Max(0, Math.Min(200, data.BackpackBonus));
            _inventory.MaxPerItem = _baseMaxPerItem + _backpackBonus;
            _stats.BleedExpiries.Clear();
            for (int i = 0; i < Math.Min(99, data.BleedStacks); i++)
                _stats.BleedExpiries.Add(nowMs + _config.BleedDurationMs);
            _stats.InfectionStage = data.InfectionStage;
            _stats.InfectionStageUntilMs = data.InfectionStage == InfectionStage.None || data.InfectionStage == InfectionStage.Critical
                ? 0
                : nowMs + PlayerInfectionPolicy.StageDurationMs(data.InfectionStage, _config.ExposedMs, _config.IncubatingMs, _config.SymptomaticMs);
            foreach (var kv in data.Items) _inventory.Add(kv.Key, kv.Value);
            if (data.HasSpawn) _spawn = new WorldPosition(data.SpawnX, data.SpawnY, data.SpawnZ);
            Logger.Info("Save loaded (H={0:F0} T={1:F0} F={2:F0} bleed={3}x infection={4} items={5}).",
                _stats.Hunger, _stats.Thirst, _stats.Fatigue, _stats.BleedStacks, _stats.InfectionStage, data.Items.Count);
        }

        public void Shutdown()
        {
            try { SaveNow((long)System.Environment.TickCount); } catch { }
            try { TrySetSprintEnabled(true); } catch { }
            Logger.Debug("Survival system shut down (H={0:F0} T={1:F0} F={2:F0}).", _stats.Hunger, _stats.Thirst, _stats.Fatigue);
        }

        public void RestoreHunger(double amount = 100) { _stats.Hunger = SurvivalStats.Clamp01(_stats.Hunger + amount); }
        public void RestoreThirst(double amount = 100) { _stats.Thirst = SurvivalStats.Clamp01(_stats.Thirst + amount); }
        public void RestoreFatigue(double amount = 100) { _stats.Fatigue = SurvivalStats.Clamp01(_stats.Fatigue - amount); }
        public void HealAll() { _stats.Hunger = 100; _stats.Thirst = 100; _stats.Fatigue = 0; _stats.Blood = 100; }

        private static double Clamp01(double v) => v < 0 ? 0 : v > 100 ? 100 : v;

        private double TryGetNativeStamina()
        {
            try
            {
                var p = Game.Player;
                if (p != null) return p.RemainingSprintStamina;
            }
            catch { }
            try
            {
                int pid = Function.Call<int>(Hash.PLAYER_ID);
                float s = Function.Call<float>(Hash.GET_PLAYER_SPRINT_STAMINA_REMAINING, pid);
                if (!float.IsNaN(s)) return s;
            }
            catch { }
            return double.NaN;
        }

        private void TryRestoreStamina(double amount)
        {
            try
            {
                int pid = Function.Call<int>(Hash.PLAYER_ID);
                Function.Call(Hash.RESTORE_PLAYER_STAMINA, pid, (float)amount);
            }
            catch (Exception ex) { Logger.Debug("Stamina restore failed: {0}", ex.Message); }
        }

        private void TrySetSprintEnabled(bool enabled)
        {
            try
            {
                int pid = Function.Call<int>(Hash.PLAYER_ID);
                Function.Call(Hash.SET_PLAYER_SPRINT, pid, enabled);
            }
            catch (Exception ex) { Logger.Debug("Set sprint failed: {0}", ex.Message); }
        }
    }
}
