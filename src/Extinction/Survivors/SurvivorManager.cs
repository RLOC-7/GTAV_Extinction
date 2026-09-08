using System;
using System.Collections.Generic;
using System.Text;
using Extinction.Core;
using Extinction.Zombies;
using GTA;
using GTA.Math;
using GTA.Native;
using GTA.UI;

namespace Extinction.Survivors
{
    public sealed class SurvivorManager : IGameSystem, IFrequencyTickable
    {
        private readonly GameContext _context;
        private readonly List<SurvivorInstance> _instances = new List<SurvivorInstance>();
        private readonly HashSet<int> _pedHandles = new HashSet<int>();
        private readonly SurvivorAI _ai;
        private readonly SurvivorAIConfig _aiConfig = new SurvivorAIConfig();
        private readonly Random _random = new Random();
        private readonly Dictionary<SurvivorType, SurvivorTypeConfig> _typeConfigs = new Dictionary<SurvivorType, SurvivorTypeConfig>();

        private ZombieManager _zombieManager;
        private Zones.ZoneManager _zoneManager;

        private bool _enabled = true;
        private int _maxSurvivors = 4;
        private int _maxFollowers = 8;
        private long _spawnIntervalMs = 15000;
        private float _spawnRingMin = 40f;
        private float _spawnRingMax = 80f;
        private long _lastSpawnMs;
        private int _nextId;
        private bool _relationshipEstablished;
        private RelationshipGroup _survivorGroup;
        private RelationshipGroup _banditGroup;

        public SurvivorManager(GameContext context)
        {
            _context = context;
            _ai = new SurvivorAI(_aiConfig);
        }

        public TickFrequency TickFrequency => TickFrequency.Slow;

        public int SurvivorCount => _instances.Count;

        public int FollowerCount
        {
            get
            {
                int count = 0;
                foreach (var i in _instances)
                {
                    if (i.Entity.Status.IsFollower) count++;
                }
                return count;
            }
        }

        private Logger Logger => _context.Logger;

        public void Initialize()
        {
            var cfg = _context.Configuration;
            _enabled = cfg.GetBool("Survivors", "Enabled", true);
            _maxSurvivors = Math.Max(0, cfg.GetInt("Survivors", "MaxSurvivors", 4));
            _maxFollowers = Math.Max(1, cfg.GetInt("Survivors", "MaxFollowers", 8));
            _spawnIntervalMs = Math.Max(2000, cfg.GetInt("Survivors", "SpawnIntervalMs", 15000));
            _spawnRingMin = Math.Max(10f, (float)cfg.GetDouble("Survivors", "SpawnRingMin", 40.0));
            _spawnRingMax = Math.Max(_spawnRingMin + 1f, (float)cfg.GetDouble("Survivors", "SpawnRingMax", 80.0));

            _typeConfigs.Clear();
            foreach (SurvivorType type in Enum.GetValues(typeof(SurvivorType)))
            {
                _typeConfigs[type] = SurvivorTypeDefaults(type);
            }
            foreach (var section in cfg.GetSectionNames())
            {
                if (!section.StartsWith("Survivor.", StringComparison.OrdinalIgnoreCase)) continue;
                var name = section.Substring(9).Trim();
                if (!Enum.TryParse<SurvivorType>(name, true, out var type)) continue;
                var parsed = _typeConfigs[type];
                var models = cfg.GetString(section, "Models", null);
                if (!string.IsNullOrEmpty(models)) parsed.PedModels = SplitModels(models);
                parsed.Chance = cfg.GetDouble(section, "Chance", parsed.Chance);
                var faction = cfg.GetString(section, "Faction", null);
                if (!string.IsNullOrEmpty(faction) && Enum.TryParse<SurvivorFaction>(faction, true, out var f)) parsed.Faction = f;
                parsed.Weapon = cfg.GetString(section, "Weapon", parsed.Weapon) ?? string.Empty;
                parsed.MaxHealth = Math.Max(50, cfg.GetInt(section, "MaxHealth", parsed.MaxHealth));
            }

            _zombieManager = _context.Services.Resolve<ZombieManager>();

            var configPath = cfg.FilePath;
            _followersPath = !string.IsNullOrEmpty(configPath) ? System.IO.Path.Combine(System.IO.Path.GetDirectoryName(configPath), "extinction_followers.ini") : null;
            LoadFollowers();

            Logger.Info("Survivor system initialized (enabled={0}, maxSurvivors={1}, maxFollowers={2}).", _enabled, _maxSurvivors, _maxFollowers);
        }

