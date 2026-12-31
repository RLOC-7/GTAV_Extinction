using System;
using System.Collections.Generic;
using Extinction.Core;
using Extinction.UI;
using Extinction.Zombies;
using GTA;
using GTA.UI;

namespace Extinction.Progression
{
    public sealed class ProgressionManager : IGameSystem, IFrequencyTickable
    {
        private readonly GameContext _context;
        private readonly ProgressionState _state = new ProgressionState();
        private ProgressionConfig _config = new ProgressionConfig();
        private readonly HashSet<int> _aliveIds = new HashSet<int>();
        private readonly Random _rng = new Random();

        private ZombieManager _zombieManager;
        private Zones.ZoneManager _zoneManager;
        private Survivors.SurvivorManager _survivorManager;
        private Shelter.ShelterManager _shelterManager;

        private string _baseSavePath;
        private string _savePath;
        private string _activeCharacterKey = Core.CharacterProfilePolicy.DefaultKey;
        private bool _profileLoaded;
        private long _lastSaveMs;
        private string _savedSnapshot = string.Empty;
        private long _lastTickMs;
        private bool _firstTick = true;
        private double _survivalAccumSec;

        public ProgressionManager(GameContext context) { _context = context; }

        public TickFrequency TickFrequency => TickFrequency.Slow;

        public ProgressionState State => _state;

        public ProgressionConfig Config => _config;

        public double Difficulty => ProgressionPolicy.DifficultyMultiplier(_state.Level, _config.DifficultyScale, _config.DifficultyCap);

        public double SkillBonus(SkillId skill)
        {
            return ProgressionPolicy.SkillBonus(_state, _config, skill);
        }

        public int SkillPoints(SkillId skill)
        {
            if (_state.Skills.TryGetValue(skill.ToString(), out var points)) return Math.Max(0, points);
            return 0;
        }

        public double CraftDiscount()
        {
            return Math.Min(0.5, SkillPoints(SkillId.Engineering) * _config.SkillStep);
        }

        public float SenseRevealRadius => VanillaStatsPolicy.SenseRevealRadius(SkillPoints(SkillId.Senses), _config.SkillMax);

        public float LootSenseRadius => VanillaStatsPolicy.LootSenseRadius(SkillPoints(SkillId.Scavenging), _config.SkillMax);

        public double InfectionChanceScale => VanillaStatsPolicy.InfectionChanceScale(SkillBonus(SkillId.Medical));

        public double BleedChanceScale => VanillaStatsPolicy.BleedChanceScale(SkillBonus(SkillId.Medical));

        private int _syncedVanillaPedHandle = -1;

        private void SyncAllVanillaStats(Ped player)
        {
            if (player == null || !player.Exists()) return;
            var kind = GamePlayer.DetectPedKind(player);
            if (kind == PlayerPedKind.Other) return;
            foreach (SkillId skill in Enum.GetValues(typeof(SkillId)))
                ApplyVanillaStatForSkill(player, kind, skill);
            _syncedVanillaPedHandle = player.Handle;
        }

        private void ApplyVanillaStatForSkill(Ped player, PlayerPedKind kind, SkillId skill)
        {
            var stat = VanillaStatsPolicy.StatFor(skill);
            if (stat == VanillaStatType.None) return;
            string statName = VanillaStatsPolicy.StatName(kind, stat);
            if (string.IsNullOrEmpty(statName)) return;
            int points = SkillPoints(skill);
            if (points <= 0) return;

            try
            {
                int hash = Game.GenerateHash(statName);
                int target = VanillaStatsPolicy.TargetStatValue(points, _config.SkillMax);
                int current = 0;
                using (var outArg = new GTA.Native.OutputArgument())
                {
                    GTA.Native.Function.Call(GTA.Native.Hash.STAT_GET_INT, hash, outArg, -1);
                    current = outArg.GetResult<int>();
                }
                int merged = VanillaStatsPolicy.MergeVanillaStat(current, target);
                if (merged > current)
                {
                    GTA.Native.Function.Call(GTA.Native.Hash.STAT_SET_INT, hash, merged, true);
                    Logger.Debug("Vanilla stat synced: {0} {1} -> {2}", statName, current, merged);
                }
            }
            catch (Exception ex)
            {
                Logger.Debug("Vanilla stat sync failed for {0}: {1}", statName, ex.Message);
            }
        }

