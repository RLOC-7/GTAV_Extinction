using System;
using System.Collections.Generic;
using Extinction.Core;
using Extinction.Loot;
using Extinction.UI;
using GTA;
using GTA.Native;
using GTA.UI;

namespace Extinction.Survival
{
    public sealed class SurvivalManager : IGameSystem, IFrequencyTickable
    {
        private const int MaxStoredWeaponAmmo = 9999;
        private static readonly WeaponHash[] PlayerWeaponHashes = (WeaponHash[])Enum.GetValues(typeof(WeaponHash));

        private readonly GameContext _context;
        private SurvivalConfig _config = new SurvivalConfig();
        private SurvivalStats _stats = new SurvivalStats();
        private long _lastTickMs;
        private bool _firstTick = true;
        private readonly System.Random _rng = new System.Random();
        private readonly Loot.Inventory _inventory = new Loot.Inventory();
        private readonly EquipmentSlots _equipmentSlots = new EquipmentSlots();
        private readonly QuickSlotBar _quickSlots = new QuickSlotBar();
        private readonly Dictionary<string, WeaponLoadoutSaveData> _weaponLoadouts =
            new Dictionary<string, WeaponLoadoutSaveData>(StringComparer.OrdinalIgnoreCase);

        public Loot.Inventory Inventory => _inventory;
        public IReadOnlyList<EquipmentSlot> EquipmentSlots => _equipmentSlots.Slots;

        public string GetQuickSlotItemId(int slotIndex) => _quickSlots.Get(slotIndex);

        public bool SetQuickSlot(int slotIndex, string itemId)
        {
            return _quickSlots.Assign(slotIndex, itemId, _inventory.Counts);
        }

        public bool ClearQuickSlot(int slotIndex)
        {
            return _quickSlots.Clear(slotIndex);
        }

        public bool UseQuickSlot(int slotIndex, long nowMs)
        {
            string itemId = _quickSlots.Get(slotIndex);
            return !string.IsNullOrEmpty(itemId) && UseInventoryItem(itemId, nowMs);
        }

        public bool UseInventoryItem(string id, long nowMs)
        {
            if (string.IsNullOrEmpty(id)) return false;
            if (id.StartsWith("AMMO:", StringComparison.OrdinalIgnoreCase))
                return UseAmmo(id);
            if (id.StartsWith("WEAPON_", StringComparison.OrdinalIgnoreCase))
                return TryEquipItem(id);
            if (IsEquipmentItem(id)
                && !id.Equals("BACKPACK", StringComparison.OrdinalIgnoreCase)
                && !id.Equals("VEST", StringComparison.OrdinalIgnoreCase))
                return TryEquipItem(id);

            switch (id.ToUpperInvariant())
            {
                case "CANNEDFOOD": return TryEat();
                case "WATERBOTTLE": return TryDrink();
                case "BANDAGE": return UseBandage(nowMs);
                case "ANTIBIOTIC": return UseAntibiotic(nowMs);
                case "MORPHINE": return UseMorphine();
                case "MEDKIT": return UseMedkit();
                case "SUPPRESSOR": return ApplySuppressor();
                case "SALINEBAG": return UseSalineBag();
                case "IRONTABLETS": return UseIron();
                case "DIRTYWATER": return TryDrinkDirty();
                case "EMPTYBOTTLE": return TryFillBottle();
                case "IVSALINEBAG": return UseIVSalineBag();
                case "MULTIVITAMIN": return UseMultivitamin();
                case "RAWMEAT": return TryEatRaw();
                case "COOKEDMEAT": return TryEatCooked();
                case "PIPEBOMB": return UsePipeBomb();
                case "BACKPACK": return UseBackpack();
                case "VEST": return UseVest();
                default: return false;
            }
        }

        private string _savePath;
        private long _lastSaveMs;
        private int _savedInventoryVersion = -1;
        private string _savedVitals = string.Empty;
        private Zones.ZoneManager _zoneManager;
        private Shelter.ShelterManager _shelterManager;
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
                InfectionChance = Math.Max(0, cfg.GetDouble("Survival", "InfectionChance", 0.25)),
                ImmunityChance = Math.Max(0, cfg.GetDouble("Survival", "ImmunityChance", 0.05)),
                ExposedMs = Math.Max(0, cfg.GetInt("Survival", "ExposedMs", 30000)),
                IncubatingMs = Math.Max(0, cfg.GetInt("Survival", "IncubatingMs", 60000)),
                SymptomaticMs = Math.Max(0, cfg.GetInt("Survival", "SymptomaticMs", 90000)),
                SymptomaticDamagePerSec = Math.Max(0, cfg.GetDouble("Survival", "SymptomaticDamagePerSec", 1.0)),
                CriticalDamagePerSec = Math.Max(0, cfg.GetDouble("Survival", "CriticalDamagePerSec", 4.0)),
                MorphineHealPercent = cfg.GetDouble("Survival", "MorphineHealPercent", 30.0),
                CriticalBlocksSprint = cfg.GetBool("Survival", "CriticalBlocksSprint", true),
                InitialBandages = cfg.GetInt("Survival", "InitialBandages", 1),
                InitialAntibiotics = cfg.GetInt("Survival", "InitialAntibiotics", 0),
                RespawnRandom = cfg.GetBool("Survival", "RespawnRandom", true)
            };

            _baseMaxPerItem = cfg.GetInt("Loot", "MaxPerItem", 99);
            _inventory.MaxPerItem = _baseMaxPerItem + _backpackBonus;

            _safeHealPerSec = Math.Max(0, cfg.GetDouble("SafeArea", "HealPerSec", 1.4));
            _safeCombatGraceMs = Math.Max(0, cfg.GetInt("SafeArea", "CombatGraceMs", 10000));

            var configPath = cfg.FilePath;
            _savePath = !string.IsNullOrEmpty(configPath) ? System.IO.Path.Combine(System.IO.Path.GetDirectoryName(configPath), "extinction_save.ini") : null;
            _stats = new SurvivalStats
            {
                Hunger = Clamp01(cfg.GetDouble("Survival", "InitialHunger", 100.0)),
                Thirst = Clamp01(cfg.GetDouble("Survival", "InitialThirst", 100.0)),
                Fatigue = Clamp01(cfg.GetDouble("Survival", "InitialFatigue", 0.0))
            };
            bool hadSave = LoadSave();
            if (!hadSave)
            {
                _inventory.Add("Bandage", _config.InitialBandages);
                _inventory.Add("Antibiotic", _config.InitialAntibiotics);
            }
            MarkSaved((long)System.Environment.TickCount);