        private string _followersPath;

        private void SaveFollowers()
        {
            if (string.IsNullOrEmpty(_followersPath)) return;
            try
            {
                var sb = new StringBuilder();
                sb.AppendLine("SaveVersion=" + Core.SaveFiles.SaveVersion);
                int n = 0;
                foreach (var instance in _instances)
                {
                    var s = instance.Entity.Status;
                    if (!s.IsFollower || !instance.Entity.IsValid) continue;
                    var p = s.Position;
                    sb.AppendLine("[Follower." + n + "]");
                    sb.AppendLine("Type=" + s.Type);
                    sb.AppendLine("Faction=" + s.Faction);
                    sb.AppendLine("Health=" + s.Health.ToString(System.Globalization.CultureInfo.InvariantCulture));
                    sb.AppendLine("Model=" + s.ModelName);
                    sb.AppendLine("Pos=" + p.X.ToString(System.Globalization.CultureInfo.InvariantCulture) + "," + p.Y.ToString(System.Globalization.CultureInfo.InvariantCulture) + "," + p.Z.ToString(System.Globalization.CultureInfo.InvariantCulture));
                    n++;
                }
                Core.SaveFiles.WriteAtomic(_followersPath, sb.ToString());
            }
            catch (Exception ex) { Logger.Debug("Followers save failed: {0}", ex.Message); }
        }

        private void LoadFollowers()
        {
            if (string.IsNullOrEmpty(_followersPath)) return;
            string[] lines;
            try
            {
                if (!System.IO.File.Exists(_followersPath)) return;
                lines = System.IO.File.ReadAllLines(_followersPath, System.Text.Encoding.UTF8);
            }
            catch (Exception ex) { Logger.Debug("Followers load failed: {0}", ex.Message); return; }

            var sections = new Dictionary<string, Dictionary<string, string>>(StringComparer.OrdinalIgnoreCase);
            string current = string.Empty;
            foreach (var rawLine in lines)
            {
                var line = rawLine.Trim();
                if (line.Length == 0 || line.StartsWith("#") || line.StartsWith(";")) continue;
                if (line.StartsWith("[") && line.EndsWith("]")) { current = line.Substring(1, line.Length - 2).Trim(); continue; }
                int eq = line.IndexOf('=');
                if (eq <= 0) continue;
                if (!sections.TryGetValue(current, out var sec)) { sec = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase); sections[current] = sec; }
                sec[line.Substring(0, eq).Trim()] = line.Substring(eq + 1).Trim();
            }

            long nowMs = Environment.TickCount;
            int loaded = 0;
            foreach (var kv in sections)
            {
                if (!kv.Key.StartsWith("Follower.", StringComparison.OrdinalIgnoreCase)) continue;
                if (!Enum.TryParse<SurvivorType>(Get(kv.Value, "Type"), true, out var type)) continue;
                if (!Enum.TryParse<SurvivorFaction>(Get(kv.Value, "Faction"), true, out var faction)) continue;
                if (faction == SurvivorFaction.Hostile || type == SurvivorType.Trader) continue;
                if (!Zones.ZonePolicy.TryParseCenter(Get(kv.Value, "Pos"), out var pos)) continue;
                if (!float.TryParse(Get(kv.Value, "Health"), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var health)) continue;
                var ped = Spawn(pos, type, nowMs, Get(kv.Value, "Model"), health, asFollower: true);
                if (ped != null)
                {
                    var status = _instances[_instances.Count - 1].Entity.Status;
                    status.Faction = faction;
                    try
                    {
                        var group = faction == SurvivorFaction.Hostile ? _banditGroup : _survivorGroup;
                        if (group != null) ped.RelationshipGroup = group;
                    }
                    catch { }
                    loaded++;
                }
                if (FollowerCount >= _maxFollowers) break;
            }
            if (loaded > 0) Logger.Info("Followers restored: {0}.", loaded);
        }