        private Logger Logger => _context.Logger;

        public void Initialize()
        {
            var cfg = _context.Configuration;
            _config = new ProgressionConfig
            {
                XpBase = Math.Max(1, cfg.GetInt("Progression", "XpBase", 100)),
                XpExponent = Math.Max(0.1, cfg.GetDouble("Progression", "XpExponent", 1.5)),
                SkillMax = Math.Max(1, cfg.GetInt("Progression", "SkillMax", 10)),
                SkillStep = Math.Max(0.0, cfg.GetDouble("Progression", "SkillStep", 0.05)),
                DifficultyScale = Math.Max(0.0, cfg.GetDouble("Progression", "DifficultyScale", 0.06)),
                DifficultyCap = Math.Max(0.0, cfg.GetDouble("Progression", "DifficultyCap", 0.6)),
                XpWalker = Math.Max(0, cfg.GetInt("Progression", "XpWalker", 10)),
                XpRunner = Math.Max(0, cfg.GetInt("Progression", "XpRunner", 15)),
                XpBrute = Math.Max(0, cfg.GetInt("Progression", "XpBrute", 25)),
                XpSoldier = Math.Max(0, cfg.GetInt("Progression", "XpSoldier", 20)),
                XpScreamer = Math.Max(0, cfg.GetInt("Progression", "XpScreamer", 12)),
                XpLoot = Math.Max(0, cfg.GetInt("Progression", "XpLoot", 5)),
                XpCraft = Math.Max(0, cfg.GetInt("Progression", "XpCraft", 8)),
                XpDiscovery = Math.Max(0, cfg.GetInt("Progression", "XpDiscovery", 25)),
                XpRescue = Math.Max(0, cfg.GetInt("Progression", "XpRescue", 40)),
                XpSurvivalPerMin = Math.Max(0, cfg.GetInt("Progression", "XpSurvivalPerMin", 3))
            };

            var configPath = cfg.FilePath;
            _baseSavePath = !string.IsNullOrEmpty(configPath) ? System.IO.Path.Combine(System.IO.Path.GetDirectoryName(configPath), "extinction_progression.ini") : null;
            _savePath = _baseSavePath;
            var initialPlayer = GamePlayer.TryGetPed();
            if (initialPlayer != null && initialPlayer.Exists() && !GamePlayer.IsSwitchInProgress())
            {
                EnsureCharacterProfile(initialPlayer, Environment.TickCount);
            }
            else
            {
                MarkSaved((long)Environment.TickCount);
            }

            try
            {
                if (_zoneManager == null) _zoneManager = _context.Services.Resolve<Zones.ZoneManager>();
                if (_zoneManager != null) _zoneManager.ZoneChanged += OnZoneChanged;
            }
            catch { }
            Logger.Info("Progression initialized (char={0}, level={1}, xp={2}).", _activeCharacterKey, _state.Level, _state.TotalXp);
        }

        public void Tick()
        {
            if (!_context.Configuration.GetBool("Progression", "Enabled", true)) return;
            if (GamePlayer.IsSwitchInProgress()) return;
            var player = GamePlayer.TryGetPed(_context.Logger);
            if (player == null || !player.Exists() || player.IsDead) return;
            long nowMs = Environment.TickCount;
            EnsureCharacterProfile(player, nowMs);
            if (_firstTick) { _firstTick = false; _lastTickMs = nowMs; SyncAllVanillaStats(player); return; }
            if (_syncedVanillaPedHandle != player.Handle) SyncAllVanillaStats(player);
            double deltaSec = Math.Max(0, Core.GameClock.ElapsedMs(nowMs, _lastTickMs) / 1000.0);
            _lastTickMs = nowMs;

            PollKills(player, nowMs);
            _survivalAccumSec += Math.Min(deltaSec, 5.0);
            if (_survivalAccumSec >= 60.0)
            {
                _survivalAccumSec = 0;
                Grant(_config.XpSurvivalPerMin, nowMs);
            }
            CheckAchievements(player, nowMs);
            SaveIfDirty(nowMs);
        }