            Logger.Info("Survival system initialized (enabled={0}, fatigue={1}, hunger={2:F3}/s, thirst={3:F3}/s, regenBoost={4:F1}).",
                _config.Enabled, _config.FatigueMode, _config.HungerDrainPerSec, _config.ThirstDrainPerSec, _config.StaminaRegenBoost);
        }

        public void Tick()
        {
            if (!_config.Enabled) return;

            var nowMs = (long)Environment.TickCount;
            bool firstTick = _firstTick;
            if (firstTick) { _firstTick = false; _lastTickMs = nowMs; }

            double deltaSec = firstTick ? 0 : Core.GameClock.ElapsedMs(nowMs, _lastTickMs) / 1000.0;
            _lastTickMs = nowMs;
            if (!firstTick && (deltaSec <= 0 || deltaSec > 5.0)) deltaSec = 1.0;

            var player = GamePlayer.TryGetPed(_context.Logger);
            if (player == null || !player.Exists()) return;

            try
            {
                if (player.IsDead)
                {
                    if (!_wasDead)
                    {
                        _wasDead = true;
                        InstantRespawn(player, nowMs);
                    }
                    return;
                }
            }
            catch { return; }
            _wasDead = false;
            if (!_arsenalMigrationInitialized)
            {
                _pendingArsenal = MigrateUnequippedArsenal(SnapshotArsenal());
                _savedArsenalFp = ArsenalFingerprint(_pendingArsenal);
                _arsenalMigrationInitialized = true;
            }
            if (!_spawnRestored)
            {
                _spawnRestored = true;
                TeleportToSavedSpawn(player);
            }
            RemoveMigratedArsenalWeapons(player);
            if (_pendingArsenal != null)
            {
                RestoreArsenal(player, _pendingArsenal);
                _pendingArsenal = null;
            }
            if (!_weaponAuditInitialized || Core.GameClock.ElapsedMs(nowMs, _lastWeaponAuditMs) >= 1000)
            {
                _weaponAuditInitialized = true;
                _lastWeaponAuditMs = nowMs;
                ReconcilePlayerWeapons(player);
            }
            if (Core.GameClock.ElapsedMs(nowMs, _lastPosSaveMs) > 30000)
            {
                _lastPosSaveMs = nowMs;
                SaveSpawnPosition(player);
                CaptureEquippedWeaponLoadouts(player);
                if (ArsenalFingerprint(SnapshotArsenal()) != _savedArsenalFp
                    || WeaponLoadoutsFingerprint(_weaponLoadouts) != _savedWeaponLoadoutsFp)
                    SaveNow(nowMs);
            }
            if (firstTick) return;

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

            double drainScale = SurvivalSkillScale();

            // Sobrecarga por peso: desacelera e cansa mais quando acima da capacidade.
            double weightKg = InventoryWeight.TotalKg(_inventory.Counts, _equipmentSlots.Slots);
            double capacityKg = InventoryWeight.CapacityKg(_backpackBonus);
            bool overencumbered = capacityKg > 0 && weightKg > capacityKg;
            if (overencumbered)
            {
                try { Function.Call(Hash.SET_PLAYER_SPRINT, Function.Call<int>(Hash.PLAYER_ID), false); } catch { }
                // Dreno extra de fadiga proporcional ao excesso de peso.
                double overload = weightKg / capacityKg - 1.0;
                drainScale *= 1.0 + overload;
            }

            double nativeStamina = double.NaN;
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
                // A stamina nativa do GTA vem em 0..1 ou 0..100; nunca reduzir a
                // regen por 100x só porque está no range 0..1. Usar scale 1.0
                // para ambos os formatos.
                double scale = 1.0;
                bool stuck = normStamina < 5.0;
                if ((!isSprinting && normStamina < 100) || stuck)
                {
                    bool wellFed = _stats.Hunger > 20 && _stats.Thirst > 20;
                    double rate = (wellFed && _config.StaminaRegenBoost > 0) ? _config.StaminaRegenBoost : 5.0;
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

            if (_stats.BleedStacks > 0 && Core.GameClock.ElapsedMs(nowMs, _lastScentMs) >= 2000)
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
            if (Core.GameClock.ElapsedMs(nowMs, _ironUntilMs) < 0 && _config.IronTickPercent > 0 && Core.GameClock.ElapsedMs(nowMs, _ironNextTickMs) >= 0)
            {
                _stats.Blood = SurvivalStats.Clamp01(_stats.Blood + _config.IronTickPercent);
                _ironNextTickMs = nowMs + _config.IronTickMs;
            }
            if (_ivTargetBlood >= 0)
            {
                if (_stats.Blood >= _ivTargetBlood) _ivTargetBlood = -1;
                else _stats.Blood = SurvivalStats.Clamp01(_stats.Blood + 3.0 * deltaSec);
            }
            if (!isMoving && !isSprinting && _stats.Blood < 100 && IsPlayerInSafeZone(player))
            {
                _stats.Blood = SurvivalStats.Clamp01(_stats.Blood + 1.0 * deltaSec);
            }

            bool grabbedNow = Core.GameClock.ElapsedMs(nowMs, _grabLockUntilMs) < 0;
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
                _damageCarry += dmgPerSec * deltaSec;
                int dmg = (int)_damageCarry;
                _damageCarry -= dmg;
                if (dmg > 0)
                {
                    try { Function.Call(Hash.APPLY_DAMAGE_TO_PED, player, dmg, false, false); } catch (Exception ex) { Logger.Debug("Survival damage failed: {0}", ex.Message); }
                }
            }
            else
            {
                _damageCarry = 0;
            }

            try
            {
                if (_lastPlayerHealth >= 0 && player.Health < _lastPlayerHealth) _lastCombatMs = nowMs;
                _lastPlayerHealth = player.Health;
                if (_safeHealPerSec > 0 && Core.GameClock.ElapsedMs(nowMs, _lastCombatMs) >= _safeCombatGraceMs && IsPlayerInSafeZone(player)
                    && player.Health < player.MaxHealth)
                {
                    player.Health = Math.Min(player.MaxHealth, (int)(player.Health + _safeHealPerSec * deltaSec + 0.5));
                }
            }
            catch (Exception ex) { Logger.Debug("Safe heal failed: {0}", ex.Message); }

            try { Function.Call(Hash.DISPLAY_RADAR, HasNavigation); } catch { }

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
                if (_shelterManager == null) _shelterManager = _context.Services.Resolve<Shelter.ShelterManager>();
                return _shelterManager != null && _shelterManager.IsInTentSafezone(pos);
            }
            catch { return false; }
        }

        public void ApplyBite()
        {
            ApplyBiteWithRolls(_rng.NextDouble(), _rng.NextDouble(), _rng.NextDouble(), (long)System.Environment.TickCount);
        }

        private double _damageCarry;

        public void ApplyBiteWithRolls(double bleedRoll, double infectRoll, double immunityRoll, long nowMs)
        {
            if (!_config.Enabled) return;
            if (BleedPolicy.TryGrantBleed(bleedRoll, _config.BleedChance))
            {
                if (BleedPolicy.AddStack(_stats.BleedExpiries, nowMs, _config.BleedDurationMs, _config.BleedMaxStacks))
                    Logger.Info("Bitten: bleeding (stacks={0}).", _stats.BleedStacks);
            }
            if (Core.GameClock.ElapsedMs(nowMs, _vitUntilMs) < 0)
            {
                Logger.Debug("Bite rolls: bleed={0:F2} infect={1:F2} immune={2:F2} (blocked by multivitamin, stage={3}).",
                    bleedRoll, infectRoll, immunityRoll, _stats.InfectionStage);
                Logger.Debug("Infection blocked by multivitamin.");
            }
            else if (PlayerInfectionPolicy.ShouldGrantImmunity(immunityRoll, _config.ImmunityChance, _stats.IsImmune, _stats.InfectionStage))
            {
                _stats.IsImmune = true;
                Notify.Show("Imune a infeccao!");
                Logger.Info("Bitten: immune (infection resisted).");
            }
            else if (PlayerInfectionPolicy.ShouldInfect(infectRoll, _config.InfectionChance, _stats.IsImmune, _stats.InfectionStage))
            {
                _stats.InfectionStage = InfectionStage.Exposed;
                _stats.InfectionStageUntilMs = nowMs + _config.ExposedMs;
                Logger.Info("Bitten: infected (exposed).");
            }
            else
            {
                Logger.Debug("Bite rolls: bleed={0:F2} infect={1:F2} immune={2:F2} (resisted, stage={3}).",
                    bleedRoll, infectRoll, immunityRoll, _stats.InfectionStage);
            }
        }

        private void UpdateInfection(long nowMs)
        {
            if (_stats.InfectionStage == InfectionStage.None || _stats.InfectionStage == InfectionStage.Critical) return;
            if (Core.GameClock.ElapsedMs(nowMs, _stats.InfectionStageUntilMs) < 0) return;
            _stats.InfectionStage = PlayerInfectionPolicy.NextStage(_stats.InfectionStage);
            long duration = PlayerInfectionPolicy.StageDurationMs(_stats.InfectionStage, _config.ExposedMs, _config.IncubatingMs, _config.SymptomaticMs);
            _stats.InfectionStageUntilMs = duration > 0 ? nowMs + duration : 0;
            Logger.Info("Infection progressed: {0}.", _stats.InfectionStage);
        }

        public int Bandages => _inventory.Get("Bandage");

        public int Antibiotics => _inventory.Get("Antibiotic");

        private void PlayAnim(string action)
        {
            try { PlayerAnims.TryPlay(GamePlayer.TryGetPed(), _context.Configuration, action); } catch { }
        }

        public void AddMedical(MedicalItem item, int count)
        {
            if (count <= 0) return;
            TryAddCapped(item == MedicalItem.Bandage ? "Bandage" : "Antibiotic", count);
        }

        public int TryAddCapped(string id, int count)
        {
            if (string.IsNullOrEmpty(id) || count <= 0) return 0;
            int room = _inventory.MaxPerItem - _inventory.Get(id);
            if (room <= 0)
            {
                Logger.Debug("Add capped: {0} full ({1}).", id, _inventory.MaxPerItem);
                return 0;
            }
            int added = Math.Min(room, count);
            _inventory.Add(id, added);
            if (added < count) Logger.Debug("Add capped: {0} +{1}/{2}.", id, added, count);
            return added;
        }

        public bool TryEat()
        {
            if (!_inventory.Consume("CannedFood")) return false;
            PlayAnim("Eat");
            Logger.Info("Ate canned food from inventory.");
            RestoreHunger(100);
            return true;
        }

        public bool TryDrink()
        {
            if (!_inventory.Consume("WaterBottle")) return false;
            PlayAnim("Drink");
            Logger.Info("Drank water bottle from inventory.");
            RestoreThirst(100);
            return true;
        }

        public bool UseBandage(long nowMs)
        {
            var player = GamePlayer.TryGetPed();
            bool hurt = player != null && player.Exists() && player.Health < player.MaxHealth;
            if (_stats.BleedStacks <= 0 && !hurt) return false;
            if (!_inventory.Consume("Bandage")) return false;
            PlayAnim("Heal");
            BleedPolicy.ExpireStacks(_stats.BleedExpiries, nowMs);
            BleedPolicy.RemoveStacks(_stats.BleedExpiries, 2);
            try
            {
                if (player != null && player.Exists() && !player.IsDead)
                    player.Health = Math.Min(player.MaxHealth, player.Health + 15);
            }
            catch { }
            Logger.Info("Bandage used (stacks={0}, left={1}).", _stats.BleedStacks, Bandages);
            return true;
        }

        public bool TryFillBottle()
        {
            var player = GamePlayer.TryGetPed();
            if (player == null || !player.Exists() || player.IsDead) return false;
            bool inWater = false;
            try { inWater = Function.Call<bool>(Hash.IS_ENTITY_IN_WATER, player); } catch { }
            if (!inWater)
            {
                Notify.Show("Entre na agua para encher!");
                return false;
            }
            if (!_inventory.Consume("EmptyBottle")) return false;
            if (_inventory.Get("DirtyWater") >= _inventory.MaxPerItem)
            {
                _inventory.Add("EmptyBottle", 1);
                Notify.Show("Mochila cheia!");
                return false;
            }
            PlayAnim("Drink");
            _inventory.Add("DirtyWater", 1);
            Logger.Info("Bottle filled with dirty water.");
            Notify.Show("Garrafa cheia de agua suja!");
            return true;
        }

        public bool UseAntibiotic(long nowMs)
        {
            if (_stats.InfectionStage == InfectionStage.None) return false;
            if (!_inventory.Consume("Antibiotic")) return false;
            PlayAnim("Heal");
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
                PlayAnim("Heal");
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

        public bool IsEquipmentItem(string id)
        {
            return _equipmentSlots.Accepts(id);
        }

        public bool TryStoreWeaponAmmo(string weaponName, int ammo)
        {
            if (ammo <= 0 || !TryParseWeapon(weaponName, out var hash)
                || hash == WeaponHash.Unarmed || Core.WeaponPolicy.IsMeleeWeapon(hash))
                return false;

            string weaponId = Core.WeaponNames.ToId(Enum.GetName(typeof(WeaponHash), hash));
            if (string.IsNullOrEmpty(weaponId)) return false;
            string ammoId = "AMMO:" + weaponId;
            int current = _inventory.Get(ammoId);
            if (ammo > MaxStoredWeaponAmmo - current) return false;

            double newWeight = InventoryWeight.TotalKg(_inventory.Counts, _equipmentSlots.Slots)
                + ammo * InventoryWeight.UnitKg(ammoId);
            if (newWeight > InventoryWeight.CapacityKg(_backpackBonus)) return false;
            return _inventory.AddWithMaximum(ammoId, ammo, MaxStoredWeaponAmmo) == current + ammo;
        }

        public bool TryStoreWeaponLoot(string id, int ammo, out bool duplicate)
        {
            duplicate = false;
            if (!TryParseWeapon(id, out var hash) || hash == WeaponHash.Unarmed) return false;

            string weaponId = Core.WeaponNames.ToId(Enum.GetName(typeof(WeaponHash), hash));
            if (string.IsNullOrEmpty(weaponId)) return false;
            if (Core.WeaponPolicy.IsMeleeWeapon(hash)) ammo = 0;
            else ammo = Math.Max(0, ammo);

            var player = GamePlayer.TryGetPed();
            if (player == null || !player.Exists() || player.IsDead) return false;

            bool ownedByPed;
            try { ownedByPed = Function.Call<bool>(Hash.HAS_PED_GOT_WEAPON, player, (uint)hash, false); }
            catch (Exception ex)
            {
                Logger.Warning("Could not check weapon ownership for {0}: {1}", weaponId, ex.Message);
                return false;
            }

            bool trackedWeapon = _inventory.Get(weaponId) > 0 || IsWeaponEquipped(weaponId);
            bool migratePedWeapon = ownedByPed && !IsWeaponEquipped(weaponId);
            WeaponLoadoutSaveData capturedLoadout = null;
            if (migratePedWeapon)
            {
                try
                {
                    capturedLoadout = CaptureWeaponLoadout(player, hash, weaponId);
                    if (capturedLoadout == null) return false;
                    if (!Core.WeaponPolicy.IsMeleeWeapon(hash))
                    {
                        int pedAmmo = Math.Max(0, Function.Call<int>(Hash.GET_AMMO_IN_PED_WEAPON, player, (uint)hash));
                        if (pedAmmo > int.MaxValue - ammo) return false;
                        ammo += pedAmmo;
                    }
                }
                catch (Exception ex)
                {
                    Logger.Warning("Could not read existing ammo for {0}: {1}", weaponId, ex.Message);
                    return false;
                }
            }

            bool hasWeapon = trackedWeapon;
            string ammoId = "AMMO:" + weaponId;
            int currentWeaponCount = _inventory.Get(weaponId);
            int currentAmmo = _inventory.Get(ammoId);
            bool melee = Core.WeaponPolicy.IsMeleeWeapon(hash);
            double currentWeight = InventoryWeight.TotalKg(_inventory.Counts, _equipmentSlots.Slots);
            int ammoLimit = migratePedWeapon ? MaxStoredWeaponAmmo : _inventory.MaxPerItem;
            if (!WeaponLootPolicy.TryCreatePlan(
                hasWeapon,
                melee,
                currentWeaponCount,
                currentAmmo,
                ammo,
                ammoLimit,
                currentWeight,
                migratePedWeapon ? double.MaxValue : InventoryWeight.CapacityKg(_backpackBonus),
                out var plan))
                return false;

            duplicate = plan.Duplicate;

            if (plan.AddWeapon && _inventory.Add(weaponId, 1) != currentWeaponCount + 1)
                return false;
            if (plan.AmmoToStore > 0 && _inventory.AddWithMaximum(ammoId, plan.AmmoToStore, ammoLimit) != currentAmmo + plan.AmmoToStore)
            {
                if (plan.AddWeapon) _inventory.Consume(weaponId, 1);
                return false;
            }

            if (migratePedWeapon)
            {
                try
                {
                    Function.Call(Hash.REMOVE_WEAPON_FROM_PED, player, (uint)hash);
                    if (Function.Call<bool>(Hash.HAS_PED_GOT_WEAPON, player, (uint)hash, false))
                    {
                        RollbackUnequipInventory(weaponId, ammoId, plan.AmmoToStore);
                        return false;
                    }
                }
                catch (Exception ex)
                {
                    RollbackUnequipInventory(weaponId, ammoId, plan.AmmoToStore);
                    Logger.Warning("Could not move existing weapon {0} into inventory: {1}", weaponId, ex.Message);
                    return false;
                }
                _weaponLoadouts[weaponId] = capturedLoadout;
            }

            return true;
        }

        public bool TryEquipItem(string id)
        {
            return TryEquipItem(id, -1);
        }

        public bool TryEquipItem(string id, int targetSlotIndex)
        {
            if (_inventory.Get(id) <= 0) return false;
            WeaponHash weaponHash = WeaponHash.Unarmed;
            bool isWeapon = id.StartsWith("WEAPON_", StringComparison.OrdinalIgnoreCase);
            if (isWeapon)
            {
                if (!TryParseWeapon(id, out weaponHash) || weaponHash == WeaponHash.Unarmed) return false;
                id = Core.WeaponNames.ToId(Enum.GetName(typeof(WeaponHash), weaponHash));
                if (IsWeaponEquipped(id)) return false;
            }

            int slot = targetSlotIndex == -1 ? _equipmentSlots.Equip(id) : -1;
            if (targetSlotIndex != -1 && _equipmentSlots.EquipInSlot(targetSlotIndex, id))
                slot = targetSlotIndex;
            if (slot < 0) return false;

            bool newlyGiven = false;
            int ammoApplied = 0;
            if (isWeapon && !TryEquipPedWeapon(id, weaponHash, out newlyGiven, out ammoApplied))
            {
                _equipmentSlots.Unequip(slot);
                return false;
            }

            if (_inventory.Consume(id, 1))
            {
                if (ammoApplied > 0 && !_inventory.Consume("AMMO:" + id, ammoApplied))
                    Logger.Warning("Could not consume applied ammo for {0}.", id);
                return true;
            }

            _equipmentSlots.Unequip(slot);
            if (newlyGiven)
            {
                var player = GamePlayer.TryGetPed();
                if (player != null && player.Exists())
                {
                    try { Function.Call(Hash.REMOVE_WEAPON_FROM_PED, player, (uint)weaponHash); }
                    catch (Exception ex) { Logger.Warning("Could not roll back weapon equip for {0}: {1}", id, ex.Message); }
                }
            }
            return false;
        }

        public bool TryUnequipItem(int slotIndex)
        {
            string itemId = _equipmentSlots.GetEquipped(slotIndex);
            if (string.IsNullOrEmpty(itemId)) return false;
            if (itemId.StartsWith("WEAPON_", StringComparison.OrdinalIgnoreCase))
                return TryUnequipWeapon(slotIndex, itemId);

            int current = _inventory.Get(itemId);
            if (current >= _inventory.MaxPerItem) return false;

            _inventory.Add(itemId, 1);
            if (_inventory.Get(itemId) != current + 1) return false;
            if (string.Equals(_equipmentSlots.Unequip(slotIndex), itemId, StringComparison.OrdinalIgnoreCase))
                return true;

            _inventory.Consume(itemId, 1);
            return false;
        }

        private bool TryEquipPedWeapon(string itemId, WeaponHash hash, out bool newlyGiven, out int ammoApplied)
        {
            newlyGiven = false;
            ammoApplied = 0;
            var player = GamePlayer.TryGetPed();
            if (player == null || !player.Exists() || player.IsDead) return false;

            string ammoId = "AMMO:" + itemId;
            int storedAmmo = _inventory.Get(ammoId);
            bool alreadyOwned = false;
            try
            {
                alreadyOwned = Function.Call<bool>(Hash.HAS_PED_GOT_WEAPON, player, (uint)hash, false);
                newlyGiven = !alreadyOwned;
                int ammoBefore = alreadyOwned
                    ? Math.Max(0, Function.Call<int>(Hash.GET_AMMO_IN_PED_WEAPON, player, (uint)hash))
                    : 0;

                if (alreadyOwned)
                {
                    if (storedAmmo > 0)
                        Function.Call(Hash.ADD_AMMO_TO_PED, player, (uint)hash, storedAmmo);
                }
                else
                {
                    Function.Call(Hash.GIVE_WEAPON_TO_PED, player, (uint)hash, storedAmmo, false, true);
                }

                if (!Function.Call<bool>(Hash.HAS_PED_GOT_WEAPON, player, (uint)hash, false))
                {
                    if (newlyGiven)
                        Function.Call(Hash.REMOVE_WEAPON_FROM_PED, player, (uint)hash);
                    newlyGiven = false;
                    return false;
                }

                ApplyWeaponLoadout(player, hash, itemId);
                int ammoAfter = Math.Max(0, Function.Call<int>(Hash.GET_AMMO_IN_PED_WEAPON, player, (uint)hash));
                ammoApplied = Math.Min(storedAmmo, Math.Max(0, ammoAfter - ammoBefore));
                try { Function.Call(Hash.SET_CURRENT_PED_WEAPON, player, (uint)hash, true); }
                catch (Exception ex) { Logger.Warning("Could not select equipped weapon {0}: {1}", itemId, ex.Message); }
                return true;
            }
            catch (Exception ex)
            {
                if (newlyGiven)
                {
                    try { Function.Call(Hash.REMOVE_WEAPON_FROM_PED, player, (uint)hash); }
                    catch (Exception rollbackEx) { Logger.Warning("Could not roll back failed weapon equip {0}: {1}", itemId, rollbackEx.Message); }
                }
                newlyGiven = false;
                Logger.Warning("Could not equip weapon {0}: {1}", itemId, ex.Message);
                return false;
            }
        }

        private WeaponLoadoutSaveData CaptureWeaponLoadout(Ped player, WeaponHash hash, string itemId)
        {
            try
            {
                var weapon = player.Weapons[hash];
                var loadout = new WeaponLoadoutSaveData { TintIndex = (int)weapon.Tint };
                var components = weapon.Components;
                for (int i = 0; i < components.Count; i++)
                {
                    var component = components[i];
                    if (component.Active)
                    {
                        uint componentHash = (uint)component.ComponentHash;
                        if (componentHash != 0 && !loadout.Components.Contains(componentHash))
                            loadout.Components.Add(componentHash);
                    }
                }
                return loadout;
            }
            catch (Exception ex)
            {
                Logger.Warning("Could not capture attachments for {0}: {1}", itemId, ex.Message);
                return null;
            }
        }

        private void ApplyWeaponLoadout(Ped player, WeaponHash hash, string itemId)
        {
            if (_weaponLoadouts.TryGetValue(itemId, out var loadout))
                ApplyWeaponLoadout(player, hash, itemId, loadout);
        }

        private void ApplyWeaponLoadout(Ped player, WeaponHash hash, string itemId, WeaponLoadoutSaveData loadout)
        {
            if (loadout == null) return;
            Weapon weapon;
            try
            {
                weapon = player.Weapons[hash];
            }
            catch (Exception ex)
            {
                Logger.Warning("Could not access weapon {0} to restore its attachments: {1}", itemId, ex.Message);
                return;
            }

            if (loadout.TintIndex >= 0)
            {
                try { weapon.Tint = (WeaponTint)loadout.TintIndex; }
                catch (Exception ex) { Logger.Warning("Could not restore finish for {0}: {1}", itemId, ex.Message); }
            }
            foreach (uint componentHash in loadout.Components)
            {
                try
                {
                    var component = weapon.Components[(WeaponComponentHash)componentHash];
                    if ((uint)component.ComponentHash != componentHash)
                    {
                        Logger.Warning("Saved attachment {0} is not compatible with {1}.", componentHash, itemId);
                        continue;
                    }
                    component.Active = true;
                }
                catch (Exception ex)
                {
                    Logger.Warning("Could not restore attachment {0} for {1}: {2}", componentHash, itemId, ex.Message);
                }
            }
        }

        private void CaptureEquippedWeaponLoadouts(Ped player)
        {
            if (player == null || !player.Exists()) return;
            foreach (var slot in _equipmentSlots.Slots)
            {
                string itemId = slot.ItemId;
                if (string.IsNullOrEmpty(itemId) || !itemId.StartsWith("WEAPON_", StringComparison.OrdinalIgnoreCase)
                    || !TryParseWeapon(itemId, out var hash))
                    continue;
                try
                {
                    if (!player.Weapons.HasWeapon(hash)) continue;
                    var loadout = CaptureWeaponLoadout(player, hash, itemId);
                    if (loadout != null) _weaponLoadouts[itemId] = loadout;
                }
                catch (Exception ex)
                {
                    Logger.Warning("Could not snapshot equipped weapon {0}: {1}", itemId, ex.Message);
                }
            }
        }

        private void ReconcilePlayerWeapons(Ped player)
        {
            if (player == null || !player.Exists()) return;
            foreach (WeaponHash hash in PlayerWeaponHashes)
            {
                if (hash == WeaponHash.Unarmed) continue;
                string itemId = Core.WeaponNames.ToId(Enum.GetName(typeof(WeaponHash), hash));
                if (string.IsNullOrEmpty(itemId) || IsWeaponEquipped(itemId)) continue;
                if (hash == WeaponHash.PipeBomb && _temporaryPipeBombActive)
                {
                    try
                    {
                        if (Function.Call<int>(Hash.GET_AMMO_IN_PED_WEAPON, player, (uint)hash) > 0) continue;
                        Function.Call(Hash.REMOVE_WEAPON_FROM_PED, player, (uint)hash);
                        _temporaryPipeBombActive = Function.Call<bool>(Hash.HAS_PED_GOT_WEAPON, player, (uint)hash, false);
                    }
                    catch (Exception ex)
                    {
                        if (_weaponAuditWarnings.Add(itemId))
                            Logger.Warning("Could not clear the used pipe bomb: {0}", ex.Message);
                    }
                    continue;
                }
                try
                {
                    if (!player.Weapons.HasWeapon(hash)) continue;
                    if (!TryStoreWeaponLoot(itemId, 0, out _))
                    {
                        if (_weaponAuditWarnings.Add(itemId))
                            Logger.Warning("Could not stow un-equipped player weapon {0}; it remains available until storage succeeds.", itemId);
                    }
                    else
                    {
                        _weaponAuditWarnings.Remove(itemId);
                    }
                }
                catch (Exception ex)
                {
                    if (_weaponAuditWarnings.Add(itemId))
                        Logger.Warning("Weapon audit failed for {0}: {1}", itemId, ex.Message);
                }
            }
        }

        private bool TryUnequipWeapon(int slotIndex, string itemId)
        {
            if (!TryParseWeapon(itemId, out var hash)) return false;
            var player = GamePlayer.TryGetPed();
            if (player == null || !player.Exists() || player.IsDead) return false;

            bool owned;
            int pedAmmo = 0;
            WeaponLoadoutSaveData capturedLoadout = null;
            try
            {
                owned = Function.Call<bool>(Hash.HAS_PED_GOT_WEAPON, player, (uint)hash, false);
                if (owned)
                {
                    pedAmmo = Math.Max(0, Function.Call<int>(Hash.GET_AMMO_IN_PED_WEAPON, player, (uint)hash));
                    capturedLoadout = CaptureWeaponLoadout(player, hash, itemId);
                    if (capturedLoadout == null) return false;
                }
            }
            catch (Exception ex)
            {
                Logger.Warning("Could not read equipped weapon {0}: {1}", itemId, ex.Message);
                return false;
            }

            string ammoId = "AMMO:" + itemId;
            int currentWeaponCount = _inventory.Get(itemId);
            int currentAmmoCount = _inventory.Get(ammoId);
            if (currentWeaponCount >= _inventory.MaxPerItem
                || pedAmmo > MaxStoredWeaponAmmo - currentAmmoCount)
                return false;

            _inventory.Add(itemId, 1);
            if (_inventory.Get(itemId) != currentWeaponCount + 1) return false;
            if (pedAmmo > 0 && _inventory.AddWithMaximum(ammoId, pedAmmo, MaxStoredWeaponAmmo) != currentAmmoCount + pedAmmo)
            {
                _inventory.Consume(itemId, 1);
                return false;
            }

            if (owned)
            {
                try
                {
                    Function.Call(Hash.REMOVE_WEAPON_FROM_PED, player, (uint)hash);
                    if (Function.Call<bool>(Hash.HAS_PED_GOT_WEAPON, player, (uint)hash, false))
                    {
                        RollbackUnequipInventory(itemId, ammoId, pedAmmo);
                        return false;
                    }
                }
                catch (Exception ex)
                {
                    RollbackUnequipInventory(itemId, ammoId, pedAmmo);
                    Logger.Warning("Could not remove equipped weapon {0}: {1}", itemId, ex.Message);
                    return false;
                }
            }

            if (string.Equals(_equipmentSlots.Unequip(slotIndex), itemId, StringComparison.OrdinalIgnoreCase))
            {
                if (capturedLoadout != null) _weaponLoadouts[itemId] = capturedLoadout;
                if (_pendingArsenal != null) _pendingArsenal.Remove(itemId);
                return true;
            }

            if (owned)
            {
                try
                {
                    Function.Call(Hash.GIVE_WEAPON_TO_PED, player, (uint)hash, pedAmmo, false, false);
                    ApplyWeaponLoadout(player, hash, itemId, capturedLoadout);
                }
                catch (Exception ex) { Logger.Warning("Could not restore weapon after unequip failure {0}: {1}", itemId, ex.Message); }
            }
            RollbackUnequipInventory(itemId, ammoId, pedAmmo);
            return false;
        }

        public bool TryDetachEquippedWeapon(string itemId, out int ammo)
        {
            ammo = 0;
            if (string.IsNullOrEmpty(itemId) || !TryParseWeapon(itemId, out var hash)) return false;

            int slotIndex = -1;
            for (int i = 0; i < _equipmentSlots.Count; i++)
            {
                if (string.Equals(_equipmentSlots.GetEquipped(i), itemId, StringComparison.OrdinalIgnoreCase))
                {
                    slotIndex = i;
                    break;
                }
            }
            if (slotIndex < 0) return false;

            var player = GamePlayer.TryGetPed();
            if (player == null || !player.Exists() || player.IsDead) return false;
            string ammoId = "AMMO:" + itemId;
            bool owned;
            int pedAmmo = 0;
            int storedAmmo = _inventory.Get(ammoId);
            WeaponLoadoutSaveData capturedLoadout = null;
            try
            {
                owned = Function.Call<bool>(Hash.HAS_PED_GOT_WEAPON, player, (uint)hash, false);
                if (owned)
                {
                    pedAmmo = Math.Max(0, Function.Call<int>(Hash.GET_AMMO_IN_PED_WEAPON, player, (uint)hash));
                    capturedLoadout = CaptureWeaponLoadout(player, hash, itemId);
                    if (capturedLoadout == null) return false;
                }
            }
            catch (Exception ex)
            {
                Logger.Warning("Could not read equipped weapon {0} for storage: {1}", itemId, ex.Message);
                return false;
            }
            if (pedAmmo > int.MaxValue - storedAmmo) return false;

            if (owned)
            {
                try
                {
                    Function.Call(Hash.REMOVE_WEAPON_FROM_PED, player, (uint)hash);
                    if (Function.Call<bool>(Hash.HAS_PED_GOT_WEAPON, player, (uint)hash, false))
                        return false;
                }
                catch (Exception ex)
                {
                    Logger.Warning("Could not remove equipped weapon {0} for storage: {1}", itemId, ex.Message);
                    return false;
                }
            }

            if (!string.Equals(_equipmentSlots.Unequip(slotIndex), itemId, StringComparison.OrdinalIgnoreCase))
            {
                if (owned)
                {
                    try
                    {
                        Function.Call(Hash.GIVE_WEAPON_TO_PED, player, (uint)hash, pedAmmo, false, false);
                        ApplyWeaponLoadout(player, hash, itemId, capturedLoadout);
                    }
                    catch (Exception ex) { Logger.Warning("Could not restore weapon {0} after storage failure: {1}", itemId, ex.Message); }
                }
                return false;
            }

            if (storedAmmo > 0 && !_inventory.Consume(ammoId, storedAmmo))
            {
                _equipmentSlots.EquipInSlot(slotIndex, itemId);
                if (owned)
                {
                    try
                    {
                        Function.Call(Hash.GIVE_WEAPON_TO_PED, player, (uint)hash, pedAmmo, false, false);
                        ApplyWeaponLoadout(player, hash, itemId, capturedLoadout);
                    }
                    catch (Exception ex) { Logger.Warning("Could not restore weapon {0} after inventory failure: {1}", itemId, ex.Message); }
                }
                return false;
            }

            if (capturedLoadout != null) _weaponLoadouts[itemId] = capturedLoadout;
            if (_pendingArsenal != null) _pendingArsenal.Remove(itemId);
            ammo = pedAmmo + storedAmmo;
            return true;
        }

        private void RollbackUnequipInventory(string itemId, string ammoId, int ammoAdded)
        {
            if (ammoAdded > 0) _inventory.Consume(ammoId, ammoAdded);
            _inventory.Consume(itemId, 1);
        }

        private bool IsWeaponEquipped(string itemId)
        {
            foreach (var slot in _equipmentSlots.Slots)
                if (!slot.IsEmpty && string.Equals(slot.ItemId, itemId, StringComparison.OrdinalIgnoreCase))
                    return true;
            return false;
        }

        public bool IsWeaponEquippedInSlot(string itemId)
        {
            return !string.IsNullOrEmpty(itemId) && IsWeaponEquipped(itemId);
        }

        public bool HasMap => _inventory.Get("Map") > 0;

        public bool HasGps => _inventory.Get("Gps") > 0;

        public bool HasNavigation => HasMap || HasGps;

        public bool UseBackpack()
        {
            if (_backpackBonus >= 200) return false;
            if (!_inventory.Consume("Backpack")) return false;
            _backpackBonus += 50;
            _inventory.MaxPerItem = _baseMaxPerItem + _backpackBonus;
            Logger.Info("Backpack used (cap={0}).", _inventory.MaxPerItem);
            return true;
        }

        private bool WorldInfectionOn()
        {
            try
            {
                var infection = _context.Services.Resolve<Zombies.Infection.InfectionManager>();
                return infection != null && infection.IsEnabled && infection.BiteTurnEnabled;
            }
            catch { return true; }
        }

        public bool TryDrinkDirty()
        {
            if (!_inventory.Consume("DirtyWater")) return false;
            PlayAnim("Drink");
            RestoreThirst(30);
            if (WorldInfectionOn())
                ApplyBiteWithRolls(1.0, _rng.NextDouble() < 0.15 ? 0.0 : 1.0, 1.0, (long)System.Environment.TickCount);
            Logger.Info("Drank dirty water.");
            return true;
        }

        public bool UseMedkit()
        {
            var player = GamePlayer.TryGetPed();
            if (player == null || !player.Exists() || player.IsDead) return false;
            if (player.Health >= player.MaxHealth && _stats.Blood >= 100 && _stats.BleedStacks <= 0) return false;
            if (!_inventory.Consume("Medkit")) return false;
            PlayAnim("Heal");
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
            PlayAnim("Heal");
            _stats.Blood = SurvivalStats.Clamp01(_stats.Blood + 50 * (1.0 + MedicalSkillBonus()));
            Logger.Info("Saline bag used (blood={0:F0}).", _stats.Blood);
            return true;
        }

        public bool UseIron()
        {
            long nowMs = System.Environment.TickCount;
            if (Core.GameClock.ElapsedMs(nowMs, _ironUntilMs) < 0) return false;
            if (!_inventory.Consume("IronTablets")) return false;
            PlayAnim("Eat");
            _ironUntilMs = nowMs + _config.IronDurationMs;
            _ironNextTickMs = nowMs + _config.IronTickMs;
            Logger.Info("Iron tablets taken (60s regen).");
            return true;
        }

        public bool UseIVSalineBag()
        {
            if (_stats.Blood >= 100) return false;
            if (!_inventory.Consume("IVSalineBag")) return false;
            PlayAnim("Heal");
            _ivTargetBlood = Math.Min(100, _stats.Blood + 50);
            Logger.Info("IV saline started (target={0:F0}).", _ivTargetBlood);
            return true;
        }

        public bool UseMultivitamin()
        {
            if (Core.GameClock.ElapsedMs(System.Environment.TickCount, _vitUntilMs) < 0) return false;
            if (!_inventory.Consume("Multivitamin")) return false;
            PlayAnim("Eat");
            _vitUntilMs = System.Environment.TickCount + 60000;
            Logger.Info("Multivitamin taken (60s immunity).");
            return true;
        }

        public bool TryEatRaw()
        {
            if (!_inventory.Consume("RawMeat")) return false;
            PlayAnim("Eat");
            RestoreHunger(30);
            if (WorldInfectionOn())
                ApplyBiteWithRolls(1.0, _rng.NextDouble() < 0.15 ? 0.0 : 1.0, 1.0, (long)System.Environment.TickCount);
            Logger.Info("Ate raw meat (risky).");
            return true;
        }

        public bool TryEatCooked()
        {
            if (!_inventory.Consume("CookedMeat")) return false;
            PlayAnim("Eat");
            RestoreHunger(100);
            Logger.Info("Ate cooked meat.");
            return true;
        }

        public bool UsePipeBomb()
        {
            var player = GamePlayer.TryGetPed();
            if (player == null || !player.Exists() || player.IsDead) return false;
            if (_inventory.Get("PipeBomb") <= 0) return false;
            try
            {
                if (!TryParseWeapon("WEAPON_PIPEBOMB", out var hash)) return false;
                bool owned = Function.Call<bool>(Hash.HAS_PED_GOT_WEAPON, player, (uint)hash, false);
                if (!owned) Function.Call(Hash.GIVE_WEAPON_TO_PED, player, (uint)hash, 1, false, true);
                else Function.Call(Hash.ADD_AMMO_TO_PED, player, (uint)hash, 1);
            }
            catch { return false; }
            _inventory.Consume("PipeBomb");
            _temporaryPipeBombActive = true;
            Logger.Info("Pipe bomb equipped.");
            return true;
        }

        /// <summary>
        /// Applies inventoried ammo (AMMO:WEAPON_*) to an owned, non-melee
        /// weapon. Makes crafted/stored ammo actually reload guns.
        /// </summary>
        public bool UseAmmo(string ammoId)
        {
            var player = GamePlayer.TryGetPed();
            if (player == null || !player.Exists() || player.IsDead) return false;
            if (string.IsNullOrEmpty(ammoId)) return false;
            string weaponName = ammoId.StartsWith("AMMO:", StringComparison.OrdinalIgnoreCase)
                ? ammoId.Substring(5).Trim()
                : ammoId.Trim();
            if (!TryParseWeapon(weaponName, out var hash)) return false;
            if (Core.WeaponPolicy.IsMeleeWeapon(hash)) return false;
            try
            {
                if (!Function.Call<bool>(Hash.HAS_PED_GOT_WEAPON, player, (uint)hash, false))
                {
                    Notify.Show("Equipe a arma correspondente antes de usar a municao.");
                    return false;
                }
            }
            catch { return false; }
            int have = 0;
            try { have = _inventory.Get(ammoId); } catch { return false; }
            if (have <= 0) return false;
            int before;
            int after;
            try
            {
                before = Math.Max(0, Function.Call<int>(Hash.GET_AMMO_IN_PED_WEAPON, player, (uint)hash));
                Function.Call(Hash.ADD_AMMO_TO_PED, player, (uint)hash, have);
                after = Math.Max(0, Function.Call<int>(Hash.GET_AMMO_IN_PED_WEAPON, player, (uint)hash));
            }
            catch { return false; }

            int applied = Math.Min(have, Math.Max(0, after - before));
            if (applied <= 0)
            {
                Notify.Show("A arma ja esta no limite de municao.");
                return false;
            }
            if (!_inventory.Consume(ammoId, applied))
            {
                Logger.Warning("Ammo was applied to {0}, but inventory could not be updated.", weaponName);
                return false;
            }
            Logger.Info("Ammo applied: +{0} {1}.", applied, weaponName);
            Notify.Show("+" + applied + " balas!");
            return true;
        }

        private static bool TryParseWeapon(string name, out WeaponHash hash)
        {
            if (Enum.TryParse<WeaponHash>(Core.WeaponNames.Normalize(name), true, out hash)) return true;
            if (uint.TryParse(name, out var raw)) { hash = (WeaponHash)raw; return true; }
            hash = default;
            return false;
        }

        public bool IronActive => Core.GameClock.ElapsedMs(System.Environment.TickCount, _ironUntilMs) < 0;

        private long _grabLockUntilMs;
        private bool _wasDead;
        private bool _spawnRestored;
        private bool _arsenalMigrationInitialized;
        private bool _temporaryPipeBombActive;
        private Dictionary<string, int> _pendingArsenal;
        private readonly List<string> _pendingWeaponRemovals = new List<string>();
        private readonly HashSet<string> _weaponAuditWarnings = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        private string _savedArsenalFp = string.Empty;
        private string _savedWeaponLoadoutsFp = string.Empty;
        private long _lastPosSaveMs;
        private long _lastWeaponAuditMs;
        private bool _weaponAuditInitialized;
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
                if (Core.GameClock.ElapsedMs(nowMs, drop.Ms) > 60000) continue;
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
            try { Notify.Show("Agarrado!"); } catch { }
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
                    Notify.Show("Arma incompativel ou sem arma!");
                    return false;
                }
                Function.Call(Hash.GIVE_WEAPON_COMPONENT_TO_PED, player, current, component);
                if (!Function.Call<bool>(Hash.HAS_PED_GOT_WEAPON_COMPONENT, player, current, component))
                {
                    Notify.Show("Arma incompativel ou sem arma!");
                    return false;
                }
                _inventory.Consume("Suppressor");
            }
            catch { return false; }
            Logger.Info("Suppressor attached.");
            Notify.Show("Silenciador instalado!");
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
            _vitUntilMs = 0;
            _ironUntilMs = 0;
            _ironNextTickMs = 0;
            _ivTargetBlood = -1;
        }

        private void InstantRespawn(Ped player, long nowMs)
        {
            try
            {
                Function.Call(Hash.REVIVE_INJURED_PED, player);
                player.Health = player.MaxHealth;
                player.Armor = 0;
                Game.Player.WantedLevel = 0;
            }
            catch (Exception ex) { Logger.Debug("Instant revive failed: {0}", ex.Message); }
            CureAll();
            _ironUntilMs = 0;
            _vitUntilMs = 0;
            _ivTargetBlood = -1;
            TeleportToRandomLand(player, nowMs);
            _spawnRestored = true; // já teleportou acima: pula o spawn salvo no próximo tick
            SaveNow(nowMs);
            Logger.Info("Respawned: vitals, bleeding and infection reset.");
            try { Notify.Show("Voce morreu - status resetados"); } catch { }
            Core.GameAudio.Error(_context.Configuration);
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
                    var clamped = Extinction.WorldGeometry.GroundClamp(ground.Value.X, ground.Value.Y, ground.Value.Z);
                    player.Position = new GTA.Math.Vector3(clamped.X, clamped.Y, clamped.Z);
                    Logger.Info("Respawned at random land {0}.", clamped);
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
                var p = player.Position;
                double dx = p.X - s.X;
                double dy = p.Y - s.Y;
                double dz = p.Z - s.Z;
                if (dx * dx + dy * dy + dz * dz < 4.0)
                {
                    Logger.Debug("Saved spawn skipped: already there.");
                    return;
                }
                var clamped = Extinction.WorldGeometry.GroundClamp(s.X, s.Y, s.Z);
                player.Position = new GTA.Math.Vector3(clamped.X, clamped.Y, clamped.Z);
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

        private Dictionary<string, int> SnapshotArsenal()
        {
            var result = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            try
            {
                var player = GamePlayer.TryGetPed();
                if (player == null || !player.Exists()) return result;
                foreach (WeaponHash hash in Enum.GetValues(typeof(WeaponHash)))
                {
                    try
                    {
                        if (hash == WeaponHash.Unarmed) continue;
                        if (!Function.Call<bool>(Hash.HAS_PED_GOT_WEAPON, player, (uint)hash, false)) continue;
                        int ammo = 0;
                        try { ammo = Function.Call<int>(Hash.GET_AMMO_IN_PED_WEAPON, player, (uint)hash); } catch { }
                        result[hash.ToString().ToUpperInvariant()] = Math.Max(0, ammo);
                    }
                    catch { }
                }
            }
            catch (Exception ex) { Logger.Debug("Arsenal snapshot failed: {0}", ex.Message); }
            return result;
        }

        private static string ArsenalFingerprint(Dictionary<string, int> arsenal)
        {
            if (arsenal == null || arsenal.Count == 0) return string.Empty;
            var keys = new List<string>(arsenal.Keys);
            keys.Sort(StringComparer.OrdinalIgnoreCase);
            var sb = new System.Text.StringBuilder();
            foreach (var k in keys) sb.Append(k).Append('=').Append(arsenal[k]).Append(';');
            return sb.ToString();
        }

        private static string WeaponLoadoutsFingerprint(Dictionary<string, WeaponLoadoutSaveData> loadouts)
        {
            if (loadouts == null || loadouts.Count == 0) return string.Empty;
            var keys = new List<string>(loadouts.Keys);
            keys.Sort(StringComparer.OrdinalIgnoreCase);
            var sb = new System.Text.StringBuilder();
            foreach (string key in keys)
            {
                var loadout = loadouts[key];
                if (loadout == null) continue;
                sb.Append(key).Append('=').Append(loadout.TintIndex).Append(':');
                var components = new List<uint>(loadout.Components);
                components.Sort();
                foreach (uint component in components)
                    sb.Append(component.ToString(System.Globalization.CultureInfo.InvariantCulture)).Append(',');
                sb.Append(';');
            }
            return sb.ToString();
        }

        private void RestoreArsenal(Ped player, Dictionary<string, int> arsenal)
        {
            if (player == null || !player.Exists() || arsenal == null || arsenal.Count == 0) return;
            int restored = 0;
            foreach (var kv in arsenal)
            {
                try
                {
                    if (!TryParseWeapon(kv.Key, out var hash)) continue;
                    bool owned = Function.Call<bool>(Hash.HAS_PED_GOT_WEAPON, player, (uint)hash, false);
                    if (!owned) Function.Call(Hash.GIVE_WEAPON_TO_PED, player, (uint)hash, Math.Max(0, kv.Value), false, false);
                    string itemId = Core.WeaponNames.ToId(Enum.GetName(typeof(WeaponHash), hash));
                    ApplyWeaponLoadout(player, hash, itemId);
                    restored++;
                }
                catch (Exception ex) { Logger.Debug("Arsenal restore failed for {0}: {1}", kv.Key, ex.Message); }
            }
            if (restored > 0) Logger.Info("Arsenal restored ({0} weapons).", restored);
        }

        private string VitalsSnapshot()
        {
            string spawnPart = _spawn.HasValue
                ? "|" + Math.Round(_spawn.Value.X, 0) + "," + Math.Round(_spawn.Value.Y, 0) + "," + Math.Round(_spawn.Value.Z, 0)
                : "|";
            string snapshot = Math.Round(_stats.Hunger, 1) + "|" + Math.Round(_stats.Thirst, 1) + "|" + Math.Round(_stats.Fatigue, 1)
                + "|" + Math.Round(_stats.Blood, 1) + "|" + _stats.BleedStacks + "|" + _stats.InfectionStage + "|" + _stats.IsImmune + "|" + _backpackBonus
                + spawnPart;
            for (int i = 0; i < QuickSlotBar.SlotCount; i++)
                snapshot += "|" + (_quickSlots.Get(i) ?? string.Empty);
            return snapshot;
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
            if (Core.GameClock.ElapsedMs(nowMs, _lastSaveMs) < 5000) return;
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
                var player = GamePlayer.TryGetPed();
                CaptureEquippedWeaponLoadouts(player);
                var arsenal = SnapshotArsenal();
                long infectionLeft = _stats.InfectionStage == InfectionStage.None || _stats.InfectionStage == InfectionStage.Critical
                    ? -1
                    : Math.Max(0, -Core.GameClock.ElapsedMs(nowMs, _stats.InfectionStageUntilMs));
                Core.SaveFiles.WriteAtomic(_savePath, SurvivalSave.Serialize(
                    _stats,
                    _inventory.Counts,
                    _backpackBonus,
                    sx,
                    sy,
                    sz,
                    hasSpawn,
                    arsenal,
                    infectionLeft,
                    _equipmentSlots.Snapshot(),
                    _quickSlots.Snapshot(),
                    _weaponLoadouts));
                _savedArsenalFp = ArsenalFingerprint(arsenal);
                _savedWeaponLoadoutsFp = WeaponLoadoutsFingerprint(_weaponLoadouts);
                MarkSaved(nowMs);
            }
            catch (Exception ex) { Logger.Debug("Save failed: {0}", ex.Message); }
        }

        private bool LoadSave()
        {
            if (string.IsNullOrEmpty(_savePath)) return false;
            if (Core.SaveFiles.TryReadText(_savePath, out var text) && TryLoadText(text)) return true;
            if (Core.SaveFiles.TryReadBackupText(_savePath, out var backup) && TryLoadText(backup))
            {
                Logger.Warning("Save file corrupt; loaded backup.");
                return true;
            }
            if (text != null || backup != null) Logger.Warning("Save corrupt and no backup; starting fresh.");
            return false;
        }

        private bool TryLoadText(string text)
        {
            if (!Core.SaveFiles.IsSupportedVersion(text))
            {
                Logger.Warning("Save version unsupported; skipping.");
                return false;
            }
            var data = new SurvivalSaveData();
            if (!SurvivalSave.TryParse(Core.SaveMigration.Migrate(text), data)) return false;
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
                : nowMs + (data.InfectionStageLeftMs > 0 ? data.InfectionStageLeftMs
                    : PlayerInfectionPolicy.StageDurationMs(data.InfectionStage, _config.ExposedMs, _config.IncubatingMs, _config.SymptomaticMs));
            foreach (var kv in data.Items)
            {
                bool isAmmo = kv.Key.StartsWith("AMMO:", StringComparison.OrdinalIgnoreCase);
                int maximum = isAmmo ? MaxStoredWeaponAmmo : _inventory.MaxPerItem;
                int clamped = Math.Max(0, Math.Min(kv.Value, maximum));
                if (clamped > 0)
                {
                    if (isAmmo) _inventory.AddWithMaximum(kv.Key, clamped, maximum);
                    else _inventory.Add(kv.Key, clamped);
                }
                if (clamped != kv.Value) Logger.Debug("Save item clamped: {0} {1}->{2}.", kv.Key, kv.Value, clamped);
            }
            _weaponLoadouts.Clear();
            foreach (var kv in data.WeaponLoadouts)
                _weaponLoadouts[kv.Key] = kv.Value;
            _quickSlots.Restore(data.QuickSlots);
            _equipmentSlots.Restore(data.Equipment);
            MigrateLegacyConsumableEquipment();
            if (data.HasSpawn) _spawn = new WorldPosition(data.SpawnX, data.SpawnY, data.SpawnZ);
            _pendingArsenal = MigrateUnequippedArsenal(data.Arsenal);
            _savedArsenalFp = ArsenalFingerprint(_pendingArsenal);
            _savedWeaponLoadoutsFp = WeaponLoadoutsFingerprint(_weaponLoadouts);
            _arsenalMigrationInitialized = (data.Arsenal != null && data.Arsenal.Count > 0)
                || _pendingArsenal.Count > 0;
            Logger.Info("Save loaded (H={0:F0} T={1:F0} F={2:F0} bleed={3}x infection={4} items={5}).",
                _stats.Hunger, _stats.Thirst, _stats.Fatigue, _stats.BleedStacks, _stats.InfectionStage, data.Items.Count);
            return true;
        }

        private Dictionary<string, int> MigrateUnequippedArsenal(IReadOnlyDictionary<string, int> savedArsenal)
        {
            var restore = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            if (savedArsenal != null)
            {
                foreach (var weapon in savedArsenal)
                {
                    if (!TryParseWeapon(weapon.Key, out var hash))
                    {
                        restore[weapon.Key] = weapon.Value;
                        continue;
                    }

                    string name = Enum.GetName(typeof(WeaponHash), hash);
                    string itemId = Core.WeaponNames.ToId(name);
                    if (string.IsNullOrEmpty(itemId))
                    {
                        restore[weapon.Key] = weapon.Value;
                        continue;
                    }

                    if (IsWeaponEquipped(itemId))
                    {
                        restore[itemId] = weapon.Value;
                        continue;
                    }

                    int existingWeaponCount = _inventory.Get(itemId);
                    string ammoId = "AMMO:" + itemId;
                    int existingAmmo = _inventory.Get(ammoId);
                    int ammoToStore = Core.WeaponPolicy.IsMeleeWeapon(hash) ? 0 : Math.Max(0, weapon.Value);
                    if ((existingWeaponCount == 0 && _inventory.MaxPerItem < 1)
                        || ammoToStore > MaxStoredWeaponAmmo - existingAmmo)
                    {
                        restore[weapon.Key] = weapon.Value;
                        Logger.Warning("Could not migrate saved weapon {0}; inventory limits would be exceeded.", itemId);
                        continue;
                    }

                    if (existingWeaponCount == 0 && _inventory.Add(itemId, 1) != 1)
                    {
                        restore[weapon.Key] = weapon.Value;
                        Logger.Warning("Could not migrate saved weapon {0} into inventory.", itemId);
                        continue;
                    }
                    if (ammoToStore > 0 && _inventory.AddWithMaximum(ammoId, ammoToStore, MaxStoredWeaponAmmo) != existingAmmo + ammoToStore)
                    {
                        if (existingWeaponCount == 0) _inventory.Consume(itemId, 1);
                        restore[weapon.Key] = weapon.Value;
                        Logger.Warning("Could not migrate saved ammo for {0} into inventory.", itemId);
                        continue;
                    }

                    _pendingWeaponRemovals.Add(itemId);
                    Logger.Info("Migrated saved weapon {0} to inventory.", itemId);
                }
            }

            foreach (var slot in _equipmentSlots.Slots)
            {
                if (slot.IsEmpty || !slot.ItemId.StartsWith("WEAPON_", StringComparison.OrdinalIgnoreCase))
                    continue;
                if (!restore.ContainsKey(slot.ItemId))
                    restore[slot.ItemId] = 0;
            }

            return restore;
        }

        private void RemoveMigratedArsenalWeapons(Ped player)
        {
            if (_pendingWeaponRemovals.Count == 0 || player == null || !player.Exists()) return;
            for (int i = _pendingWeaponRemovals.Count - 1; i >= 0; i--)
            {
                string itemId = _pendingWeaponRemovals[i];
                if (!TryParseWeapon(itemId, out var hash))
                {
                    _pendingWeaponRemovals.RemoveAt(i);
                    continue;
                }

                try
                {
                    if (Function.Call<bool>(Hash.HAS_PED_GOT_WEAPON, player, (uint)hash, false))
                        Function.Call(Hash.REMOVE_WEAPON_FROM_PED, player, (uint)hash);
                    if (!Function.Call<bool>(Hash.HAS_PED_GOT_WEAPON, player, (uint)hash, false))
                        _pendingWeaponRemovals.RemoveAt(i);
                }
                catch (Exception ex)
                {
                    Logger.Warning("Could not remove migrated weapon {0}: {1}", itemId, ex.Message);
                }
            }
        }

        private void MigrateLegacyConsumableEquipment()
        {
            int[] legacySlots = { (int)EquipmentSlotType.Vest, (int)EquipmentSlotType.Backpack };
            foreach (int slotIndex in legacySlots)
            {
                string itemId = _equipmentSlots.GetEquipped(slotIndex);
                if (string.IsNullOrEmpty(itemId)) continue;
                if (TryUnequipItem(slotIndex))
                    Logger.Info("Migrated legacy equipped item '{0}' back to inventory.", itemId);
                else
                    Logger.Warning("Could not migrate legacy equipped item '{0}' back to inventory.", itemId);
            }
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
