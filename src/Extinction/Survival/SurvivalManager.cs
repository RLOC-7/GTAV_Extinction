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
        public const int MaxStoredWeaponAmmo = 9999;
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

        /// <summary>Expõe a instância mutável de EquipmentSlots para sistemas que precisam equipar/desequipar itens (ex.: inventario de veiculo).</summary>
        public EquipmentSlots EquipmentSlotsInstance => _equipmentSlots;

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
            if (IsEquipmentItem(id))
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

        private string _baseSavePath;
        private string _savePath;
        private string _activeCharacterKey = Core.CharacterProfilePolicy.DefaultKey;
        private bool _profileLoaded;
        private Ped _activePed;
        private int _activePedHandle = -1;
        private Dictionary<string, int> _lastArsenalSnapshot = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        private int _lastArmorSnapshot = -1;
        private long _lastSaveMs;
        private readonly Dictionary<string, double> _weaponDurability = new Dictionary<string, double>(StringComparer.OrdinalIgnoreCase);
        private double _durabilityWearPerShot = WeaponDurabilityPolicy.WearPerShotStandard;
        private double _durabilityWearPerShotHeavy = WeaponDurabilityPolicy.WearPerShotHeavy;
        private double _durabilityRepairPerKit = WeaponDurabilityPolicy.RepairPerKit;
        private int _durabilityRepairScrapCost = WeaponDurabilityPolicy.RepairScrapCost;
        private int _durabilityRepairMetalCost = WeaponDurabilityPolicy.RepairMetalCost;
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
                RespawnRandom = cfg.GetBool("Survival", "RespawnRandom", true),
                DeathRespawnCooldownMs = Math.Max(0, cfg.GetInt("Survival", "DeathRespawnCooldownMs", 3000))
            };

            _backpackVisualEnabled = cfg.GetBool("Survival", "BackpackVisualEnabled", true);
            _backpackParachuteTint = cfg.GetInt("Survival", "BackpackParachuteTint", -1);
            _backpackVisualComponent = cfg.GetInt("Survival", "BackpackVisualComponent", -1);
            _backpackVisualDrawable = cfg.GetInt("Survival", "BackpackVisualDrawable", -1);
            _backpackVisualTexture = Math.Max(0, cfg.GetInt("Survival", "BackpackVisualTexture", 0));
            _backpackVisualAutoDetect = cfg.GetBool("Survival", "BackpackVisualAutoDetect", false);
            _vestVisualEnabled = cfg.GetBool("Survival", "VestVisualEnabled", true);
            _vestVisualComponent = cfg.GetInt("Survival", "VestVisualComponent", -1);
            _vestVisualDrawable = cfg.GetInt("Survival", "VestVisualDrawable", -1);
            _vestVisualTexture = Math.Max(0, cfg.GetInt("Survival", "VestVisualTexture", 0));
            _vestVisualAutoDetect = cfg.GetBool("Survival", "VestVisualAutoDetect", true);

            _baseMaxPerItem = cfg.GetInt("Loot", "MaxPerItem", 99);
            RefreshBackpackCapacity();

            _safeHealPerSec = Math.Max(0, cfg.GetDouble("SafeArea", "HealPerSec", 1.4));
            _safeCombatGraceMs = Math.Max(0, cfg.GetInt("SafeArea", "CombatGraceMs", 10000));

            _durabilityWearPerShot = Math.Max(0, cfg.GetDouble("WeaponDurability", "WearPerShot", WeaponDurabilityPolicy.WearPerShotStandard));
            _durabilityWearPerShotHeavy = Math.Max(0, cfg.GetDouble("WeaponDurability", "WearPerShotHeavy", WeaponDurabilityPolicy.WearPerShotHeavy));
            _durabilityRepairPerKit = Math.Max(0, cfg.GetDouble("WeaponDurability", "RepairPerKit", WeaponDurabilityPolicy.RepairPerKit));
            _durabilityRepairScrapCost = Math.Max(0, cfg.GetInt("WeaponDurability", "RepairScrapCost", WeaponDurabilityPolicy.RepairScrapCost));
            _durabilityRepairMetalCost = Math.Max(0, cfg.GetInt("WeaponDurability", "RepairMetalCost", WeaponDurabilityPolicy.RepairMetalCost));

            var configPath = cfg.FilePath;
            _baseSavePath = !string.IsNullOrEmpty(configPath) ? System.IO.Path.Combine(System.IO.Path.GetDirectoryName(configPath), "extinction_save.ini") : null;
            _savePath = _baseSavePath;
            ResetStatsToDefaults();
            var initialPlayer = GamePlayer.TryGetPed();
            if (initialPlayer != null && initialPlayer.Exists() && !GamePlayer.IsSwitchInProgress())
            {
                EnsureCharacterProfile(initialPlayer, System.Environment.TickCount, isLiveSwitch: false);
            }
            else
            {
                MarkSaved((long)System.Environment.TickCount);
            }

            Logger.Info("Survival system initialized (char={0}, enabled={1}, fatigue={2}, hunger={3:F3}/s, thirst={4:F3}/s, regenBoost={5:F1}).",
                _activeCharacterKey, _config.Enabled, _config.FatigueMode, _config.HungerDrainPerSec, _config.ThirstDrainPerSec, _config.StaminaRegenBoost);
        }

        public void Tick()
        {
            if (!_config.Enabled) return;
            if (GamePlayer.IsSwitchInProgress()) return;

            var nowMs = (long)Environment.TickCount;
            bool firstTick = _firstTick;
            if (firstTick) { _firstTick = false; _lastTickMs = nowMs; }

            double deltaSec = firstTick ? 0 : Core.GameClock.ElapsedMs(nowMs, _lastTickMs) / 1000.0;
            _lastTickMs = nowMs;
            if (!firstTick && (deltaSec <= 0 || deltaSec > 5.0)) deltaSec = 1.0;

            var player = GamePlayer.TryGetPed(_context.Logger);
            if (player == null || !player.Exists()) return;

            EnsureCharacterProfile(player, nowMs, isLiveSwitch: _profileLoaded);

            try
            {
                if (player.IsDead)
                {
                    if (!_wasDead)
                    {
                        _wasDead = true;
                        Logger.Debug("Player death detected; awaiting native respawn (hospital). Effects will be applied after the player is alive again.");
                    }

                    // Nao mexer no player enquanto a tela de Wasted / carregamento
                    // do hospital estiver ativa. Isso evita carregamento infinito
                    // causado por REVIVE_INJURED_PED ou teleporte durante a
                    // transicao de morte do GTA V Story Mode.
                    return;
                }
            }
            catch { return; }

            // Player vivo. Se estava marcado como morto, acabou de renascer
            // naturalmente (hospital). Aplicar efeitos de ressurreicao agora,
            // ja fora da tela de carregamento.
            if (_wasDead)
            {
                _wasDead = false;
                ApplyPostRespawnEffects(player, nowMs);
                return;
            }
            if (!_arsenalMigrationInitialized)
            {
                _pendingArsenal = MigrateUnequippedArsenal(SnapshotArsenal(player));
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
                SyncBackpackVisual(player);
                SyncVestVisual(player);
                _lastArsenalSnapshot = SnapshotArsenal(player);
                try { _lastArmorSnapshot = Math.Max(0, Math.Min(100, player.Armor)); } catch { }
            }
            if (_pendingArmorRestore >= 0)
            {
                try
                {
                    player.Armor = Math.Max(0, Math.Min(100, _pendingArmorRestore));
                    _lastArmorSnapshot = player.Armor;
                }
                catch { }
                _pendingArmorRestore = -1;
            }
            TryAutoReloadIfEmpty(player);
            if (Core.GameClock.ElapsedMs(nowMs, _lastPosSaveMs) > 30000)
            {
                _lastPosSaveMs = nowMs;
                SaveSpawnPosition(player);
                CaptureEquippedWeaponLoadouts(player);
                if (ArsenalFingerprint(SnapshotArsenal(player)) != _savedArsenalFp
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
            double capacityKg = EffectiveCapacityKg;
            bool overencumbered = capacityKg > 0 && weightKg > capacityKg;
            if (overencumbered != _wasOverencumbered)
            {
                _wasOverencumbered = overencumbered;
                Logger.Info("Encumbrance changed: over={0} weight={1:F1}/{2:F1}kg", overencumbered, weightKg, capacityKg);
            }
            if (overencumbered)
            {
                try { Function.Call(Hash.SET_PLAYER_SPRINT, Function.Call<int>(Hash.PLAYER_ID), false); } catch { }
                // Dreno extra de fadiga proporcional ao excesso de peso.
                double overload = weightKg / capacityKg - 1.0;
                drainScale *= 1.0 + overload;
            }

            double nativeStamina = double.NaN;
            // Dreno de fome/sede/fadiga sempre pela política pura: respeita drainScale (sobrepeso)
            // e aplica clamp 0-100, independentemente do modo de fadiga.
            SurvivalPolicy.ApplyDrains(_stats, _config, deltaSec, isMoving, isSprinting, isWalking, isRunning, _stats.InfectionStage, drainScale);
            if (!double.IsNaN(nativeStamina))
            {
                _stats.Fatigue = SurvivalPolicy.ResolveFatigue(FatigueMode.Native, nativeStamina, _stats.Fatigue);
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
            double bleedChance = _config.BleedChance;
            double infectChance = _config.InfectionChance;
            try
            {
                if (_progressionManager == null) _progressionManager = _context.Services.Resolve<Progression.ProgressionManager>();
                if (_progressionManager != null)
                {
                    bleedChance *= _progressionManager.BleedChanceScale;
                    infectChance *= _progressionManager.InfectionChanceScale;
                }
            }
            catch { }

            if (BleedPolicy.TryGrantBleed(bleedRoll, bleedChance))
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
            else if (PlayerInfectionPolicy.ShouldInfect(infectRoll, infectChance, _stats.IsImmune, _stats.InfectionStage))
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

        public double StrengthSkillBonus()
        {
            try
            {
                if (_progressionManager == null) _progressionManager = _context.Services.Resolve<Progression.ProgressionManager>();
                return _progressionManager != null ? _progressionManager.SkillBonus(Progression.SkillId.Combat) : 0.0;
            }
            catch { return 0.0; }
        }

        public int BackpackBonus => _backpackBonus;

        /// <summary>True quando a mochila está equipada no slot do personagem.</summary>
        public bool IsBackpackEquipped => _equipmentSlots.IsEquipped(EquipmentSlotType.Backpack);

        /// <summary>Capacidade de peso efetiva (base + mochila equipada + bônus + Força até 150 kg).</summary>
        public double EffectiveCapacityKg => InventoryWeight.CapacityKg(_backpackBonus, IsBackpackEquipped, StrengthSkillBonus());

        /// <summary>True quando o colete está equipado no slot do personagem.</summary>
        public bool IsVestEquipped => _equipmentSlots.IsEquipped(EquipmentSlotType.Vest);

        private void RefreshBackpackCapacity()
        {
            _inventory.MaxPerItem = InventoryWeight.MaxPerItem(_baseMaxPerItem, _backpackBonus, IsBackpackEquipped);
            try
            {
                var p = GamePlayer.TryGetPed();
                SyncBackpackVisual(p);
                SyncVestVisual(p);
            }
            catch { }
        }

        private const uint GadgetParachuteHash = 0xFBAB5776; // GADGET_PARACHUTE
        private bool _backpackVisualEnabled = true;
        private int _backpackParachuteTint = -1;
        private int _backpackVisualComponent = -1;
        private int _backpackVisualDrawable = -1;
        private int _backpackVisualTexture;
        private bool _backpackVisualAutoDetect = false;
        private bool _parachuteBagGiven;
        private int _backpackPedHandle = -1;
        private bool _backpackComponentApplied;
        private int _appliedBagComponent = -1;
        private int _savedBagDrawable = -1;
        private int _savedBagTexture;
        private int _savedBagPalette;

        private bool _vestVisualEnabled = true;
        private int _vestVisualComponent = -1;
        private int _vestVisualDrawable = -1;
        private int _vestVisualTexture;
        private bool _vestVisualAutoDetect = true;
        private bool _vestComponentApplied;
        private int _appliedVestComponent = -1;
        private int _vestPedHandle = -1;
        private int _savedVestDrawable = -1;
        private int _savedVestTexture;
        private int _savedVestPalette;
        private bool _vestMissingWarned;
        private bool _backpackMissingWarned;
        private int _loggedVisualPedHandle = -1;
        private int _pendingArmorRestore = -1;
        private bool _wasOverencumbered;

        private void LogPedVisualCapabilities(Ped player, PlayerPedKind kind)
        {
            if (player == null || !player.Exists() || _loggedVisualPedHandle == player.Handle) return;
            _loggedVisualPedHandle = player.Handle;
            try
            {
                int c5 = Function.Call<int>(Hash.GET_NUMBER_OF_PED_DRAWABLE_VARIATIONS, player, 5);
                int c7 = Function.Call<int>(Hash.GET_NUMBER_OF_PED_DRAWABLE_VARIATIONS, player, 7);
                int c8 = Function.Call<int>(Hash.GET_NUMBER_OF_PED_DRAWABLE_VARIATIONS, player, 8);
                int c9 = Function.Call<int>(Hash.GET_NUMBER_OF_PED_DRAWABLE_VARIATIONS, player, 9);
                int c11 = Function.Call<int>(Hash.GET_NUMBER_OF_PED_DRAWABLE_VARIATIONS, player, 11);
                Logger.Info("Ped visual slots (kind={0}, hash={1}): comp5={2}, comp7={3}, comp8={4}, comp9={5}, comp11={6}.",
                    kind, player.Model.Hash, c5, c7, c8, c9, c11);
            }
            catch { }
        }

        private void SyncBackpackVisual(Ped player)
        {
            if (!_backpackVisualEnabled || !IsBackpackEquipped || player == null || !player.Exists() || player.IsDead)
            {
                RemoveBackpackVisual(player);
                return;
            }

            if (_backpackPedHandle != -1 && _backpackPedHandle != player.Handle)
                RemoveBackpackVisual(null);

            var kind = DetectPlayerPedKind(player);
            LogPedVisualCapabilities(player, kind);
            var sel = Core.PedVisualPolicy.ResolveBackpack(kind, _backpackVisualComponent, _backpackVisualDrawable, _backpackVisualTexture);

            // Never overwrite an active vest component on the same slot.
            if (_vestComponentApplied && _appliedVestComponent == sel.Component)
            {
                if (!_backpackMissingWarned)
                {
                    _backpackMissingWarned = true;
                    Logger.Debug("Backpack visual skipped because vest already occupies component {0}.", sel.Component);
                }
                return;
            }

            // Try the configured drawable first.
            bool applied = TryApplyBackpackVisual(player, kind, sel);

            // Auto-detect: if configured drawable invalid, scan for a valid one on the same component.
            if (!applied && _backpackVisualAutoDetect)
            {
                int count = 0;
                try
                {
                    count = Function.Call<int>(Hash.GET_NUMBER_OF_PED_DRAWABLE_VARIATIONS, player, sel.Component);
                }
                catch { }
                for (int d = 0; d < count && d < 50; d++)
                {
                    if (d == _backpackVisualDrawable) continue; // already tried
                    var trial = new PedComponentSelection(sel.Component, d, sel.Texture);
                    if (TryApplyBackpackVisual(player, kind, trial))
                    {
                        applied = true;
                        Logger.Info("Backpack visual auto-detect: found valid drawable {0} for {1} (comp={2}).",
                            d, kind, sel.Component);
                        break;
                    }
                }
            }

            // Fallback: try drawable 0 (no bag) so we don't leave the ped in a half-applied state.
            if (!applied && _backpackVisualDrawable != 0)
            {
                var fallback = new PedComponentSelection(sel.Component, 0, sel.Texture);
                applied = TryApplyBackpackVisual(player, kind, fallback);
                if (applied)
                {
                    Logger.Info("Backpack visual: configured drawable {0} invalid for {1}; fell back to drawable 0.",
                        _backpackVisualDrawable, kind);
                }
            }

            if (!applied)
            {
                Logger.Warning("Backpack visual: could not apply any drawable for {0} (comp={1}, draw={2}). " +
                    "Set BackpackVisualAutoDetect=true to scan for a valid drawable, or adjust BackpackVisualDrawable manually.",
                    kind, sel.Component, sel.Drawable);
            }

            // Also ensure the vanilla parachute gadget is equipped when using Freemode or tint.
            if (kind == Core.PlayerPedKind.Freemode || _backpackParachuteTint >= 0)
            {
                try
                {
                    bool hasParachute = Function.Call<bool>(Hash.HAS_PED_GOT_WEAPON, player, (uint)WeaponHash.Parachute, false);
                    if (!hasParachute)
                    {
                        Function.Call(Hash.GIVE_WEAPON_TO_PED, player, (uint)WeaponHash.Parachute, 1, false, false);
                        _parachuteBagGiven = true;
                    }
                    bool gadgetEquipped = false;
                    try { gadgetEquipped = Function.Call<bool>(Hash.GET_IS_PED_GADGET_EQUIPPED, player, GadgetParachuteHash); } catch { }
                    if (!gadgetEquipped)
                        Function.Call(Hash.SET_PED_GADGET, player, GadgetParachuteHash, true);
                    _backpackPedHandle = player.Handle;

                    if (_backpackParachuteTint >= 0 && _backpackParachuteTint <= 13)
                    {
                        int playerId = Function.Call<int>(Hash.PLAYER_ID);
                        Function.Call(Hash.SET_PLAYER_PARACHUTE_PACK_TINT_INDEX, playerId, _backpackParachuteTint);
                    }
                }
                catch (Exception ex)
                {
                    Logger.Debug("Vanilla parachute bag apply failed: {0}", ex.Message);
                }
            }
        }

        /// <summary>
        /// Attempts to apply a backpack component variation. Returns true when successfully applied.
        /// Saves the current variation so it can be restored on RemoveBackpackVisual.
        /// </summary>
        private bool TryApplyBackpackVisual(Ped player, Core.PlayerPedKind kind, PedComponentSelection sel)
        {
            if (!sel.IsValid) return false;

            try
            {
                int count = Function.Call<int>(Hash.GET_NUMBER_OF_PED_DRAWABLE_VARIATIONS, player, sel.Component);
                if (sel.Drawable >= count) return false;
                if (!Function.Call<bool>(Hash.IS_PED_COMPONENT_VARIATION_VALID, player, sel.Component, sel.Drawable, sel.Texture, 0))
                    return false;

                _savedBagDrawable = Function.Call<int>(Hash.GET_PED_DRAWABLE_VARIATION, player, sel.Component);
                _savedBagTexture = Function.Call<int>(Hash.GET_PED_TEXTURE_VARIATION, player, sel.Component);
                _savedBagPalette = Function.Call<int>(Hash.GET_PED_PALETTE_VARIATION, player, sel.Component);
                Function.Call(Hash.SET_PED_COMPONENT_VARIATION, player, sel.Component, sel.Drawable, sel.Texture, 0);
                _appliedBagComponent = sel.Component;
                _backpackComponentApplied = true;
                _backpackPedHandle = player.Handle;
                Logger.Info("Backpack visual applied: kind={0}, comp={1}, draw={2}, tex={3}.",
                    kind, sel.Component, sel.Drawable, sel.Texture);
                return true;
            }
            catch (Exception ex)
            {
                Logger.Debug("Backpack component variation failed: {0}", ex.Message);
                return false;
            }
        }

        private void RemoveBackpackVisual(Ped player)
        {
            if (_parachuteBagGiven)
            {
                try
                {
                    if (player != null && player.Exists())
                    {
                        try { Function.Call(Hash.SET_PED_GADGET, player, GadgetParachuteHash, false); } catch { }
                        if (Function.Call<bool>(Hash.HAS_PED_GOT_WEAPON, player, (uint)WeaponHash.Parachute, false))
                            Function.Call(Hash.REMOVE_WEAPON_FROM_PED, player, (uint)WeaponHash.Parachute);
                    }
                }
                catch { }
                _parachuteBagGiven = false;
            }

            // Always re-resolve the player so we don't depend on a possibly-stale reference.
            player = GamePlayer.TryGetPed();
            if (player == null || !player.Exists())
            {
                // Still clear internal state so next equip starts clean.
                _backpackComponentApplied = false;
                _appliedBagComponent = -1;
                _savedBagDrawable = -1;
                _savedBagTexture = -1;
                _savedBagPalette = -1;
                _backpackPedHandle = -1;
                return;
            }

            var kind = DetectPlayerPedKind(player);

            // Always clear the backpack component on unequip. Use the component that was
            // applied (or the configured/default one) and set drawable 0 to remove the bag.
            int comp;
            if (_appliedBagComponent >= 0)
            {
                comp = _appliedBagComponent;
            }
            else if (_backpackVisualComponent >= 0)
            {
                comp = _backpackVisualComponent;
            }
            else
            {
                comp = kind == Core.PlayerPedKind.Freemode ? 5 : 9;
            }

            try
            {
                // If we saved the original state, restore it; otherwise clear with drawable 0.
                if (_savedBagDrawable >= 0 && _appliedBagComponent >= 0)
                {
                    Function.Call(Hash.SET_PED_COMPONENT_VARIATION, player, comp,
                        _savedBagDrawable, _savedBagTexture, _savedBagPalette);
                }
                else
                {
                    int count = Function.Call<int>(Hash.GET_NUMBER_OF_PED_DRAWABLE_VARIATIONS, player, comp);
                    if (count > 0)
                    {
                        Function.Call(Hash.SET_PED_COMPONENT_VARIATION, player, comp, 0, 0, 0);
                    }
                }
            }
            catch { }

            _backpackComponentApplied = false;
            _appliedBagComponent = -1;
            _savedBagDrawable = -1;
            _savedBagTexture = -1;
            _savedBagPalette = -1;
            _backpackPedHandle = -1;
        }

        private void SyncVestVisual(Ped player)
        {
            if (!_vestVisualEnabled || !IsVestEquipped || player == null || !player.Exists() || player.IsDead)
            {
                RemoveVestVisual(player);
                return;
            }

            if (_vestPedHandle != -1 && _vestPedHandle != player.Handle)
                RemoveVestVisual(null);

            if (_vestComponentApplied) return;

            var kind = DetectPlayerPedKind(player);
            LogPedVisualCapabilities(player, kind);
            var sel = Core.PedVisualPolicy.ResolveVest(kind, _vestVisualComponent, _vestVisualDrawable, _vestVisualTexture);
            if (!sel.IsValid)
            {
                if (!_vestMissingWarned)
                {
                    _vestMissingWarned = true;
                    Logger.Info("Vest visual skipped on {0} (auto mode avoids Story Mode bag slot 9). Set [Survival] VestVisualComponent/VestVisualDrawable in extinction.ini to customize.", kind);
                }
                return;
            }

            // Never overwrite an active backpack component on the same slot.
            if (_backpackComponentApplied && _appliedBagComponent == sel.Component)
            {
                if (!_vestMissingWarned)
                {
                    _vestMissingWarned = true;
                    Logger.Debug("Vest visual skipped because backpack already occupies component {0}.", sel.Component);
                }
                return;
            }

            bool applied = TryApplyVestVisual(player, kind, sel);

            // Auto-detect: if configured drawable invalid, scan for a valid one on the same component.
            if (!applied && _vestVisualAutoDetect)
            {
                int count = 0;
                try
                {
                    count = Function.Call<int>(Hash.GET_NUMBER_OF_PED_DRAWABLE_VARIATIONS, player, sel.Component);
                }
                catch { }
                for (int d = 0; d < count && d < 50; d++)
                {
                    if (d == _vestVisualDrawable) continue; // already tried
                    var trial = new PedComponentSelection(sel.Component, d, sel.Texture);
                    if (TryApplyVestVisual(player, kind, trial))
                    {
                        applied = true;
                        Logger.Info("Vest visual auto-detect: found valid drawable {0} for {1} (comp={2}).",
                            d, kind, sel.Component);
                        break;
                    }
                }
            }

            if (!applied)
            {
                Logger.Warning("Vest visual: could not apply any drawable for {0} (comp={1}, draw={2}). " +
                    "Set VestVisualAutoDetect=true to scan for a valid drawable, or adjust VestVisualDrawable manually.",
                    kind, sel.Component, sel.Drawable);
            }
        }

        /// <summary>
        /// Attempts to apply a vest component variation. Returns true when successfully applied.
        /// Saves the current variation so it can be restored on RemoveVestVisual.
        /// </summary>
        private bool TryApplyVestVisual(Ped player, Core.PlayerPedKind kind, PedComponentSelection sel)
        {
            if (!sel.IsValid) return false;

            try
            {
                int count = Function.Call<int>(Hash.GET_NUMBER_OF_PED_DRAWABLE_VARIATIONS, player, sel.Component);
                if (sel.Drawable >= count) return false;
                if (!Function.Call<bool>(Hash.IS_PED_COMPONENT_VARIATION_VALID, player, sel.Component, sel.Drawable, sel.Texture, 0))
                    return false;

                _savedVestDrawable = Function.Call<int>(Hash.GET_PED_DRAWABLE_VARIATION, player, sel.Component);
                _savedVestTexture = Function.Call<int>(Hash.GET_PED_TEXTURE_VARIATION, player, sel.Component);
                _savedVestPalette = Function.Call<int>(Hash.GET_PED_PALETTE_VARIATION, player, sel.Component);
                Function.Call(Hash.SET_PED_COMPONENT_VARIATION, player, sel.Component, sel.Drawable, sel.Texture, 0);
                _appliedVestComponent = sel.Component;
                _vestComponentApplied = true;
                _vestPedHandle = player.Handle;
                Logger.Info("Vest visual applied: kind={0}, comp={1}, draw={2}, tex={3}.",
                    kind, sel.Component, sel.Drawable, sel.Texture);
                return true;
            }
            catch (Exception ex)
            {
                Logger.Debug("Vest component variation failed: {0}", ex.Message);
                return false;
            }
        }

        private void RemoveVestVisual(Ped player)
        {
            // Always re-resolve the player so we don't depend on a possibly-stale reference.
            player = GamePlayer.TryGetPed();
            if (player == null || !player.Exists())
            {
                // Still clear internal state so next equip starts clean.
                _vestComponentApplied = false;
                _appliedVestComponent = -1;
                _savedVestDrawable = -1;
                _savedVestTexture = -1;
                _savedVestPalette = -1;
                _vestPedHandle = -1;
                return;
            }

            var kind = DetectPlayerPedKind(player);

            // Always clear the vest component on unequip. Use the component that was
            // applied (or the configured/default one) and set drawable 0 to remove the vest.
            int comp;
            if (_appliedVestComponent >= 0)
            {
                comp = _appliedVestComponent;
            }
            else if (_vestVisualComponent >= 0)
            {
                comp = _vestVisualComponent;
            }
            else
            {
                comp = kind == Core.PlayerPedKind.Freemode ? 9 : 9;
            }

            try
            {
                // If we saved the original state, restore it; otherwise clear with drawable 0.
                if (_savedVestDrawable >= 0 && _appliedVestComponent >= 0)
                {
                    Function.Call(Hash.SET_PED_COMPONENT_VARIATION, player, comp,
                        _savedVestDrawable, _savedVestTexture, _savedVestPalette);
                }
                else
                {
                    int count = Function.Call<int>(Hash.GET_NUMBER_OF_PED_DRAWABLE_VARIATIONS, player, comp);
                    if (count > 0)
                    {
                        Function.Call(Hash.SET_PED_COMPONENT_VARIATION, player, comp, 0, 0, 0);
                    }
                }
            }
            catch { }

            _vestComponentApplied = false;
            _appliedVestComponent = -1;
            _savedVestDrawable = -1;
            _savedVestTexture = -1;
            _savedVestPalette = -1;
            _vestPedHandle = -1;
        }

        private static Core.PlayerPedKind DetectPlayerPedKind(Ped player)
        {
            return GamePlayer.DetectPedKind(player);
        }

        private static bool IsFreemodeModel(Ped player)
        {
            return DetectPlayerPedKind(player) == Core.PlayerPedKind.Freemode;
        }

        public bool IsEquipmentItem(string id)
        {
            return _equipmentSlots.Accepts(id);
        }

        public bool TryStoreWeaponAmmo(string weaponName, int ammo)
        {
            if (ammo <= 0) return false;
            string ammoId;
            if (Core.AmmoCaliberPolicy.IsCanonicalCaliber(weaponName))
            {
                ammoId = Core.AmmoCaliberPolicy.NormalizeAmmoId(weaponName);
            }
            else
            {
                if (!TryParseWeapon(weaponName, out var hash)
                    || !Core.WeaponPolicy.IsAmmoBearingWeapon(hash))
                    return false;
                string weaponId = Core.WeaponNames.ToId(Enum.GetName(typeof(WeaponHash), hash));
                if (string.IsNullOrEmpty(weaponId)) return false;
                ammoId = Core.AmmoCaliberPolicy.ResolveAmmoId(weaponId);
            }
            int current = _inventory.Get(ammoId);
            if (ammo > MaxStoredWeaponAmmo - current) return false;

            double newWeight = InventoryWeight.TotalKg(_inventory.Counts, _equipmentSlots.Slots)
                + ammo * InventoryWeight.UnitKg(ammoId);
            if (newWeight > EffectiveCapacityKg) return false;
            return _inventory.AddWithMaximum(ammoId, ammo, MaxStoredWeaponAmmo) == current + ammo;
        }

        public bool TryStoreWeaponLoot(string id, int ammo, out bool duplicate)
        {
            duplicate = false;
            if (!TryParseWeapon(id, out var hash) || hash == WeaponHash.Unarmed || hash == WeaponHash.Parachute) return false;

            string weaponId = Core.WeaponNames.ToId(Enum.GetName(typeof(WeaponHash), hash));
            if (string.IsNullOrEmpty(weaponId)) return false;
            if (!Core.WeaponPolicy.IsAmmoBearingWeapon(hash)) ammo = 0;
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
                    if (Core.WeaponPolicy.IsAmmoBearingWeapon(hash))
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
            string ammoId = Core.AmmoCaliberPolicy.ResolveAmmoId(weaponId);
            int currentWeaponCount = _inventory.Get(weaponId);
            int currentAmmo = _inventory.Get(ammoId);
            bool melee = !Core.WeaponPolicy.IsAmmoBearingWeapon(hash);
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
                migratePedWeapon ? double.MaxValue : EffectiveCapacityKg,
                out var plan))
                return false;

            duplicate = plan.Duplicate;

            if (plan.AddWeapon && _inventory.Add(weaponId, 1) != currentWeaponCount + 1)
                return false;
            if (plan.AddWeapon)
            {
                // Newly acquired weapons start at full durability.
                _weaponDurability[weaponId] = WeaponDurabilityPolicy.DefaultDurability;
            }
            if (plan.AmmoToStore > 0 && _inventory.AddWithMaximum(ammoId, plan.AmmoToStore, ammoLimit) != currentAmmo + plan.AmmoToStore)
            {
                if (plan.AddWeapon) _inventory.Consume(weaponId, 1);
                return false;
            }

            if (migratePedWeapon)
            {
                try
                {
                    RemovePedWeaponAndAmmo(player, hash);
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

        /// <summary>
        /// Remove a arma do ped e zera a munição apenas se nenhuma outra arma
        /// ainda equipada no ped compartilhar o mesmo pool de munição da engine
        /// GTA (evita zerar a munição de outra pistola/rifle/escopeta).
        /// </summary>
        public static void RemovePedWeaponAndAmmo(Ped player, WeaponHash hash)
        {
            if (player == null || !player.Exists()) return;
            try
            {
                uint ammoType = 0;
                try { ammoType = Function.Call<uint>(Hash.GET_PED_AMMO_TYPE_FROM_WEAPON, player, (uint)hash); } catch { }

                Function.Call(Hash.REMOVE_WEAPON_FROM_PED, player, (uint)hash);

                bool sharedWithAnother = false;
                if (ammoType != 0)
                {
                    foreach (WeaponHash other in PlayerWeaponHashes)
                    {
                        if (other == WeaponHash.Unarmed || other == hash || other == WeaponHash.Parachute) continue;
                        try
                        {
                            if (!Function.Call<bool>(Hash.HAS_PED_GOT_WEAPON, player, (uint)other, false)) continue;
                            uint otherType = Function.Call<uint>(Hash.GET_PED_AMMO_TYPE_FROM_WEAPON, player, (uint)other);
                            if (otherType == ammoType)
                            {
                                sharedWithAnother = true;
                                break;
                            }
                        }
                        catch { }
                    }
                }

                if (!sharedWithAnother)
                    Function.Call(Hash.SET_PED_AMMO, player, (uint)hash, 0);
            }
            catch { }
        }

        /// <summary>
        /// Move a munição de armas NÃO equipadas no ped para o inventário (AMMO:*),
        /// usando SET_PED_AMMO para manter conservação. NUNCA toca em armas
        /// equipadas nos slots do personagem (isso descarregaria as armas ao abrir
        /// o inventário do veículo).
        /// </summary>
        public void SyncPedAmmoToInventory()
        {
            var player = GamePlayer.TryGetPed();
            if (player == null || !player.Exists() || player.IsDead) return;

            foreach (WeaponHash hash in PlayerWeaponHashes)
            {
                if (!Core.WeaponPolicy.IsAmmoBearingWeapon(hash)) continue;
                try
                {
                    if (!Function.Call<bool>(Hash.HAS_PED_GOT_WEAPON, player, (uint)hash, false)) continue;
                    int pedAmmo = Math.Max(0, Function.Call<int>(Hash.GET_AMMO_IN_PED_WEAPON, player, (uint)hash));
                    if (pedAmmo <= 0) continue;

                    string itemId = Core.WeaponNames.ToId(Enum.GetName(typeof(WeaponHash), hash));
                    if (string.IsNullOrEmpty(itemId) || IsWeaponEquipped(itemId)) continue;

                    string ammoId = Core.AmmoCaliberPolicy.ResolveAmmoId(itemId);
                    int current = _inventory.Get(ammoId);
                    int added = _inventory.AddWithMaximum(ammoId, pedAmmo, MaxStoredWeaponAmmo) - current;
                    if (added > 0)
                        Function.Call(Hash.SET_PED_AMMO, player, (uint)hash, pedAmmo - added);
                }
                catch (Exception ex)
                {
                    Logger.Debug("Ammo sync failed for {0}: {1}", hash, ex.Message);
                }
            }
        }

        /// <summary>Total de munição do jogador para uma arma ou calibre (mochila + armas compatíveis no ped).</summary>
        public int GetPlayerAmmoTotal(string ammoId)
        {
            if (string.IsNullOrEmpty(ammoId)) return 0;
            string canonical = Core.AmmoCaliberPolicy.NormalizeAmmoId(ammoId);
            int total = _inventory.Get(canonical);
            var player = GamePlayer.TryGetPed();
            if (player == null || !player.Exists() || player.IsDead) return total;
            foreach (WeaponHash hash in PlayerWeaponHashes)
            {
                if (!Core.WeaponPolicy.IsAmmoBearingWeapon(hash)) continue;
                string wId = Core.WeaponNames.ToId(Enum.GetName(typeof(WeaponHash), hash));
                if (!Core.AmmoCaliberPolicy.MatchesCaliber(canonical, wId)) continue;
                try
                {
                    if (Function.Call<bool>(Hash.HAS_PED_GOT_WEAPON, player, (uint)hash, false))
                        total += Math.Max(0, Function.Call<int>(Hash.GET_AMMO_IN_PED_WEAPON, player, (uint)hash));
                }
                catch { }
            }
            return total;
        }

        /// <summary>
        /// Consome munição do jogador ao guardar no veículo: primeiro da mochila
        /// (AMMO:*) e, se ainda faltar, subtrai das armas compatíveis com o
        /// calibre no ped via SET_PED_AMMO.
        /// </summary>
        public int ConsumeAmmoFromPlayer(string ammoId, int count)
        {
            if (string.IsNullOrEmpty(ammoId) || count <= 0) return 0;
            string canonical = Core.AmmoCaliberPolicy.NormalizeAmmoId(ammoId);
            int consumed = Math.Min(count, _inventory.Get(canonical));
            if (consumed > 0) _inventory.Consume(canonical, consumed);

            int remaining = count - consumed;
            if (remaining <= 0) return consumed;

            var player = GamePlayer.TryGetPed();
            if (player == null || !player.Exists() || player.IsDead) return consumed;

            foreach (WeaponHash hash in PlayerWeaponHashes)
            {
                if (remaining <= 0) break;
                if (!Core.WeaponPolicy.IsAmmoBearingWeapon(hash)) continue;
                string wId = Core.WeaponNames.ToId(Enum.GetName(typeof(WeaponHash), hash));
                if (!Core.AmmoCaliberPolicy.MatchesCaliber(canonical, wId)) continue;
                try
                {
                    if (Function.Call<bool>(Hash.HAS_PED_GOT_WEAPON, player, (uint)hash, false))
                    {
                        int pedAmmo = Math.Max(0, Function.Call<int>(Hash.GET_AMMO_IN_PED_WEAPON, player, (uint)hash));
                        int fromPed = Math.Min(remaining, pedAmmo);
                        if (fromPed > 0)
                        {
                            Function.Call(Hash.SET_PED_AMMO, player, (uint)hash, pedAmmo - fromPed);
                            consumed += fromPed;
                            remaining -= fromPed;
                        }
                    }
                }
                catch (Exception ex)
                {
                    Logger.Debug("Could not subtract ammo from ped for {0}: {1}", canonical, ex.Message);
                }
            }
            return consumed;
        }

        /// <summary>
        /// Retorna uma cópia do último loadout salvo (pintura + acessórios)
        /// de uma arma, para preservar modificações ao mover entre mochila e veículo.
        /// </summary>
        public WeaponLoadoutSaveData GetWeaponLoadout(string weaponId)
        {
            if (string.IsNullOrEmpty(weaponId)) return null;
            if (!_weaponLoadouts.TryGetValue(weaponId, out var existing) || existing == null) return null;
            return new WeaponLoadoutSaveData
            {
                TintIndex = existing.TintIndex,
                Components = new List<uint>(existing.Components),
                Durability = existing.Durability
            };
        }

        /// <summary>
        /// Returns the current durability (0..100) of a weapon, or the default
        /// if the weapon is not tracked.
        /// </summary>
        public double GetWeaponDurability(string weaponId)
        {
            if (string.IsNullOrEmpty(weaponId)) return WeaponDurabilityPolicy.DefaultDurability;
            if (_weaponDurability.TryGetValue(weaponId, out var d)) return d;
            return WeaponDurabilityPolicy.DefaultDurability;
        }

        /// <summary>
        /// Whether a weapon can be used (durability > 0).
        /// </summary>
        public bool IsWeaponUsable(string weaponId)
        {
            return WeaponDurabilityPolicy.IsUsable(GetWeaponDurability(weaponId));
        }

        /// <summary>
        /// Applies wear to a weapon after a shot. Returns the new durability.
        /// </summary>
        public double WearWeapon(string weaponId, bool isHeavy)
        {
            if (string.IsNullOrEmpty(weaponId)) return WeaponDurabilityPolicy.DefaultDurability;
            var current = GetWeaponDurability(weaponId);
            var next = WeaponDurabilityPolicy.ComputeWear(weaponId, current, isHeavy);
            _weaponDurability[weaponId] = next;
            SaveNow(Environment.TickCount);
            return next;
        }

        /// <summary>
        /// Repairs a weapon consuming GunCleaner + scrap + metal. Returns the
        /// RepairResult with details of what was consumed.
        /// </summary>
        public RepairResult RepairWeapon(string weaponId)
        {
            var result = new RepairResult
            {
                CurrentDurability = GetWeaponDurability(weaponId),
                AvailableRepairKits = _inventory.Get("GunCleaner"),
                AvailableScrap = _inventory.Get("SCRAP"),
                AvailableMetal = _inventory.Get("METAL")
            };

            if (!WeaponDurabilityPolicy.IsUsable(result.CurrentDurability) && result.CurrentDurability <= 0)
            {
                // Even broken weapons can be repaired.
            }

            var repair = WeaponDurabilityPolicy.ComputeRepair(
                result.CurrentDurability,
                result.AvailableRepairKits,
                result.AvailableScrap,
                result.AvailableMetal);

            if (!repair.Success)
            {
                result.Success = false;
                result.Message = repair.Message;
                return result;
            }

            // Consume materials.
            if (!_inventory.Consume("GunCleaner", repair.KitsConsumed))
            {
                result.Success = false;
                result.Message = "Falha ao consumir limpa armas!";
                return result;
            }
            if (!_inventory.Consume("SCRAP", repair.ScrapConsumed))
            {
                // Rollback cleaner.
                _inventory.Add("GunCleaner", repair.KitsConsumed);
                result.Success = false;
                result.Message = "Sucata insuficiente para reparo!";
                return result;
            }
            if (!_inventory.Consume("METAL", repair.MetalConsumed))
            {
                // Rollback cleaner and scrap.
                _inventory.Add("GunCleaner", repair.KitsConsumed);
                _inventory.Add("SCRAP", repair.ScrapConsumed);
                result.Success = false;
                result.Message = "Metal insuficiente para reparo!";
                return result;
            }

            _weaponDurability[weaponId] = repair.ResultingDurability;
            SaveNow(Environment.TickCount);

            result.Success = true;
            result.ResultingDurability = repair.ResultingDurability;
            result.KitsConsumed = repair.KitsConsumed;
            result.ScrapConsumed = repair.ScrapConsumed;
            result.MetalConsumed = repair.MetalConsumed;
            result.Message = null;
            return result;
        }

        /// <summary>
        /// Registra tint/acessórios de uma arma recuperada do veículo para que
        /// sejam aplicados quando o jogador equipá-la a partir da mochila.
        /// </summary>
        public void RestoreWeaponLoadout(string weaponId, int tintIndex, IReadOnlyList<uint> components)
        {
            if (string.IsNullOrEmpty(weaponId)) return;
            var loadout = new WeaponLoadoutSaveData { TintIndex = tintIndex };
            if (components != null)
                foreach (uint c in components)
                    if (c != 0 && !loadout.Components.Contains(c))
                        loadout.Components.Add(c);
            _weaponLoadouts[weaponId] = loadout;
            SaveNow(Environment.TickCount);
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
                if (!IsWeaponUsable(id))
                {
                    Logger.Info("Trader: {0} is broken and cannot be equipped.", id);
                    Notify.Show("Arma quebrada! Repare antes de usar.");
                    Core.GameAudio.Error(_context.Configuration);
                    return false;
                }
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
                if (ammoApplied > 0 && !_inventory.Consume(Core.AmmoCaliberPolicy.ResolveAmmoId(id), ammoApplied))
                    Logger.Warning("Could not consume applied ammo for {0}.", id);
                if (id.Equals("VEST", StringComparison.OrdinalIgnoreCase))
                {
                    try
                    {
                        var player = GamePlayer.TryGetPed();
                        if (player != null && player.Exists() && !player.IsDead)
                            player.Armor = 100;
                    }
                    catch { }
                }
                RefreshBackpackCapacity();
                SaveNow(Environment.TickCount);
                return true;
            }

            _equipmentSlots.Unequip(slot);
            if (newlyGiven)
            {
                var player = GamePlayer.TryGetPed();
                if (player != null && player.Exists())
                {
                    try { RemovePedWeaponAndAmmo(player, weaponHash); }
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
            {
                if (itemId.Equals("VEST", StringComparison.OrdinalIgnoreCase))
                {
                    try
                    {
                        var player = GamePlayer.TryGetPed();
                        if (player != null && player.Exists() && !player.IsDead)
                            player.Armor = 0;
                    }
                    catch { }
                }
                RefreshBackpackCapacity();
                SaveNow(Environment.TickCount);
                return true;
            }

            _inventory.Consume(itemId, 1);
            return false;
        }

        private bool TryEquipPedWeapon(string itemId, WeaponHash hash, out bool newlyGiven, out int ammoApplied)
        {
            newlyGiven = false;
            ammoApplied = 0;
            var player = GamePlayer.TryGetPed();
            if (player == null || !player.Exists() || player.IsDead) return false;

            string ammoId = Core.AmmoCaliberPolicy.ResolveAmmoId(itemId);
            int storedAmmo = _inventory.Get(ammoId);
            bool alreadyOwned = false;
            try
            {
                alreadyOwned = Function.Call<bool>(Hash.HAS_PED_GOT_WEAPON, player, (uint)hash, false);
                newlyGiven = !alreadyOwned;
                int ammoBefore = alreadyOwned
                    ? Math.Max(0, Function.Call<int>(Hash.GET_AMMO_IN_PED_WEAPON, player, (uint)hash))
                    : 0;

                // Load only ONE magazine from the backpack reserve so reserve ammo
                // stays visible in the inventory (AMMO:<calibre>).
                int maxClip = GetMaxClipSize(player, hash, itemId);
                int toLoad = Core.AmmoClipPolicy.LoadMagazineAmount(ammoBefore, maxClip, storedAmmo);

                if (!alreadyOwned)
                    Function.Call(Hash.GIVE_WEAPON_TO_PED, player, (uint)hash, 0, false, true);
                Function.Call(Hash.SET_PED_AMMO, player, (uint)hash, ammoBefore + toLoad);

                if (!Function.Call<bool>(Hash.HAS_PED_GOT_WEAPON, player, (uint)hash, false))
                {
                    if (newlyGiven)
                        RemovePedWeaponAndAmmo(player, hash);
                    newlyGiven = false;
                    return false;
                }

                ApplyWeaponLoadout(player, hash, itemId);
                int ammoAfter = Math.Max(0, Function.Call<int>(Hash.GET_AMMO_IN_PED_WEAPON, player, (uint)hash));
                ammoApplied = Math.Max(0, Math.Min(toLoad, ammoAfter - ammoBefore));
                try { Function.Call(Hash.SET_CURRENT_PED_WEAPON, player, (uint)hash, true); }
                catch (Exception ex) { Logger.Warning("Could not select equipped weapon {0}: {1}", itemId, ex.Message); }
                return true;
            }
            catch (Exception ex)
            {
                if (newlyGiven)
                {
                    try { RemovePedWeaponAndAmmo(player, hash); }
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
                int tint = -1;
                try { tint = Function.Call<int>(Hash.GET_PED_WEAPON_TINT_INDEX, player, (uint)hash); } catch { }
                var loadout = new WeaponLoadoutSaveData { TintIndex = tint };
                var weapon = player.Weapons[hash];
                if (tint < 0)
                {
                    try { loadout.TintIndex = (int)weapon.Tint; } catch { }
                }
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
            if (loadout.TintIndex >= 0)
            {
                try { Function.Call(Hash.SET_PED_WEAPON_TINT_INDEX, player, (uint)hash, loadout.TintIndex); }
                catch (Exception ex) { Logger.Warning("Could not restore finish for {0}: {1}", itemId, ex.Message); }
            }
            foreach (uint componentHash in loadout.Components)
            {
                if (componentHash == 0) continue;
                try
                {
                    Function.Call(Hash.GIVE_WEAPON_COMPONENT_TO_PED, player, (uint)hash, componentHash);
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
                if (hash == WeaponHash.Unarmed || hash == WeaponHash.Parachute) continue;
                string itemId = Core.WeaponNames.ToId(Enum.GetName(typeof(WeaponHash), hash));
                if (string.IsNullOrEmpty(itemId) || IsWeaponEquipped(itemId)) continue;
                if (hash == WeaponHash.PipeBomb && _temporaryPipeBombActive)
                {
                    try
                    {
                        if (Function.Call<int>(Hash.GET_AMMO_IN_PED_WEAPON, player, (uint)hash) > 0) continue;
                        RemovePedWeaponAndAmmo(player, hash);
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

            string ammoId = Core.AmmoCaliberPolicy.ResolveAmmoId(itemId);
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
                    RemovePedWeaponAndAmmo(player, hash);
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
                SaveNow(Environment.TickCount);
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
            string ammoId = Core.AmmoCaliberPolicy.ResolveAmmoId(itemId);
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
                    RemovePedWeaponAndAmmo(player, hash);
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
            return TryEquipItem("BACKPACK");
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

        private int GetMaxClipSize(Ped player, WeaponHash hash, string weaponId)
        {
            try
            {
                int nativeClip = Function.Call<int>(Hash.GET_MAX_AMMO_IN_CLIP, player, (uint)hash, true);
                if (nativeClip > 0) return nativeClip;
            }
            catch { }
            return Core.AmmoClipPolicy.FallbackClipSize(weaponId);
        }

        private void TryAutoReloadIfEmpty(Ped player)
        {
            if (player == null || !player.Exists() || player.IsDead) return;
            try
            {
                var arg = new OutputArgument();
                Function.Call(Hash.GET_CURRENT_PED_WEAPON, player, arg, true);
                var held = (WeaponHash)arg.GetResult<uint>();
                if (!Core.WeaponPolicy.IsAmmoBearingWeapon(held)) return;
                int pedAmmo = Math.Max(0, Function.Call<int>(Hash.GET_AMMO_IN_PED_WEAPON, player, (uint)held));
                if (pedAmmo > 0) return;
                TryReloadHeldWeapon();
            }
            catch { }
        }

        /// <summary>
        /// Draws up to one magazine from the backpack reserve (AMMO:&lt;calibre&gt;)
        /// into the weapon currently held by the player and plays reload.
        /// Reserve ammo stays visible in the inventory.
        /// </summary>
        public bool TryReloadHeldWeapon()
        {
            var player = GamePlayer.TryGetPed();
            if (player == null || !player.Exists() || player.IsDead) return false;
            try
            {
                var arg = new OutputArgument();
                Function.Call(Hash.GET_CURRENT_PED_WEAPON, player, arg, true);
                var held = (WeaponHash)arg.GetResult<uint>();
                if (!Core.WeaponPolicy.IsAmmoBearingWeapon(held)) return false;

                string weaponId = Core.WeaponNames.ToId(Enum.GetName(typeof(WeaponHash), held));
                if (string.IsNullOrEmpty(weaponId)) return false;
                string ammoId = Core.AmmoCaliberPolicy.ResolveAmmoId(weaponId);
                int reserve = _inventory.Get(ammoId);
                if (reserve <= 0) return false;

                int pedAmmo = Math.Max(0, Function.Call<int>(Hash.GET_AMMO_IN_PED_WEAPON, player, (uint)held));
                int maxClip = GetMaxClipSize(player, held, weaponId);
                int toLoad = Core.AmmoClipPolicy.LoadMagazineAmount(pedAmmo, maxClip, reserve);
                if (toLoad <= 0) return false;

                Function.Call(Hash.SET_PED_AMMO, player, (uint)held, pedAmmo + toLoad);
                int ammoAfter = Math.Max(0, Function.Call<int>(Hash.GET_AMMO_IN_PED_WEAPON, player, (uint)held));
                int applied = Math.Max(0, Math.Min(toLoad, ammoAfter - pedAmmo));
                if (applied <= 0) return false;

                if (!_inventory.Consume(ammoId, applied))
                {
                    Logger.Warning("Reload applied to {0}, but inventory could not consume {1}.", weaponId, ammoId);
                    return false;
                }

                try { Function.Call(Hash.MAKE_PED_RELOAD, player); } catch { }
                Logger.Debug("Reloaded +{0} {1} into {2} (reserve={3}).", applied, ammoId, weaponId, _inventory.Get(ammoId));
                return true;
            }
            catch (Exception ex)
            {
                Logger.Debug("Reload held weapon failed: {0}", ex.Message);
                return false;
            }
        }

        /// <summary>
        /// Applies up to one magazine from inventoried ammo (AMMO:9MM, etc.)
        /// to a matching owned firearm (preferring the weapon held in hand).
        /// Remaining reserve stays visible in the backpack.
        /// </summary>
        public bool UseAmmo(string ammoId)
        {
            var player = GamePlayer.TryGetPed();
            if (player == null || !player.Exists() || player.IsDead) return false;
            if (string.IsNullOrEmpty(ammoId)) return false;

            string canonicalAmmoId = Core.AmmoCaliberPolicy.NormalizeAmmoId(ammoId);
            int have = 0;
            try { have = _inventory.Get(canonicalAmmoId); } catch { return false; }
            if (have <= 0)
            {
                try { have = _inventory.Get(ammoId); } catch { return false; }
                if (have <= 0) return false;
                canonicalAmmoId = ammoId;
            }

            WeaponHash targetHash = WeaponHash.Unarmed;
            string targetWeaponId = null;
            bool found = false;

            try
            {
                var arg = new OutputArgument();
                Function.Call(Hash.GET_CURRENT_PED_WEAPON, player, arg, true);
                var held = (WeaponHash)arg.GetResult<uint>();
                if (Core.WeaponPolicy.IsAmmoBearingWeapon(held))
                {
                    string heldId = Core.WeaponNames.ToId(Enum.GetName(typeof(WeaponHash), held));
                    if (Core.AmmoCaliberPolicy.MatchesCaliber(canonicalAmmoId, heldId))
                    {
                        targetHash = held;
                        targetWeaponId = heldId;
                        found = true;
                    }
                }
            }
            catch { }

            if (!found)
            {
                foreach (WeaponHash hash in PlayerWeaponHashes)
                {
                    if (!Core.WeaponPolicy.IsAmmoBearingWeapon(hash)) continue;
                    string wId = Core.WeaponNames.ToId(Enum.GetName(typeof(WeaponHash), hash));
                    if (!Core.AmmoCaliberPolicy.MatchesCaliber(canonicalAmmoId, wId)) continue;
                    try
                    {
                        if (Function.Call<bool>(Hash.HAS_PED_GOT_WEAPON, player, (uint)hash, false))
                        {
                            targetHash = hash;
                            targetWeaponId = wId;
                            found = true;
                            break;
                        }
                    }
                    catch { }
                }
            }

            if (!found)
            {
                Notify.Show("Equipe uma arma compativel (" + InventoryLabels.DisplayName(canonicalAmmoId) + ") antes de usar a municao.");
                return false;
            }

            int before;
            int after;
            try
            {
                before = Math.Max(0, Function.Call<int>(Hash.GET_AMMO_IN_PED_WEAPON, player, (uint)targetHash));
                int maxClip = GetMaxClipSize(player, targetHash, targetWeaponId);
                int toLoad = Core.AmmoClipPolicy.LoadMagazineAmount(before, maxClip, have);
                if (toLoad <= 0)
                {
                    Notify.Show("Pente ja esta cheio!");
                    return false;
                }
                Function.Call(Hash.SET_PED_AMMO, player, (uint)targetHash, before + toLoad);
                after = Math.Max(0, Function.Call<int>(Hash.GET_AMMO_IN_PED_WEAPON, player, (uint)targetHash));
            }
            catch { return false; }

            int applied = Math.Min(have, Math.Max(0, after - before));
            if (applied <= 0)
            {
                Notify.Show("A arma ja esta no limite de municao.");
                return false;
            }
            if (!_inventory.Consume(canonicalAmmoId, applied))
            {
                Logger.Warning("Ammo was applied to {0}, but inventory could not be updated.", targetHash);
                return false;
            }
            try { Function.Call(Hash.MAKE_PED_RELOAD, player); } catch { }
            Logger.Info("Magazine reloaded: +{0} {1} -> {2} (reserve={3}).", applied, canonicalAmmoId, targetHash, _inventory.Get(canonicalAmmoId));
            Notify.Show("+" + applied + " no pente (restam " + _inventory.Get(canonicalAmmoId) + ")");
            return true;
        }

        public static bool TryParseWeapon(string name, out WeaponHash hash)
        {
            string normalized = Core.WeaponNames.Normalize(name);
            if (normalized.Equals("SHOTGUN", StringComparison.OrdinalIgnoreCase))
            {
                hash = WeaponHash.PumpShotgun; // WEAPON_SHOTGUN (0x1D073A89) no SHVDN3
                return true;
            }
            if (Enum.TryParse<WeaponHash>(normalized, true, out hash)) return true;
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
            return TryEquipItem("VEST");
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

        private void ApplyPostRespawnEffects(Ped player, long nowMs)
        {
            try
            {
                // O jogador ja renasceu naturalmente (hospital). Nao chamamos
                // REVIVE_INJURED_PED aqui para evitar interferir na tela de
                // carregamento do GTA V Story Mode.
                player.Health = player.MaxHealth;
                player.Armor = 0;
                Game.Player.WantedLevel = 0;
            }
            catch (Exception ex) { Logger.Debug("Post-respawn heal failed: {0}", ex.Message); }

            CureAll();
            _ironUntilMs = 0;
            _vitUntilMs = 0;
            _ivTargetBlood = -1;

            if (_config.RespawnRandom)
            {
                TeleportToRandomLand(player, nowMs);
                Logger.Info("Respawned at random land (post-respawn).");
            }
            else
            {
                Logger.Info("Respawned at native hospital position (post-respawn).");
            }

            _spawnRestored = true;
            SaveNow(nowMs);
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

        private Dictionary<string, int> SnapshotArsenal(Ped targetPed = null)
        {
            var result = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            try
            {
                var player = targetPed ?? GamePlayer.TryGetPed();
                if (player == null || !player.Exists()) return result;
                foreach (WeaponHash hash in Enum.GetValues(typeof(WeaponHash)))
                {
                    try
                    {
                        if (hash == WeaponHash.Unarmed || hash == WeaponHash.Parachute) continue;
                        if (!Function.Call<bool>(Hash.HAS_PED_GOT_WEAPON, player, (uint)hash, false)) continue;
                        int ammo = 0;
                        try { ammo = Function.Call<int>(Hash.GET_AMMO_IN_PED_WEAPON, player, (uint)hash); } catch { }
                        string weaponId = Core.WeaponNames.ToId(Enum.GetName(typeof(WeaponHash), hash));
                        if (!string.IsNullOrEmpty(weaponId))
                            result[weaponId] = Math.Max(0, ammo);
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
                    if (!owned) Function.Call(Hash.GIVE_WEAPON_TO_PED, player, (uint)hash, 0, false, false);
                    // Negative sentinel means "preserve the live ped's current ammo"
                    // (e.g. old save whose [Arsenal] lacked WEAPON_ prefixes).
                    if (kv.Value >= 0)
                        Function.Call(Hash.SET_PED_AMMO, player, (uint)hash, kv.Value);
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
            if (!_profileLoaded || string.IsNullOrEmpty(_savePath)) return;
            if (Core.GameClock.ElapsedMs(nowMs, _lastSaveMs) < 5000) return;
            if (_inventory.Version == _savedInventoryVersion && VitalsSnapshot() == _savedVitals) return;
            SaveNow(nowMs);
        }

        private void SaveNow(long nowMs)
        {
            var player = _activePed != null && _activePed.Exists() ? _activePed : GamePlayer.TryGetPed();
            SaveNow(nowMs, player);
        }

        private void SaveNow(long nowMs, Ped pedForSnapshot)
        {
            if (!_profileLoaded || string.IsNullOrEmpty(_savePath)) return;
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
                if (pedForSnapshot != null && pedForSnapshot.Exists())
                    CaptureEquippedWeaponLoadouts(pedForSnapshot);

                var arsenal = _pendingArsenal != null
                    ? new Dictionary<string, int>(_pendingArsenal, StringComparer.OrdinalIgnoreCase)
                    : (pedForSnapshot != null && pedForSnapshot.Exists()
                        ? SnapshotArsenal(pedForSnapshot)
                        : new Dictionary<string, int>(_lastArsenalSnapshot, StringComparer.OrdinalIgnoreCase));

                long infectionLeft = _stats.InfectionStage == InfectionStage.None || _stats.InfectionStage == InfectionStage.Critical
                    ? -1
                    : Math.Max(0, -Core.GameClock.ElapsedMs(nowMs, _stats.InfectionStageUntilMs));
                int currentArmor = _pendingArmorRestore >= 0 ? _pendingArmorRestore : _lastArmorSnapshot;
                try
                {
                    if (pedForSnapshot != null && pedForSnapshot.Exists() && !pedForSnapshot.IsDead)
                        currentArmor = Math.Max(0, Math.Min(100, pedForSnapshot.Armor));
                }
                catch { }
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
                    _weaponLoadouts,
                    currentArmor));
                _lastArsenalSnapshot = arsenal;
                _lastArmorSnapshot = currentArmor;
                _savedArsenalFp = ArsenalFingerprint(arsenal);
                _savedWeaponLoadoutsFp = WeaponLoadoutsFingerprint(_weaponLoadouts);
                MarkSaved(nowMs);
            }
            catch (Exception ex) { Logger.Debug("Save failed: {0}", ex.Message); }
        }

        private void ResetStatsToDefaults()
        {
            var cfg = _context.Configuration;
            _stats = new SurvivalStats
            {
                Hunger = Clamp01(cfg.GetDouble("Survival", "InitialHunger", 100.0)),
                Thirst = Clamp01(cfg.GetDouble("Survival", "InitialThirst", 100.0)),
                Fatigue = Clamp01(cfg.GetDouble("Survival", "InitialFatigue", 0.0))
            };
        }

        private void ResetProfileState(bool skipInitialSpawnTeleport)
        {
            _inventory.Clear();
            _equipmentSlots.Restore(null);
            _quickSlots.Restore(null);
            _weaponLoadouts.Clear();
            _pendingWeaponRemovals.Clear();
            _weaponAuditWarnings.Clear();
            _scentTrail.Clear();
            _lastArsenalSnapshot.Clear();
            _lastArmorSnapshot = -1;
            _backpackBonus = 0;
            _spawn = null;
            _pendingArsenal = null;
            _pendingArmorRestore = -1;
            _arsenalMigrationInitialized = false;
            _weaponAuditInitialized = false;
            _spawnRestored = skipInitialSpawnTeleport;
            _wasDead = false;
            _ironUntilMs = 0;
            _ironNextTickMs = 0;
            _ivTargetBlood = -1;
            _vitUntilMs = 0;
            _grabLockUntilMs = 0;
            _damageCarry = 0;
            _lastPlayerHealth = -1f;
            _lastCombatMs = 0;
            _savedArsenalFp = string.Empty;
            _savedWeaponLoadoutsFp = string.Empty;
            _wasOverencumbered = false;
            _vestMissingWarned = false;
            ResetStatsToDefaults();
        }

        private void EnsureCharacterProfile(Ped player, long nowMs, bool isLiveSwitch)
        {
            if (player == null || !player.Exists()) return;
            string key = Core.CharacterProfilePolicy.KeyFor(GamePlayer.DetectPedKind(player));
            if (!_profileLoaded)
            {
                _activeCharacterKey = key;
                _activePed = player;
                _activePedHandle = player.Handle;
                _savePath = Core.CharacterProfilePolicy.ResolveSavePath(_baseSavePath, key);
                LoadProfileForCurrentCharacter(nowMs, isLiveSwitch: false);
                _profileLoaded = true;
                return;
            }

            if (string.Equals(_activeCharacterKey, key, StringComparison.OrdinalIgnoreCase))
            {
                _activePed = player;
                _activePedHandle = player.Handle;
                return;
            }

            Ped outgoingPed = (_activePed != null && _activePed.Exists() && _activePed.Handle != player.Handle)
                ? _activePed
                : null;
            if (outgoingPed != null)
            {
                try { RemoveBackpackVisual(outgoingPed); } catch { }
                try { RemoveVestVisual(outgoingPed); } catch { }
            }
            else
            {
                _parachuteBagGiven = false;
                _backpackComponentApplied = false;
                _appliedBagComponent = -1;
                _savedBagDrawable = -1;
                _backpackPedHandle = -1;
                _vestComponentApplied = false;
                _appliedVestComponent = -1;
                _savedVestDrawable = -1;
                _vestPedHandle = -1;
            }

            SaveNow(nowMs, outgoingPed);

            ResetProfileState(skipInitialSpawnTeleport: true);
            _activeCharacterKey = key;
            _activePed = player;
            _activePedHandle = player.Handle;
            _savePath = Core.CharacterProfilePolicy.ResolveSavePath(_baseSavePath, key);

            LoadProfileForCurrentCharacter(nowMs, isLiveSwitch: isLiveSwitch);

            Logger.Info("Survival switched to character '{0}' (save={1}).", key, _savePath ?? "(none)");
            try { Notify.Show("Perfil: " + Core.CharacterProfilePolicy.DisplayName(key)); } catch { }
        }

        private void LoadProfileForCurrentCharacter(long nowMs, bool isLiveSwitch)
        {
            bool hadSave = LoadSave();
            bool migratedFromLegacy = false;
            if (!hadSave && !string.IsNullOrEmpty(_baseSavePath)
                && !string.Equals(_savePath, _baseSavePath, StringComparison.OrdinalIgnoreCase))
            {
                bool targetExists = !string.IsNullOrEmpty(_savePath)
                    && (System.IO.File.Exists(_savePath) || System.IO.File.Exists(SaveFiles.BackupPath(_savePath)));
                bool legacyExists = System.IO.File.Exists(_baseSavePath)
                    || System.IO.File.Exists(SaveFiles.BackupPath(_baseSavePath));
                bool anyNamed = Core.CharacterProfilePolicy.AnyNamedProfileExists(_baseSavePath, System.IO.File.Exists);
                if (Core.CharacterProfilePolicy.ShouldFallbackToLegacy(targetExists, legacyExists, anyNamed))
                {
                    hadSave = LoadFromPath(_baseSavePath);
                    if (hadSave)
                    {
                        migratedFromLegacy = true;
                        Logger.Info("Migrated legacy survival save to character '{0}'.", _activeCharacterKey);
                    }
                }
            }

            if (!hadSave)
            {
                _inventory.Add("Bandage", _config.InitialBandages);
                _inventory.Add("Antibiotic", _config.InitialAntibiotics);
                RefreshBackpackCapacity();
            }

            if (isLiveSwitch)
                _spawnRestored = true;

            _profileLoaded = true;
            if (migratedFromLegacy)
                SaveNow(nowMs, null);
            MarkSaved(nowMs);
        }

        private bool LoadSave()
        {
            if (string.IsNullOrEmpty(_savePath)) return false;
            return LoadFromPath(_savePath);
        }

        private bool LoadFromPath(string path)
        {
            if (string.IsNullOrEmpty(path)) return false;
            if (Core.SaveFiles.TryReadText(path, out var text) && TryLoadText(text)) return true;
            if (Core.SaveFiles.TryReadBackupText(path, out var backup) && TryLoadText(backup))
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
            if (data.Armor >= 0) _pendingArmorRestore = data.Armor;
            // Restaura equipamentos ANTES de calcular capacidade/carregar itens:
            // a mochila equipada no slot libera +30 kg e +50 slots por item.
            _equipmentSlots.Restore(data.Equipment);
            RefreshBackpackCapacity();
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
                string itemKey = isAmmo ? Core.AmmoCaliberPolicy.NormalizeAmmoId(kv.Key) : kv.Key;
                int maximum = isAmmo ? MaxStoredWeaponAmmo : _inventory.MaxPerItem;
                int clamped = Math.Max(0, Math.Min(kv.Value, maximum));
                if (clamped > 0)
                {
                    if (isAmmo) _inventory.AddWithMaximum(itemKey, clamped, maximum);
                    else _inventory.Add(itemKey, clamped);
                }
                if (clamped != kv.Value) Logger.Debug("Save item clamped: {0} {1}->{2}.", itemKey, kv.Value, clamped);
            }
            _weaponLoadouts.Clear();
            foreach (var kv in data.WeaponLoadouts)
                _weaponLoadouts[kv.Key] = kv.Value;
            _quickSlots.Restore(data.QuickSlots);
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
                    string ammoId = Core.AmmoCaliberPolicy.ResolveAmmoId(itemId);
                    int existingAmmo = _inventory.Get(ammoId);
                    int ammoToStore = Core.WeaponPolicy.IsAmmoBearingWeapon(hash) ? Math.Max(0, weapon.Value) : 0;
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
                // Keep live ped ammo (-1 sentinel) when no saved [Arsenal] entry exists,
                // so reloading never wipes bullets down to 0.
                if (!restore.ContainsKey(slot.ItemId))
                    restore[slot.ItemId] = -1;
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
                        RemovePedWeaponAndAmmo(player, hash);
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
            // Both Backpack and Vest are now persistent equippable slots
            // (granting capacity/armor + visual equipment on the player).
        }

        public void Shutdown()
        {
            try { RemoveBackpackVisual(GamePlayer.TryGetPed()); } catch { }
            try { RemoveVestVisual(GamePlayer.TryGetPed()); } catch { }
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