        public void AddLootXp(int rolls)
        {
            if (rolls <= 0) return;
            _state.Loots += rolls;
            Grant(_config.XpLoot * rolls, Environment.TickCount);
        }

        public void AddCraftXp()
        {
            _state.Crafts++;
            Grant(_config.XpCraft, Environment.TickCount);
        }

        public void AddRescueXp()
        {
            _state.Rescues++;
            Unlock("first_rescue", "Salvador!");
            Grant(_config.XpRescue, Environment.TickCount);
        }

        public bool SpendSkillPoint(SkillId skill)
        {
            if (!ProgressionPolicy.SpendPoint(_state, _config, skill)) return false;
            try
            {
                var player = GamePlayer.TryGetPed();
                if (player != null && player.Exists())
                    ApplyVanillaStatForSkill(player, GamePlayer.DetectPedKind(player), skill);
            }
            catch { }
            SaveNow(Environment.TickCount);
            return true;
        }

        public bool AddDebugXp(int amount)
        {
            if (amount <= 0 || amount > 100000) return false;
            Grant(amount, Environment.TickCount);
            return true;
        }

        private void PollKills(Ped player, long nowMs)
        {
            try
            {
                if (_zombieManager == null) _zombieManager = _context.Services.Resolve<ZombieManager>();
                if (_zombieManager == null) return;
                var playerPos = ToWorld(player.Position);
                var seen = new HashSet<int>();
                foreach (var snap in _zombieManager.GetSnapshots())
                {
                    seen.Add(snap.Id);
                    if (!snap.IsDead)
                    {
                        _aliveIds.Add(snap.Id);
                        continue;
                    }
                    if (!snap.FinalDeath)
                    {
                        _aliveIds.Add(snap.Id);
                        continue;
                    }
                    if (!_aliveIds.Remove(snap.Id)) continue;
                    if (Core.GameClock.ElapsedMs(nowMs, snap.SpawnTimeMs) < 15000) continue;
                    if (playerPos.DistanceTo(snap.Position) > 60f) continue;
                    // The proximity/age gates above are the killer-is-player
                    // proxy; debug spawns never pay regardless of who killed.
                    if (!ProgressionPolicy.ShouldGrantKillXp(snap.IsDebugSpawn, true)) continue;
                    int baseXp = ProgressionPolicy.XpForKill(_config, snap.Type);
                    int xp = ThreatXpPolicy.ScaleXp(baseXp, ThreatXpPolicy.MultiplierForThreat(CurrentThreatName(), IsInZone()));
                    if (xp <= 0) continue;
                    _state.Kills++;
                    Grant(xp, nowMs);
                }
                _aliveIds.RemoveWhere(id => !seen.Contains(id));
            }
            catch (Exception ex) { Logger.Debug("Kill poll failed: {0}", ex.Message); }
        }

        private string CurrentThreatName()
        {
            try
            {
                var zone = _zoneManager?.CurrentZone;
                return zone != null ? zone.Threat.ToString() : null;
            }
            catch { return null; }
        }

        private bool IsInZone()
        {
            try { return _zoneManager != null && _zoneManager.CurrentZone != null; }
            catch { return false; }
        }

        private void Grant(int amount, long nowMs)
        {
            if (amount <= 0) return;
            int gained = ProgressionPolicy.AddXp(_state, _config, amount);
            if (gained > 0)
            {
                Logger.Info("Level up! Level {0} (+{1} point(s)).", _state.Level, gained);
                Notify.Show($"Nv. {_state.Level}! +{gained} ponto(s) [I]");
                Core.GameAudio.RankUp(_context.Configuration);
            }
        }

        /// <summary>
        /// Remove XP do jogador (penalidade de morte), recalculando o nível
        /// a partir do XP restante. Habilidades (skills) NUNCA são afetadas.
        /// </summary>
        public bool RemoveXp(int amount)
        {
            if (amount <= 0) return false;
            _state.TotalXp = Math.Max(0, _state.TotalXp - amount);
            RecalculateLevel();
            SaveNow(Environment.TickCount);
            Logger.Info("XP removido: -{0} (total={1}, nivel={2}).", amount, _state.TotalXp, _state.Level);
            return true;
        }