        private static string Get(Dictionary<string, string> sec, string key)
        {
            return sec.TryGetValue(key, out var v) ? v : string.Empty;
        }

        public void Tick()
        {
            if (!_enabled) return;
            var player = GamePlayer.TryGetPed(_context.Logger);
            if (player == null || !player.Exists() || player.IsDead) return;
            long nowMs = Environment.TickCount;

            EnsureRelationships(player);

            if (nowMs - _lastSpawnMs >= _spawnIntervalMs)
            {
                _lastSpawnMs = nowMs;
                MaybeSpawnAmbient(player, nowMs);
            }

            UpdateSurvivors(player, nowMs);
        }

        public bool IsSurvivor(int handle)
        {
            return _pedHandles.Contains(handle);
        }

        public bool TryShop()
        {
            var player = GamePlayer.TryGetPed();
            if (player == null || !player.Exists() || player.IsDead) return false;
            try { if (player.IsInVehicle()) return false; } catch { }
            var playerPos = ToWorld(player.Position);

            SurvivorInstance nearest = null;
            float nearestDist = 3.5f;
            foreach (var instance in _instances)
            {
                if (!instance.Entity.IsValid) continue;
                if (instance.Entity.Status.Type != SurvivorType.Trader) continue;
                float d = playerPos.DistanceTo(instance.Entity.Status.Position);
                if (d < nearestDist) { nearestDist = d; nearest = instance; }
            }
            if (nearest == null) return false;

            TraderHud shop = null;
            try { shop = _context.Services.Resolve<TraderHud>(); } catch { }
            if (shop == null) return false;
            shop.Open();
            Logger.Info("Trader {0} shop opened.", nearest.Entity.Status.Id);
            return true;
        }

        public bool TryRecruit()
        {
            var player = GamePlayer.TryGetPed();
            if (player == null || !player.Exists() || player.IsDead) return false;
            try { if (player.IsInVehicle()) return false; } catch { }
            var playerPos = ToWorld(player.Position);

            SurvivorInstance nearest = null;
            float nearestDist = 3.5f;
            foreach (var instance in _instances)
            {
                if (!instance.Entity.IsValid) continue;
                if (instance.Entity.Status.Type == SurvivorType.Trader) continue;
                float d = playerPos.DistanceTo(instance.Entity.Status.Position);
                if (d < nearestDist) { nearestDist = d; nearest = instance; }
            }
            if (nearest == null) return false;

            var status = nearest.Entity.Status;
            if (status.IsFollower)
            {
                status.IsFollower = false;
                status.State = SurvivorState.Guard;
                status.GuardPoint = status.Position;
                Logger.Info("Survivor {0} dismissed.", status.Id);
                Notification.Show("Dispensado");
                SaveFollowers();
                return true;
            }

            if (!SurvivorPolicy.ShouldRecruit(FollowerCount, _maxFollowers, status.Faction, false, status.Type))
            {
                Logger.Info("Survivor {0} cannot join (followers={1}).", status.Id, FollowerCount);
                Notification.Show(FollowerCount >= _maxFollowers ? "Grupo cheio (8/8)" : "Ele se recusa");
                return true;
            }

            status.IsFollower = true;
            status.State = SurvivorState.Follow;
            Logger.Info("Survivor {0} recruited ({1}/{2}).", status.Id, FollowerCount, _maxFollowers);
            Notification.Show($"Recrutado ({FollowerCount}/{_maxFollowers})");
            SaveFollowers();
            return true;
        }

        private void MaybeSpawnAmbient(Ped player, long nowMs)
        {
            int ambient = 0;
            foreach (var i in _instances)
            {
                if (!i.Entity.Status.IsFollower) ambient++;
            }
            if (ambient >= _maxSurvivors) return;

            double chance = CurrentSurvivorChance();
            if (_random.NextDouble() >= chance) return;

            var pos = RingPoint(ToWorld(player.Position), _spawnRingMin, _spawnRingMax);
            if (pos == null) return;
            Spawn(pos.Value, null, nowMs);
        }