        /// <summary>
        /// Reconstroi Level e XpIntoLevel a partir do TotalXp acumulado, usando
        /// a mesma curva de XP de ProgressionPolicy. Usado apenas para penalidade
        /// de morte (descer de nivel quando o XP restante nao sustenta o atual).
        /// </summary>
        private void RecalculateLevel()
        {
            int remaining = _state.TotalXp;
            int level = 1;
            while (true)
            {
                int needed = ProgressionPolicy.XpForLevel(level, _config.XpBase, _config.XpExponent);
                if (remaining < needed) break;
                remaining -= needed;
                level++;
                if (level > 1000) break;
            }
            _state.Level = Math.Max(1, level);
            _state.XpIntoLevel = remaining;
        }

        private void OnZoneChanged(string name, Zones.ZoneThreat threat)
        {
            try
            {
                if (string.IsNullOrEmpty(name)) return;
                if (!_state.DiscoveredZones.Add(name)) return;
                _state.ZonesDiscovered = _state.DiscoveredZones.Count;
                Grant(_config.XpDiscovery, Environment.TickCount);
                if (threat == Zones.ZoneThreat.Extreme) Unlock("extreme_zone", "Zona mortal!");
                if (threat == Zones.ZoneThreat.Safe) Unlock("safe_haven", "Porto seguro!");
            }
            catch { }
        }

        private void CheckAchievements(Ped player, long nowMs)
        {
            try
            {
                if (_state.Kills >= 1) Unlock("first_blood", "Primeiro sangue!");
                if (_state.Kills >= 25) Unlock("kills_25", "Exterminador iniciante!");
                if (_state.Kills >= 100) Unlock("kills_100", "Exterminador!");
                if (_state.Kills >= 500) Unlock("kills_500", "Lenda do apocalipse!");
                if (_state.Level >= 10) Unlock("level_10", "Veterano!");
                try
                {
                    if (_survivorManager == null) _survivorManager = _context.Services.Resolve<Survivors.SurvivorManager>();
                    if (_survivorManager != null && _survivorManager.FollowerCount >= 8) Unlock("full_party", "Grupo completo!");
                }
                catch { }
                try
                {
                    if (_shelterManager == null) _shelterManager = _context.Services.Resolve<Shelter.ShelterManager>();
                    if (_shelterManager != null && _shelterManager.IsFortified) Unlock("fortified", "Fortaleza!");
                }
                catch { }
            }
            catch { }
        }

        private void Unlock(string id, string toast)
        {
            if (_state.Achievements.ContainsKey(id)) return;
            var def = AchievementDefs.ById(id);
            if (def == null) return;
            _state.Achievements[id] = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
            Logger.Info("Achievement: {0} ({1}).", def.Name, id);
            Notify.Show($"Conquista: {def.Name}!");
            Core.GameAudio.Select(_context.Configuration);
        }

        public void NotifyLoot()
        {
            if (!_state.Achievements.ContainsKey("first_loot") && _state.Loots > 0)
            {
                Unlock("first_loot", "Catador!");
            }
        }

        public void NotifyCraft()
        {
            var def = AchievementDefs.ById("first_craft");
            if (def != null && !_state.Achievements.ContainsKey("first_craft") && _state.Crafts > 0)
            {
                Unlock("first_craft", "Artesao!");
            }
        }

        private string Snapshot()
        {
            int skillSum = 0;
            foreach (var kv in _state.Skills) skillSum += kv.Value;
            return _activeCharacterKey + "|" + _state.TotalXp + "|" + _state.Level + "|" + _state.XpIntoLevel + "|" + _state.FreePoints
                + "|" + _state.Kills + "|" + _state.Loots + "|" + _state.Crafts + "|" + _state.Rescues
                + "|" + _state.Achievements.Count + "|" + _state.DiscoveredZones.Count
                + "|" + _state.Skills.Count + "|" + skillSum;
        }