        private double CurrentSurvivorChance()
        {
            try
            {
                if (_zoneManager == null) _zoneManager = _context.Services.Resolve<Zones.ZoneManager>();
                var zone = _zoneManager?.CurrentZone;
                if (zone != null) return zone.SurvivorChance;
            }
            catch { }
            return 0.01;
        }

        public Ped SpawnRescueTarget(WorldPosition pos, long nowMs)
        {
            return Spawn(pos, SurvivorType.Civilian, nowMs);
        }

        private Ped Spawn(WorldPosition pos, SurvivorType? forceType, long nowMs, string modelOverride = null, float? healthOverride = null, bool asFollower = false)
        {
            var type = forceType ?? PickType();
            var config = _typeConfigs[type];
            if (config.PedModels.Length == 0 && string.IsNullOrEmpty(modelOverride)) return null;
            var modelName = !string.IsNullOrEmpty(modelOverride) && Array.Exists(config.PedModels, m => m.Equals(modelOverride, StringComparison.OrdinalIgnoreCase))
                ? config.PedModels[Array.FindIndex(config.PedModels, m => m.Equals(modelOverride, StringComparison.OrdinalIgnoreCase))]
                : config.PedModels[_random.Next(config.PedModels.Length)];

            Ped ped;
            try
            {
                var model = new Model(modelName);
                if (!model.IsValid) return null;
                model.Request(2000);
                if (!model.IsLoaded) return null;
                ped = GTA.World.CreatePed(model, new Vector3(pos.X, pos.Y, pos.Z), _random.Next(360));
                model.MarkAsNoLongerNeeded();
                if (ped == null || !ped.Exists()) return null;
            }
            catch (Exception ex) { Logger.Debug("Survivor spawn failed: {0}", ex.Message); return null; }

            var status = new SurvivorStatus(_nextId++, type, config.Faction, pos, nowMs)
            {
                MaxHealth = config.MaxHealth,
                Health = healthOverride.HasValue ? Math.Min(config.MaxHealth, Math.Max(1f, healthOverride.Value)) : config.MaxHealth,
                IsFollower = asFollower,
                State = asFollower ? SurvivorState.Follow : SurvivorState.Idle,
                ModelName = modelName
            };
            var entity = new SurvivorEntity(ped, status, _aiConfig, _context.Logger);
            _instances.Add(new SurvivorInstance(entity));
            _pedHandles.Add(ped.Handle);

            try
            {
                var group = config.Faction == SurvivorFaction.Hostile && _banditGroup != null ? _banditGroup : _survivorGroup;
                if (group != null) ped.RelationshipGroup = group;
                if (type == SurvivorType.Trader) Function.Call(Hash.SET_ENTITY_AS_MISSION_ENTITY, ped, true, true);
                if (!string.IsNullOrEmpty(config.Weapon) && TryParseWeapon(config.Weapon, out var hash))
                {
                    Function.Call(Hash.GIVE_WEAPON_TO_PED, ped, (uint)hash, 120, false, true);
                }
            }
            catch (Exception ex) { Logger.Debug("Survivor setup failed: {0}", ex.Message); }

            Logger.Info("Survivor {0} spawned ({1}/{2}).", status.Id, type, config.Faction);
            return ped;
        }

        private SurvivorType PickType()
        {
            double total = 0;
            foreach (var kv in _typeConfigs) total += Math.Max(0, kv.Value.Chance);
            if (total <= 0) return SurvivorType.Civilian;
            double target = _random.NextDouble() * total;
            double acc = 0;
            foreach (var kv in _typeConfigs)
            {
                acc += Math.Max(0, kv.Value.Chance);
                if (target < acc) return kv.Key;
            }
            return SurvivorType.Civilian;
        }

        private void UpdateSurvivors(Ped player, long nowMs)
        {
            var playerPos = ToWorld(player.Position);
            for (int i = _instances.Count - 1; i >= 0; i--)
            {
                var instance = _instances[i];
                var entity = instance.Entity;
                if (!entity.IsValid)
                {
                    RemoveAt(i);
                    continue;
                }
                entity.SyncFromGame(nowMs);
                var status = entity.Status;
                if (status.State == SurvivorState.Dead)
                {
                    if (nowMs - status.DeathTimeMs > 30000)
                    {
                        bool wasFollower = status.IsFollower;
                        entity.Delete();
                        RemoveAt(i);
                        if (wasFollower) SaveFollowers();
                    }
                    continue;
                }

                var perception = BuildPerception(instance, player, playerPos);
                Ped threat = ResolvePed(status.TargetPedHandle);
                _ai.Update(status, perception, nowMs);
                entity.ApplyState(_ai, player, threat, nowMs);
            }
        }

        private SurvivorPerception BuildPerception(SurvivorInstance instance, Ped player, WorldPosition playerPos)
        {
            var perception = new SurvivorPerception();
            var status = instance.Entity.Status;
            var pos = status.Position;

            perception.HasLeader = status.IsFollower;
            perception.LeaderPosition = playerPos;
            perception.LeaderDistance = pos.DistanceTo(playerPos);

            Ped threat = null;
            float threatDist = float.MaxValue;
            if (status.Faction == SurvivorFaction.Hostile)
            {
                try
                {
                    if (!player.IsDead && pos.DistanceTo(playerPos) < 30f)
                    {
                        threat = player;
                        threatDist = pos.DistanceTo(playerPos);
                    }
                }
                catch { }
            }
            if (threat == null && _zombieManager != null)
            {
                try
                {
                    foreach (var ped in GTA.World.GetNearbyPeds(new Vector3(pos.X, pos.Y, pos.Z), 40f))
                    {
                        try
                        {
                            if (ped == null || !ped.Exists() || ped.IsDead) continue;
                            if (!_zombieManager.IsPedConverted(ped)) continue;
                            float d = pos.DistanceTo(ToWorld(ped.Position));
                            if (d < threatDist) { threatDist = d; threat = ped; }
                        }
                        catch { }
                    }
                }
                catch { }
            }

            if (threat != null)
            {
                perception.HasThreat = true;
                perception.ThreatPosition = ToWorld(threat.Position);
                perception.ThreatDistance = threatDist;
                perception.CanSeeThreat = true;
                status.TargetPedHandle = threat.Handle;
            }
            else
            {
                status.TargetPedHandle = -1;
            }
            return perception;
        }

        private Ped ResolvePed(int handle)
        {
            if (handle < 0) return null;
            try
            {
                var ped = Entity.FromHandle(handle) as Ped;
                return ped != null && ped.Exists() && !ped.IsDead ? ped : null;
            }
            catch { return null; }
        }

        private void RemoveAt(int index)
        {
            var entity = _instances[index].Entity;
            try { if (entity.Status != null && entity.Ped != null) _pedHandles.Remove(entity.Ped.Handle); } catch { }
            _instances.RemoveAt(index);
        }

        private void EnsureRelationships(Ped player)
        {
            if (_relationshipEstablished) return;
            try
            {
                _survivorGroup = GTA.World.AddRelationshipGroup("EXT_SURVIVORS");
                _banditGroup = GTA.World.AddRelationshipGroup("EXT_BANDITS");
                var playerGroup = player.RelationshipGroup.Hash;
                int zombieGroup = 0;
                try
                {
                    var zm = _zombieManager ?? _context.Services.Resolve<ZombieManager>();
                    zombieGroup = zm != null ? zm.ZombieGroupHash : 0;
                }
                catch { }

                SetRelation(Relationship.Like, _survivorGroup.Hash, playerGroup);
                SetRelation(Relationship.Like, playerGroup, _survivorGroup.Hash);
                SetRelation(Relationship.Hate, _banditGroup.Hash, playerGroup);
                SetRelation(Relationship.Hate, playerGroup, _banditGroup.Hash);
                if (zombieGroup != 0)
                {
                    SetRelation(Relationship.Hate, _survivorGroup.Hash, zombieGroup);
                    SetRelation(Relationship.Hate, zombieGroup, _survivorGroup.Hash);
                    SetRelation(Relationship.Hate, _banditGroup.Hash, zombieGroup);
                    SetRelation(Relationship.Hate, zombieGroup, _banditGroup.Hash);
                }
                _relationshipEstablished = true;
                Logger.Info("Survivor relationships established.");
            }
            catch (Exception ex) { Logger.Debug("Survivor relationship failed: {0}", ex.Message); }
        }