        private void EnsureCharacterProfile(Ped player, long nowMs)
        {
            if (player == null || !player.Exists()) return;
            string key = CharacterProfilePolicy.KeyFor(GamePlayer.DetectPedKind(player));
            if (!_profileLoaded)
            {
                _activeCharacterKey = key;
                _savePath = CharacterProfilePolicy.ResolveSavePath(_baseSavePath, key);
                LoadProfile(nowMs);
                _profileLoaded = true;
                SyncAllVanillaStats(player);
                return;
            }

            if (string.Equals(_activeCharacterKey, key, StringComparison.OrdinalIgnoreCase)) return;

            SaveNow(nowMs);
            _state.Reset();
            _survivalAccumSec = 0;
            _syncedVanillaPedHandle = -1;
            _activeCharacterKey = key;
            _savePath = CharacterProfilePolicy.ResolveSavePath(_baseSavePath, key);
            LoadProfile(nowMs);
            SyncAllVanillaStats(player);
            Logger.Info("Progression switched to character '{0}' (level={1}, xp={2}).", key, _state.Level, _state.TotalXp);
        }

        private void LoadProfile(long nowMs)
        {
            bool loaded = LoadSave();
            if (!loaded && !string.IsNullOrEmpty(_baseSavePath)
                && !string.Equals(_savePath, _baseSavePath, StringComparison.OrdinalIgnoreCase))
            {
                bool targetExists = !string.IsNullOrEmpty(_savePath)
                    && (System.IO.File.Exists(_savePath) || System.IO.File.Exists(SaveFiles.BackupPath(_savePath)));
                bool legacyExists = System.IO.File.Exists(_baseSavePath)
                    || System.IO.File.Exists(SaveFiles.BackupPath(_baseSavePath));
                bool anyNamed = CharacterProfilePolicy.AnyNamedProfileExists(_baseSavePath, System.IO.File.Exists);
                if (CharacterProfilePolicy.ShouldFallbackToLegacy(targetExists, legacyExists, anyNamed))
                {
                    if (LoadFromPath(_baseSavePath))
                    {
                        Logger.Info("Migrated legacy progression save to character '{0}'.", _activeCharacterKey);
                        SaveNow(nowMs);
                        return;
                    }
                }
            }
            MarkSaved(nowMs);
        }

        private void MarkSaved(long nowMs)
        {
            _savedSnapshot = Snapshot();
            _lastSaveMs = nowMs;
        }

        private void SaveIfDirty(long nowMs)
        {
            if (!_profileLoaded || string.IsNullOrEmpty(_savePath)) return;
            if (Core.GameClock.ElapsedMs(nowMs, _lastSaveMs) < 5000) return;
            if (Snapshot() == _savedSnapshot) return;
            SaveNow(nowMs);
        }

        private void SaveNow(long nowMs)
        {
            if (!_profileLoaded || string.IsNullOrEmpty(_savePath)) return;
            try
            {
                Core.SaveFiles.WriteAtomic(_savePath, ProgressionSave.Serialize(_state));
                MarkSaved(nowMs);
            }
            catch (Exception ex) { Logger.Debug("Progression save failed: {0}", ex.Message); }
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
                Logger.Warning("Progression save corrupt; loaded backup.");
                return true;
            }
            if (text != null || backup != null)
            {
                Logger.Warning("Progression save corrupt and no backup; starting fresh.");
            }
            return false;
        }

        private bool TryLoadText(string text)
        {
            if (!Core.SaveFiles.IsSupportedVersion(text))
            {
                Logger.Warning("Progression save version unsupported; skipping.");
                return false;
            }
            if (ProgressionSave.TryParse(Core.SaveMigration.Migrate(text), _state))
            {
                Logger.Info("Progression loaded (level={0}, xp={1}).", _state.Level, _state.TotalXp);
                return true;
            }
            return false;
        }

        private static WorldPosition ToWorld(GTA.Math.Vector3 v)
        {
            return new WorldPosition(v.X, v.Y, v.Z);
        }

        public void Shutdown()
        {
            try
            {
                if (_zoneManager != null) _zoneManager.ZoneChanged -= OnZoneChanged;
            }
            catch { }
            try { SaveNow(Environment.TickCount); } catch { }
            Logger.Debug("Progression shut down.");
        }
    }
}