        private void SetRelation(Relationship rel, int a, int b)
        {
            try { Function.Call(Hash.SET_RELATIONSHIP_BETWEEN_GROUPS, rel, a, b); }
            catch (Exception ex) { Logger.Debug("Relation failed: {0}", ex.Message); }
        }

        private WorldPosition? RingPoint(WorldPosition center, float minD, float maxD)
        {
            for (int i = 0; i < 8; i++)
            {
                double angle = _random.NextDouble() * Math.PI * 2.0;
                float dist = minD + (float)_random.NextDouble() * Math.Max(1f, maxD - minD);
                float x = center.X + (float)Math.Cos(angle) * dist;
                float y = center.Y + (float)Math.Sin(angle) * dist;
                var ground = Extinction.WorldGeometry.TryGetGround(x, y, center.Z);
                if (ground != null) return ground;
            }
            return null;
        }

        private static SurvivorTypeConfig SurvivorTypeDefaults(SurvivorType type)
        {
            switch (type)
            {
                case SurvivorType.Medic:
                    return new SurvivorTypeConfig { Type = type, Faction = SurvivorFaction.Friendly, Chance = 0.1, MaxHealth = 100, PedModels = new[] { "S_M_M_DOCTOR_01", "S_F_M_NURSE_01" } };
                case SurvivorType.Police:
                    return new SurvivorTypeConfig { Type = type, Faction = SurvivorFaction.Friendly, Chance = 0.12, MaxHealth = 150, Weapon = "WEAPON_PISTOL", PedModels = new[] { "S_M_Y_COP_01", "S_F_Y_COP_01" } };
                case SurvivorType.Military:
                    return new SurvivorTypeConfig { Type = type, Faction = SurvivorFaction.Friendly, Chance = 0.08, MaxHealth = 200, Weapon = "WEAPON_CARBINERIFLE", PedModels = new[] { "S_M_M_MARINE_01", "S_M_Y_MARINE_01" } };
                case SurvivorType.Bandit:
                    return new SurvivorTypeConfig { Type = type, Faction = SurvivorFaction.Hostile, Chance = 0.15, MaxHealth = 120, Weapon = "WEAPON_PISTOL", PedModels = new[] { "A_M_M_HILLBILLY_01", "A_M_Y_STBLA_01" } };
                case SurvivorType.Trader:
                    return new SurvivorTypeConfig { Type = type, Faction = SurvivorFaction.Neutral, Chance = 0.05, MaxHealth = 150, PedModels = new[] { "A_M_M_HASJEW_01", "A_F_M_BUSINESS_02" } };
                default:
                    return new SurvivorTypeConfig { Type = type, Faction = SurvivorFaction.Neutral, Chance = 0.35, MaxHealth = 100, PedModels = new[] { "A_M_M_HILLBILLY_01", "A_M_M_TRAMP_01", "A_F_M_BUM_01" } };
            }
        }

        private static string[] SplitModels(string raw)
        {
            var parts = raw.Split(new[] { ',', ';' }, StringSplitOptions.RemoveEmptyEntries);
            var list = new List<string>();
            foreach (var p in parts)
            {
                var t = p.Trim();
                if (!string.IsNullOrEmpty(t)) list.Add(t);
            }
            return list.ToArray();
        }

        private static bool TryParseWeapon(string name, out WeaponHash hash)
        {
            if (Enum.TryParse<WeaponHash>(name, true, out hash)) return true;
            if (uint.TryParse(name, out var raw)) { hash = (WeaponHash)raw; return true; }
            hash = default;
            return false;
        }

        private static WorldPosition ToWorld(Vector3 v)
        {
            return new WorldPosition(v.X, v.Y, v.Z);
        }

        public void Shutdown()
        {
            try { SaveFollowers(); } catch { }
            for (int i = _instances.Count - 1; i >= 0; i--)
            {
                try { _instances[i].Entity.Delete(); } catch { }
            }
            _instances.Clear();
            _pedHandles.Clear();
            Logger.Debug("Survivor system shut down.");
        }

        private sealed class SurvivorInstance
        {
            public SurvivorEntity Entity { get; }

            public SurvivorInstance(SurvivorEntity entity)
            {
                Entity = entity;
            }
        }
    }
}
