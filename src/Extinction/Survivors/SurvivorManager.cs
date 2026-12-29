using System;
using System.Collections.Generic;
using System.Drawing;
using System.Text;
using Extinction.Core;
using Extinction.Survival;
using Extinction.UI;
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
        private MenuTheme _theme = MenuTheme.Default();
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
        private readonly List<string> _loadoutWeapons = new List<string>();
        private int _loadoutAmmoMin = 60;
        private int _loadoutAmmoMax = 180;
        private long _spawnIntervalMs = 15000;
        private float _spawnRingMin = 40f;
        private float _spawnRingMax = 80f;
        private double _patrolChance = 0.3;
        private float _patrolRadius = 40f;
        private int _patrolGroupMin = 2;
        private int _patrolGroupMax = 4;
        private long _lastSpawnMs;
        private int _nextId;
        private bool _relationshipEstablished;
        private RelationshipGroup _survivorGroup;
        private RelationshipGroup _banditGroup;
        private readonly Dictionary<int, Blip> _patrolBlips = new Dictionary<int, Blip>();

        public SurvivorManager(GameContext context)
        {
            _context = context;
            _ai = new SurvivorAI(_aiConfig);
        }

        public TickFrequency TickFrequency => TickFrequency.Slow;

        public int SurvivorCount => _instances.Count;

        /// <summary>Maximum followers allowed (configurable).</summary>
        public int GetMaxFollowers() => _maxFollowers;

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
            _theme = MenuTheme.FromConfig(cfg);
            _enabled = cfg.GetBool("Survivors", "Enabled", true);
            _maxSurvivors = Math.Max(0, cfg.GetInt("Survivors", "MaxSurvivors", 4));
            _maxFollowers = Math.Max(1, cfg.GetInt("Survivors", "MaxFollowers", 8));
            _spawnIntervalMs = Math.Max(2000, cfg.GetInt("Survivors", "SpawnIntervalMs", 15000));
            _spawnRingMin = Math.Max(10f, (float)cfg.GetDouble("Survivors", "SpawnRingMin", 40.0));
            _spawnRingMax = Math.Max(_spawnRingMin + 1f, (float)cfg.GetDouble("Survivors", "SpawnRingMax", 80.0));
            _patrolChance = Math.Max(0.0, Math.Min(1.0, cfg.GetDouble("Survivors", "PatrolChance", 0.3)));
            _patrolRadius = Math.Max(10f, (float)cfg.GetDouble("Survivors", "PatrolRadius", 40.0));
            _patrolGroupMin = Math.Max(1, cfg.GetInt("Survivors", "PatrolGroupMin", 2));
            _patrolGroupMax = Math.Max(_patrolGroupMin, cfg.GetInt("Survivors", "PatrolGroupMax", 4));
            _orderRadius = Math.Max(10f, (float)cfg.GetDouble("Survivors", "OrderRadius", 50.0));
            _vehicleBoardRadius = Math.Max(5f, (float)cfg.GetDouble("Survivors", "FollowerVehicleRadius", 15.0));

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

            _loadoutWeapons.Clear();
            var loadoutRaw = cfg.GetString("HostileLoadout", "Weapons", "WEAPON_PISTOL,WEAPON_COMBATPISTOL,WEAPON_SMG,WEAPON_PUMPSHOTGUN,WEAPON_SAWNOFFSHOTGUN,WEAPON_ASSAULTRIFLE,WEAPON_CARBINERIFLE");
            foreach (var part in (loadoutRaw ?? string.Empty).Split(new[] { ',', ';' }, StringSplitOptions.RemoveEmptyEntries))
            {
                var name = part.Trim();
                if (name.Length == 0 || !TryParseWeapon(name, out _)) continue;
                _loadoutWeapons.Add(name.ToUpperInvariant());
            }
            if (_loadoutWeapons.Count == 0) _loadoutWeapons.Add("WEAPON_PISTOL");
            _loadoutAmmoMin = Math.Max(1, cfg.GetInt("HostileLoadout", "AmmoMin", 60));
            _loadoutAmmoMax = Math.Max(_loadoutAmmoMin, cfg.GetInt("HostileLoadout", "AmmoMax", 180));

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
            string text = null;
            if (Core.SaveFiles.TryReadText(_followersPath, out var main)
                && Core.SaveFiles.IsSupportedVersion(main)) text = main;
            else if (Core.SaveFiles.TryReadBackupText(_followersPath, out var backup)
                && Core.SaveFiles.IsSupportedVersion(backup))
            {
                text = backup;
                Logger.Warning("Followers save corrupt; loaded backup.");
            }
            if (text == null) return;
            string[] lines = Core.SaveMigration.Migrate(text).Split(new[] { '\r', '\n' }, System.StringSplitOptions.RemoveEmptyEntries);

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
                if (FollowerCount >= _maxFollowers) break;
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

            if (Core.GameClock.ElapsedMs(nowMs, _lastSpawnMs) >= _spawnIntervalMs)
            {
                _lastSpawnMs = nowMs;
                MaybeSpawnAmbient(player, nowMs);
                MaybeSpawnPatrol(player, nowMs);
            }

            UpdateSurvivors(player, nowMs);
            try { TickRecruitPrompt(player); } catch { }
            try { PrunePatrolBlips(); } catch { }
        }

        public bool IsSurvivor(int handle)
        {
            return _pedHandles.Contains(handle);
        }

        /// <summary>True when the handle belongs to a living recruited follower.</summary>
        public bool IsFollower(int handle)
        {
            foreach (var instance in _instances)
            {
                try
                {
                    var entity = instance?.Entity;
                    if (entity == null || !entity.IsValid) continue;
                    if (entity.Ped != null && entity.Ped.Handle == handle && entity.Status.IsFollower)
                        return true;
                }
                catch { }
            }
            return false;
        }

        /// <summary>True when the handle belongs to a living hostile survivor.</summary>
        public bool IsHostile(int handle)
        {
            foreach (var instance in _instances)
            {
                try
                {
                    var entity = instance?.Entity;
                    if (entity == null || !entity.IsValid) continue;
                    if (entity.Status.State == SurvivorState.Dead) continue;
                    if (entity.Ped != null && entity.Ped.Handle == handle
                        && entity.Status.Faction == SurvivorFaction.Hostile)
                        return true;
                }
                catch { }
            }
            return false;
        }

        /// <summary>Live hostile survivors within radius (sleep threat check).</summary>
        public int HostilesNear(Core.WorldPosition pos, float radius)
        {
            int count = 0;
            foreach (var instance in _instances)
            {
                try
                {
                    var entity = instance?.Entity;
                    if (entity == null || !entity.IsValid) continue;
                    if (entity.Status.State == SurvivorState.Dead) continue;
                    if (entity.Status.Faction != SurvivorFaction.Hostile) continue;
                    if (entity.Status.Position.DistanceTo(pos) <= radius) count++;
                }
                catch { }
            }
            return count;
        }

        public void UnregisterPed(int handle)
        {
            if (!_pedHandles.Contains(handle)) return;
            for (int i = _instances.Count - 1; i >= 0; i--)
            {
                try
                {
                    var entity = _instances[i].Entity;
                    if (entity != null && entity.Ped != null && entity.Ped.Handle == handle)
                    {
                        _instances.RemoveAt(i);
                    }
                }
                catch { }
            }
            _pedHandles.Remove(handle);
        }

        /// <summary>Releases a tracked ped: deletes it and unregisters from the survivor system.</summary>
        public void ReleasePed(Ped ped)
        {
            if (ped == null) return;
            try
            {
                if (ped.Exists()) ped.Delete();
            }
            catch { }
            UnregisterPed(ped.Handle);
        }

        public bool TryShop()
        {
            var player = GamePlayer.TryGetPed();
            if (player == null || !player.Exists() || player.IsDead) return false;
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

        /// <summary>Proximity prompt for recruit/orders/shop near survivors.</summary>
        private void TickRecruitPrompt(Ped player)
        {
            try
            {
                if (player == null || !player.Exists() || player.IsDead) return;
                if (player.IsInVehicle()) return;
            }
            catch { return; }
            var playerPos = ToWorld(player.Position);
            SurvivorInstance nearest = null;
            float nearestDist = 3.5f;
            bool traderNear = false;
            foreach (var instance in _instances)
            {
                if (!instance.Entity.IsValid) continue;
                float d = playerPos.DistanceTo(instance.Entity.Status.Position);
                if (d >= nearestDist) continue;
                if (instance.Entity.Status.Type == SurvivorType.Trader) { traderNear = true; continue; }
                nearestDist = d;
                nearest = instance;
            }
            if (nearest == null)
            {
                if (traderNear) DrawPrompt("E Mercador");
                return;
            }
            var status = nearest.Entity.Status;
            if (!status.IsFollower && status.Faction == SurvivorFaction.Hostile) return;
            string label;
            if (status.IsFollower) label = "E Ordens";
            else if (status.State == SurvivorState.Combat) label = "Em combate...";
            else
            {
                var reason = SurvivorPolicy.RecruitBlockReason(FollowerCount, _maxFollowers, status.Faction, status.Type);
                label = reason ?? ("E Recrutar " + status.Type);
            }
            DrawPrompt(label);
        }

        private void DrawPrompt(string label)
        {
            MenuChrome.DrawPrompt(_theme, label, new PointF(640f, 560f), 0.35f);
        }

        /// <summary>Teleports followers to the player (manual regroup).</summary>
        public bool Regroup()
        {
            var player = GamePlayer.TryGetPed();
            if (player == null || !player.Exists() || player.IsDead) return false;
            try
            {
                if (player.IsInVehicle()) { Notify.Show("A pé!"); return true; }
            }
            catch { return false; }
            var playerPos = ToWorld(player.Position);
            var followers = new List<SurvivorInstance>();
            foreach (var instance in _instances)
            {
                if (!instance.Entity.IsValid || !instance.Entity.Status.IsFollower) continue;
                followers.Add(instance);
            }
            if (followers.Count == 0) { Notify.Show("Sem seguidores!"); return true; }
            int moved = 0;
            int skipped = 0;
            for (int i = 0; i < followers.Count; i++)
            {
                var status = followers[i].Entity.Status;
                var ped = followers[i].Entity.Ped;
                if (ped == null || !ped.Exists() || ped.IsDead || status.State == SurvivorState.Combat) { skipped++; continue; }
                bool inVehicle = false;
                try { inVehicle = ped.IsInVehicle(); } catch { }
                // Never rip a follower out of a (possibly moving) vehicle.
                if (inVehicle) { skipped++; continue; }
                var spot = SurvivorPolicy.RegroupSpot(playerPos.X, playerPos.Y, playerPos.Z, i, followers.Count, 2.5f);
                var ground = Extinction.WorldGeometry.TryGetGround(spot.X, spot.Y, playerPos.Z);
                var dest = ground ?? spot;
                try
                {
                    ped.Position = new Vector3(dest.X, dest.Y, dest.Z + 0.5f);
                    moved++;
                }
                catch { }
            }
            Notify.Show(skipped > 0 ? $"Reagrupados ({moved}, {skipped} em combate)" : $"Reagrupados ({moved})");
            Logger.Info("Regrouped {0} followers ({1} skipped in combat).", moved, skipped);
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
                int handle = -1;
                try { handle = nearest.Entity.Ped != null ? nearest.Entity.Ped.Handle : -1; } catch { }
                if (handle >= 0) OpenOrders(handle);
                return true;
            }

            if (status.Faction == SurvivorFaction.Hostile)
            {
                return false;
            }

            if (status.State == SurvivorState.Combat)
            {
                Logger.Info("Survivor {0} cannot join mid-combat.", status.Id);
                Notify.Show("Em combate! Espere acabar.");
                return true;
            }

            if (!SurvivorPolicy.ShouldRecruit(FollowerCount, _maxFollowers, status.Faction, false, status.Type))
            {
                var reason = SurvivorPolicy.RecruitBlockReason(FollowerCount, _maxFollowers, status.Faction, status.Type) ?? "Ele se recusa";
                if (reason == "Grupo cheio") reason = $"Grupo cheio ({FollowerCount}/{_maxFollowers})";
                Logger.Info("Survivor {0} cannot join (followers={1}).", status.Id, FollowerCount);
                Notify.Show(reason);
                return true;
            }

            status.IsFollower = true;
            status.HoldPosition = false;
            status.IsPatroller = false;
            status.State = SurvivorState.Follow;
            status.GuardPoint = status.Position;
            status.TargetPedHandle = -1;
            status.AttackRequested = false;
            Logger.Info("Survivor {0} recruited ({1}/{2}).", status.Id, FollowerCount, _maxFollowers);
            Notify.Show($"Recrutado ({FollowerCount}/{_maxFollowers})");
            try { Survival.PlayerAnims.TryPlay(player, _context.Configuration, "Wave"); } catch { }
            SaveFollowers();
            return true;
        }

        /// <summary>
        /// Recruits an existing street ped (civilian not yet tracked by the
        /// survivor system) as a follower. Returns false when blocked.
        /// </summary>
        public bool RecruitStreetPed(Ped ped)
        {
            if (ped == null || !ped.Exists() || ped.IsDead) return false;
            var player = GamePlayer.TryGetPed();
            if (player == null || !player.Exists()) return false;

            try
            {
                if (ped.Handle == player.Handle) return false;
                if (ped.IsInCombatAgainst(player)) return false;
                if (World.AnimalPed.IsAnimal(ped)) return false;
                if (Function.Call<bool>(Hash.IS_ENTITY_A_MISSION_ENTITY, ped)) return false;
                if (_pedHandles.Contains(ped.Handle)) return false;
                if (FollowerCount >= _maxFollowers) return false;
            }
            catch { return false; }

            try
            {
                var status = new SurvivorStatus(_nextId++, SurvivorType.Civilian, SurvivorFaction.Friendly,
                    ToWorld(ped.Position), Environment.TickCount)
                {
                    MaxHealth = ped.MaxHealth,
                    Health = ped.Health,
                    IsFollower = true,
                    State = SurvivorState.Follow,
                    GuardPoint = ToWorld(ped.Position),
                    ModelName = ped.Model.Hash.ToString()
                };
                var entity = new SurvivorEntity(ped, status, _aiConfig, _context.Logger);
                _instances.Add(new SurvivorInstance(entity));
                _pedHandles.Add(ped.Handle);

                try
                {
                    if (_survivorGroup != null) ped.RelationshipGroup = _survivorGroup;
                }
                catch { }

                try { Extinction.Survival.PlayerAnims.TryPlay(player, _context.Configuration, "Wave"); } catch { }

                SaveFollowers();
                Logger.Info("Street ped {0} recruited as follower ({1}/{2}).", ped.Handle, FollowerCount, _maxFollowers);
                Notify.Show($"Recrutado ({FollowerCount}/{_maxFollowers})");
                return true;
            }
            catch (Exception ex)
            {
                Logger.Debug("Street ped recruit failed: {0}", ex.Message);
                return false;
            }
        }

        public enum FollowerOrder
        {
            Follow = 1,
            Guard = 2,
            Hold = 3,
            Dismiss = 4
        }

        private int _pendingOrderHandle = -1;
        private long _pendingOrderMs;
        private float _orderRadius = 50f;
        private float _vehicleBoardRadius = 15f;

        public void OpenOrders(int pedHandle)
        {
            _pendingOrderHandle = pedHandle;
            _pendingOrderMs = Environment.TickCount;
            Notify.Show("Ordem: 1 Seguir | 2 Guardar | 3 Aguardar | 4 Dispensar");
            Logger.Debug("Orders opened for {0}.", pedHandle);
        }

        public void OpenMassOrders()
        {
            var player = GamePlayer.TryGetPed();
            if (player == null || !player.Exists() || player.IsDead) return;
            _pendingOrderHandle = -2;
            _pendingOrderMs = Environment.TickCount;
            Notify.Show("Ordem ao grupo: 1 Seguir | 2 Guardar | 3 Aguardar");
            Logger.Debug("Mass orders opened.");
        }

        public bool ApplyPendingOrder(int option)
        {
            if (_pendingOrderHandle == -1) return false;
            if (Core.GameClock.ElapsedMs(Environment.TickCount, _pendingOrderMs) > 10000)
            {
                _pendingOrderHandle = -1;
                return false;
            }
            if (option < 1 || option > 4) return false;
            var order = (FollowerOrder)option;
            int handle = _pendingOrderHandle;
            _pendingOrderHandle = -1;
            if (handle == -2)
            {
                if (order == FollowerOrder.Dismiss) return false;
                return OrderNearby(order);
            }
            foreach (var instance in _instances)
            {
                try
                {
                    var entity = instance.Entity;
                    if (entity == null || !entity.IsValid) continue;
                    if (entity.Ped == null || entity.Ped.Handle != handle) continue;
                    // Stale re-follow past the cap (e.g. dismissed via Party
                    // menu while orders were open) must not bypass recruitment.
                    if (order == FollowerOrder.Follow && !entity.Status.IsFollower)
                    {
                        var reason = SurvivorPolicy.RecruitBlockReason(FollowerCount, _maxFollowers, entity.Status.Faction, entity.Status.Type);
                        if (reason != null)
                        {
                            Notify.Show(reason);
                            Logger.Info("Survivor {0} cannot re-follow ({1}).", entity.Status.Id, reason);
                            return false;
                        }
                    }
                    ApplyOrder(entity.Status, order);
                    return true;
                }
                catch { }
            }
            return false;
        }

        private bool OrderNearby(FollowerOrder order)
        {
            var player = GamePlayer.TryGetPed();
            if (player == null || !player.Exists()) return false;
            var playerPos = ToWorld(player.Position);
            int count = 0;
            foreach (var instance in _instances)
            {
                try
                {
                    var status = instance.Entity.Status;
                    if (!status.IsFollower || !instance.Entity.IsValid) continue;
                    if (status.Position.DistanceTo(playerPos) > _orderRadius) continue;
                    ApplyOrder(status, order);
                    count++;
                }
                catch { }
            }
            if (count > 0) Notify.Show($"Ordem: {order} ({count})");
            return count > 0;
        }

        private void ApplyOrder(SurvivorStatus status, FollowerOrder order)
        {
            ApplyOrder(status, order, true);
        }

        private void ApplyOrder(SurvivorStatus status, FollowerOrder order, bool notify)
        {
            switch (order)
            {
                case FollowerOrder.Follow:
                    status.IsFollower = true;
                    status.HoldPosition = false;
                    status.State = SurvivorState.Follow;
                    Logger.Info("Survivor {0} ordered Follow.", status.Id);
                    if (notify) Notify.Show("Seguir!");
                    break;
                case FollowerOrder.Guard:
                    status.HoldPosition = true;
                    status.State = SurvivorState.Guard;
                    status.GuardPoint = status.Position;
                    Logger.Info("Survivor {0} ordered Guard.", status.Id);
                    if (notify) Notify.Show("Guardar aqui!");
                    break;
                case FollowerOrder.Hold:
                    status.HoldPosition = true;
                    status.State = SurvivorState.Hold;
                    Logger.Info("Survivor {0} ordered Hold.", status.Id);
                    if (notify) Notify.Show("Aguardar!");
                    break;
                default:
                    Dismiss(status, notify);
                    break;
            }
            try
            {
                var player = GamePlayer.TryGetPed();
                if (player != null) Survival.PlayerAnims.TryPlay(player, _context.Configuration, "Wave");
            }
            catch { }
            SaveFollowers();
        }

        #region Party menu API (F10 Party submenu)

        /// <summary>Follower count label for the Party submenu header.</summary>
        public string PartySummary()
        {
            try { return $"{FollowerCount}/{_maxFollowers}"; }
            catch { return "?"; }
        }

        /// <summary>Logs one line per survivor (id, type, hp%, dist, weapon, follower, state).</summary>
        public void LogPartyStatus()
        {
            try
            {
                var player = GamePlayer.TryGetPed();
                WorldPosition playerPos = default;
                bool hasPlayerPos = false;
                try
                {
                    if (player != null && player.Exists())
                    {
                        playerPos = ToWorld(player.Position);
                        hasPlayerPos = true;
                    }
                }
                catch { }
                if (_instances.Count == 0) { Notify.Show("Sem sobreviventes!"); return; }
                foreach (var instance in _instances)
                {
                    try
                    {
                        var entity = instance.Entity;
                        if (entity == null) continue;
                        var s = entity.Status;
                        if (s == null) continue;
                        float hpPct = s.MaxHealth > 0 ? (s.Health / s.MaxHealth * 100f) : 0f;
                        string dist = hasPlayerPos ? $"{s.Position.DistanceTo(playerPos):F0}m" : "?";
                        Logger.Info("Party: #{0} {1} hp={2:F0}% {3} arma={4} seguidor={5} estado={6}.",
                            s.Id, s.Type, hpPct, dist,
                            string.IsNullOrEmpty(s.WeaponName) ? "-" : s.WeaponName,
                            s.IsFollower ? "sim" : "nao", s.State);
                    }
                    catch { }
                }
                Notify.Show($"Party: {FollowerCount} seguidor(es) (log)");
            }
            catch (Exception ex) { Logger.Debug("Party status failed: {0}", ex.Message); }
        }

        /// <summary>Orders the nearest follower (3.5m). Shows feedback via Notify.</summary>
        public bool OrderNearest(FollowerOrder order)
        {
            try
            {
                var player = GamePlayer.TryGetPed();
                if (player == null || !player.Exists() || player.IsDead) return false;
                var follower = NearestFollower(player);
                if (follower == null || follower.Entity == null) { Notify.Show("Sem seguidor perto!"); return false; }
                var status = follower.Entity.Status;
                if (status == null) return false;
                ApplyOrder(status, order);
                return true;
            }
            catch (Exception ex) { Logger.Debug("Party order failed: {0}", ex.Message); return false; }
        }

        /// <summary>Orders ALL followers regardless of distance, with a single summary Notify.</summary>
        public bool OrderAll(FollowerOrder order)
        {
            try
            {
                // A mass order supersedes any stale single-ped pending order.
                _pendingOrderHandle = -1;
                int count = 0;
                foreach (var instance in _instances)
                {
                    try
                    {
                        var entity = instance.Entity;
                        if (entity == null || !entity.IsValid) continue;
                        var status = entity.Status;
                        if (status == null || !status.IsFollower) continue;
                        ApplyOrder(status, order, false);
                        count++;
                    }
                    catch { }
                }
                if (count > 0) Notify.Show($"Ordem: {order} ({count})!");
                else Notify.Show("Sem seguidores!");
                return count > 0;
            }
            catch (Exception ex) { Logger.Debug("Party mass order failed: {0}", ex.Message); return false; }
        }

        /// <summary>Restores the nearest follower's health to max (status + ped).</summary>
        public bool HealNearestFollower()
        {
            try
            {
                var player = GamePlayer.TryGetPed();
                if (player == null || !player.Exists() || player.IsDead) return false;
                var follower = NearestFollower(player);
                if (follower == null || follower.Entity == null) { Notify.Show("Sem seguidor perto!"); return false; }
                var status = follower.Entity.Status;
                if (status == null) return false;
                status.Health = status.MaxHealth;
                try
                {
                    var ped = follower.Entity.Ped;
                    if (ped == null || !ped.Exists() || ped.IsDead) { Notify.Show("Ele morreu!"); return false; }
                    ped.MaxHealth = (int)Math.Max(100, status.MaxHealth);
                    ped.Health = ped.MaxHealth;
                }
                catch { }
                Notify.Show("Seguidor curado!");
                Logger.Info("Survivor {0} healed.", status.Id);
                SaveFollowers();
                return true;
            }
            catch (Exception ex) { Logger.Debug("Party heal failed: {0}", ex.Message); return false; }
        }

        /// <summary>Forces all followers to board the player's current vehicle.</summary>
        public bool BoardFollowers()
        {
            try
            {
                var player = GamePlayer.TryGetPed();
                if (player == null || !player.Exists() || player.IsDead) return false;
                Vehicle veh = null;
                try
                {
                    if (!player.IsInVehicle()) { Notify.Show("Entre num veiculo!"); return false; }
                    veh = player.CurrentVehicle;
                }
                catch { return false; }
                if (veh == null || !veh.Exists()) return false;
                int count = 0;
                foreach (var instance in _instances)
                {
                    try
                    {
                        var entity = instance.Entity;
                        if (entity == null || !entity.IsValid) continue;
                        var status = entity.Status;
                        if (status == null || !status.IsFollower) continue;
                        var ped = entity.Ped;
                        if (ped == null || !ped.Exists() || ped.IsDead) continue;
                        try
                        {
                            if (ped.IsInVehicle())
                            {
                                var cur = ped.CurrentVehicle;
                                if (cur != null && cur.Exists() && cur.Handle == veh.Handle) continue;
                            }
                        }
                        catch { continue; }
                        status.LastDriveMs = Environment.TickCount;
                        Function.Call(Hash.TASK_ENTER_VEHICLE, ped, veh, 5000, -2, 2f, 0, 0);
                        count++;
                    }
                    catch { }
                }
                if (count > 0) Notify.Show($"Embarcando ({count})!");
                else Notify.Show("Ninguem para embarcar!");
                return count > 0;
            }
            catch (Exception ex) { Logger.Debug("Party board failed: {0}", ex.Message); return false; }
        }

        /// <summary>Forces all followers to exit their vehicles.</summary>
        public bool ExitFollowers()
        {
            try
            {
                int count = 0;
                foreach (var instance in _instances)
                {
                    try
                    {
                        var entity = instance.Entity;
                        if (entity == null || !entity.IsValid) continue;
                        var status = entity.Status;
                        if (status == null || !status.IsFollower) continue;
                        var ped = entity.Ped;
                        if (ped == null || !ped.Exists() || ped.IsDead) continue;
                        Vehicle veh = null;
                        try
                        {
                            if (!ped.IsInVehicle()) continue;
                            veh = ped.CurrentVehicle;
                        }
                        catch { continue; }
                        if (veh == null || !veh.Exists()) continue;
                        status.LastDriveMs = Environment.TickCount;
                        Function.Call(Hash.TASK_LEAVE_VEHICLE, ped, veh, 0);
                        count++;
                    }
                    catch { }
                }
                if (count > 0) Notify.Show($"Desembarcando ({count})!");
                else Notify.Show("Ninguem em veiculo!");
                return count > 0;
            }
            catch (Exception ex) { Logger.Debug("Party exit failed: {0}", ex.Message); return false; }
        }

        #endregion

        public bool GiveWeaponToFollower()
        {
            var player = GamePlayer.TryGetPed();
            if (player == null || !player.Exists() || player.IsDead) return false;
            // H is also the game's headlight key: while driving it must only
            // toggle headlights, never strip the driver's weapon mid-drive.
            try { if (player.IsInVehicle()) return false; } catch { return false; }
            uint current = 0;
            try { current = Function.Call<uint>(Hash.GET_CURRENT_PED_WEAPON, player, true); } catch { return false; }
            string name = null;
            try { name = Core.WeaponNames.ToId(Enum.GetName(typeof(WeaponHash), current)); } catch { }
            if (string.IsNullOrEmpty(name) || name.Equals("WEAPON_UNARMED", StringComparison.OrdinalIgnoreCase))
            {
                Notify.Show("Sem arma na mao!");
                return true;
            }
            var survival = ResolveSurvivalManager();
            if (survival == null) return false;
            var follower = NearestFollower(player);
            if (follower == null || follower.Entity == null) return false;
            int ammo = 0;
            try { ammo = Function.Call<int>(Hash.GET_AMMO_IN_PED_WEAPON, player, current); } catch { }
            int storedAmmo = survival.Inventory.Get("AMMO:" + name);
            if (storedAmmo > int.MaxValue - ammo) return false;
            try
            {
                var status = follower.Entity.Status;
                if (status == null) return false;
                // Give-before-take: the player's gun is only removed after the
                // follower is confirmed armed, so an ArmPed failure destroys nothing.
                if (!ArmPed(follower.Entity.Ped, name, Math.Max(1, ammo + storedAmmo))) return false;
                if (survival.IsWeaponEquippedInSlot(name))
                {
                    if (!survival.TryDetachEquippedWeapon(name, out _))
                    {
                        try { Function.Call(Hash.REMOVE_WEAPON_FROM_PED, follower.Entity.Ped, current); }
                        catch (Exception rollbackEx) { Logger.Warning("Could not roll back follower weapon handoff: {0}", rollbackEx.Message); }
                        return false;
                    }
                }
                else
                {
                    Function.Call(Hash.REMOVE_WEAPON_FROM_PED, player, current);
                    if (Function.Call<bool>(Hash.HAS_PED_GOT_WEAPON, player, current, false))
                    {
                        try { Function.Call(Hash.REMOVE_WEAPON_FROM_PED, follower.Entity.Ped, current); }
                        catch (Exception rollbackEx) { Logger.Warning("Could not roll back follower weapon handoff: {0}", rollbackEx.Message); }
                        return false;
                    }
                }
                status.WeaponName = name;
                Notify.Show("Arma entregue!");
                Logger.Info("Survivor {0} received {1}.", status.Id, name);
                return true;
            }
            catch (Exception ex) { Logger.Debug("Give weapon to follower failed: {0}", ex.Message); return false; }
        }

        public bool TakeWeaponFromFollower()
        {
            var player = GamePlayer.TryGetPed();
            if (player == null || !player.Exists() || player.IsDead) return false;
            // Same rationale as GiveWeaponToFollower: never juggle weapons
            // while driving; J must be a no-op inside vehicles.
            try { if (player.IsInVehicle()) return false; } catch { return false; }
            var follower = NearestFollower(player);
            if (follower == null || follower.Entity == null) return false;
            var ped = follower.Entity.Ped;
            uint current = 0;
            try { current = Function.Call<uint>(Hash.GET_CURRENT_PED_WEAPON, ped, true); } catch { return false; }
            string name = null;
            try { name = Core.WeaponNames.ToId(Enum.GetName(typeof(WeaponHash), current)); } catch { }
            if (string.IsNullOrEmpty(name) || name.Equals("WEAPON_UNARMED", StringComparison.OrdinalIgnoreCase))
            {
                Notify.Show("Ele esta desarmado!");
                return true;
            }
            int ammo = 0;
            try { ammo = Function.Call<int>(Hash.GET_AMMO_IN_PED_WEAPON, ped, current); } catch { }
            var survival = ResolveSurvivalManager();
            if (survival == null) return false;
            bool owned;
            int previousAmmo = 0;
            try
            {
                // Give-before-take: grant the player first; the follower is
                // only disarmed (and its status cleared) once that succeeded.
                owned = Function.Call<bool>(Hash.HAS_PED_GOT_WEAPON, player, current, false);
                if (owned) previousAmmo = Math.Max(0, Function.Call<int>(Hash.GET_AMMO_IN_PED_WEAPON, player, current));
                if (!owned) Function.Call(Hash.GIVE_WEAPON_TO_PED, player, current, Math.Max(1, ammo), false, false);
                else if (ammo > 0) Function.Call(Hash.ADD_AMMO_TO_PED, player, current, ammo);
            }
            catch (Exception ex) { Logger.Debug("Take weapon grant failed: {0}", ex.Message); return false; }
            if (!survival.TryStoreWeaponLoot(name, 0, out _))
            {
                try
                {
                    if (owned) player.Weapons[(WeaponHash)current].Ammo = previousAmmo;
                    else Function.Call(Hash.REMOVE_WEAPON_FROM_PED, player, current);
                }
                catch (Exception ex) { Logger.Warning("Could not roll back failed weapon transfer: {0}", ex.Message); }
                return false;
            }
            try { Function.Call(Hash.REMOVE_WEAPON_FROM_PED, ped, current); } catch { }
            try
            {
                var takeStatus = follower.Entity.Status;
                if (takeStatus == null) return false;
                takeStatus.WeaponName = string.Empty;
                Notify.Show("Arma tomada!");
                Logger.Info("Survivor {0} disarmed ({1}).", takeStatus.Id, name);
                return true;
            }
            catch (Exception ex) { Logger.Debug("Take weapon from follower failed: {0}", ex.Message); return false; }
        }

        private SurvivalManager ResolveSurvivalManager()
        {
            try { return _context.Services.Resolve<SurvivalManager>(); }
            catch (Exception ex)
            {
                Logger.Warning("Could not resolve survival inventory for weapon transfer: {0}", ex.Message);
                return null;
            }
        }

        private SurvivorInstance NearestFollower(Ped player)
        {
            SurvivorInstance nearest = null;
            float nearestDist = 3.5f;
            try
            {
                var playerPos = ToWorld(player.Position);
                foreach (var instance in _instances)
                {
                    if (!instance.Entity.Status.IsFollower || !instance.Entity.IsValid) continue;
                    float d = playerPos.DistanceTo(instance.Entity.Status.Position);
                    if (d < nearestDist) { nearestDist = d; nearest = instance; }
                }
            }
            catch { }
            return nearest;
        }

        private void Dismiss(SurvivorStatus status, bool notify)
        {
            status.IsFollower = false;
            status.HoldPosition = false;
            status.IsPatroller = false;
            status.State = SurvivorState.Guard;
            status.GuardPoint = status.Position;
            Logger.Info("Survivor {0} dismissed.", status.Id);
            if (notify) Notify.Show("Dispensado");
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
            if (IsSafePosition(pos.Value)) return;
            Spawn(pos.Value, null, nowMs);
        }

        /// <summary>
        /// Spawns a hostile foot patrol: a Bandit group sharing one anchor,
        /// each walking waypoints until it sees a threat.
        /// </summary>
        private void MaybeSpawnPatrol(Ped player, long nowMs)
        {
            int ambient = 0;
            foreach (var i in _instances)
            {
                if (!i.Entity.Status.IsFollower) ambient++;
            }
            if (!PatrolPolicy.ShouldSpawnPatrol(_random.NextDouble(), _patrolChance, ambient, _maxSurvivors)) return;
            var pos = RingPoint(ToWorld(player.Position), _spawnRingMin, _spawnRingMax);
            if (pos == null) return;
            if (IsSafePosition(pos.Value)) return;
            int want = PatrolPolicy.GroupSize(_random.NextDouble(), _patrolGroupMin, _patrolGroupMax);
            int spawned = 0;
            for (int i = 0; i < want; i++)
            {
                var p = RingPoint(pos.Value, 2f, 6f) ?? pos.Value;
                var ped = SpawnAt(p, SurvivorType.Bandit, false);
                if (ped == null || _instances.Count == 0) continue;
                var status = _instances[_instances.Count - 1].Entity.Status;
                status.IsPatroller = true;
                status.State = SurvivorState.Patrol;
                status.PatrolAnchor = pos.Value;
                status.PatrolWaypoint = PatrolPolicy.NextWaypoint(pos.Value, _patrolRadius, _random.NextDouble(), _random.NextDouble());
                AttachPatrolBlip(ped);
                spawned++;
            }
            if (spawned > 0) Logger.Info("Hostile patrol spawned ({0}) at {1}.", spawned, pos.Value);
        }

        private void AttachPatrolBlip(Ped ped)
        {
            try
            {
                if (ped == null || !ped.Exists()) return;
                int handle = ped.Handle;
                if (_patrolBlips.ContainsKey(handle)) return;
                var blip = Function.Call<Blip>(Hash.ADD_BLIP_FOR_ENTITY, handle);
                if (blip == null) return;
                blip.Sprite = BlipSprite.Standard;
                blip.Color = BlipColor.Red;
                blip.Name = "Patrulha hostil";
                _patrolBlips[handle] = blip;
            }
            catch (Exception ex) { Logger.Debug("Patrol blip failed: {0}", ex.Message); }
        }

        private void PrunePatrolBlips()
        {
            if (_patrolBlips.Count == 0) return;
            var dead = new List<int>();
            foreach (var kv in _patrolBlips)
            {
                if (!_pedHandles.Contains(kv.Key)) dead.Add(kv.Key);
            }
            foreach (int handle in dead)
            {
                try
                {
                    if (_patrolBlips.TryGetValue(handle, out var blip) && blip != null)
                    {
                        try { blip.Delete(); } catch { }
                    }
                }
                catch { }
                _patrolBlips.Remove(handle);
            }
        }

        private void ClearPatrolBlips()
        {
            foreach (var kv in _patrolBlips)
            {
                try { kv.Value?.Delete(); } catch { }
            }
            _patrolBlips.Clear();
        }

        private bool IsSafePosition(Core.WorldPosition pos)
        {
            try
            {
                if (_zoneManager == null) _zoneManager = _context.Services.Resolve<Zones.ZoneManager>();
                if (_zoneManager != null && Zones.ZonePolicy.IsSafePosition(pos, _zoneManager.Zones)) return true;
                var shelter = _context.Services.Resolve<Shelter.ShelterManager>();
                return shelter != null && shelter.IsInTentSafezone(pos);
            }
            catch { return false; }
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

        public Ped SpawnAt(WorldPosition pos, SurvivorType type, bool guard, bool hostile = false, string weaponOverride = null, float leashRadius = 0f)
        {
            long nowMs = Environment.TickCount;
            var ped = Spawn(pos, type, nowMs, hostile: hostile, weaponOverride: weaponOverride, leashRadius: leashRadius);
            if (ped == null || _instances.Count == 0) return ped;
            if (guard)
            {
                var status = _instances[_instances.Count - 1].Entity.Status;
                status.State = SurvivorState.Guard;
                status.GuardPoint = pos;
            }
            return ped;
        }

        private Ped Spawn(WorldPosition pos, SurvivorType? forceType, long nowMs, string modelOverride = null, float? healthOverride = null, bool asFollower = false, bool hostile = false, string weaponOverride = null, float leashRadius = 0f)
        {
            var type = forceType ?? PickType();
            var config = _typeConfigs[type];
            string modelName = null;
            if (!string.IsNullOrEmpty(modelOverride))
            {
                int idx = Array.FindIndex(config.PedModels, m => m.Equals(modelOverride, StringComparison.OrdinalIgnoreCase));
                modelName = idx >= 0 ? config.PedModels[idx] : modelOverride;
            }
            if (modelName == null)
            {
                if (hostile || type == SurvivorType.Bandit)
                {
                    bool elite = type == SurvivorType.Military;
                    modelName = World.HostileLoadoutPolicy.PickSkin(_random.NextDouble(), elite);
                }
                else
                {
                    if (config.PedModels.Length == 0) return null;
                    modelName = config.PedModels[_random.Next(config.PedModels.Length)];
                }
            }

            Ped ped;
            try
            {
                var model = new Model(modelName);
                if (!model.IsValid) return null;
                model.Request(5000);
                long start = Environment.TickCount;
                while (!model.IsLoaded && Environment.TickCount - start < 5000)
                {
                    GTA.Script.Yield();
                }
                if (!model.IsLoaded) return null;
                ped = GTA.World.CreatePed(model, new Vector3(pos.X, pos.Y, pos.Z), _random.Next(360));
                model.MarkAsNoLongerNeeded();
                if (ped == null || !ped.Exists()) return null;
            }
            catch (Exception ex) { Logger.Debug("Survivor spawn failed: {0}", ex.Message); return null; }

            var status = new SurvivorStatus(_nextId++, type, hostile ? SurvivorFaction.Hostile : config.Faction, pos, nowMs)
            {
                MaxHealth = config.MaxHealth,
                Health = healthOverride.HasValue ? Math.Min(config.MaxHealth, Math.Max(1f, healthOverride.Value)) : config.MaxHealth,
                IsFollower = asFollower,
                State = asFollower ? SurvivorState.Follow : SurvivorState.Idle,
                ModelName = modelName,
                LeashRadius = leashRadius
            };
            var entity = new SurvivorEntity(ped, status, _aiConfig, _context.Logger);
            _instances.Add(new SurvivorInstance(entity));
            _pedHandles.Add(ped.Handle);
            try
            {
                int maxHp = Math.Max(1, (int)status.MaxHealth);
                ped.MaxHealth = maxHp;
                ped.Health = Math.Max(1, Math.Min(maxHp, (int)status.Health));
            }
            catch (Exception ex) { Logger.Debug("Survivor health failed: {0}", ex.Message); }

            try
            {
                var group = status.Faction == SurvivorFaction.Hostile && _banditGroup != null ? _banditGroup : _survivorGroup;
                if (group != null) ped.RelationshipGroup = group;
                if (type == SurvivorType.Trader) Function.Call(Hash.SET_ENTITY_AS_MISSION_ENTITY, ped, true, true);
            }
            catch (Exception ex) { Logger.Debug("Survivor group failed: {0}", ex.Message); }
            if (status.Faction == SurvivorFaction.Hostile)
            {
                status.WeaponName = !string.IsNullOrEmpty(weaponOverride) ? weaponOverride : PickLoadoutWeapon();
                ArmPed(ped, status.WeaponName, _random.Next(_loadoutAmmoMin, _loadoutAmmoMax + 1));
                ApplyHostileCombatSetup(ped, type == SurvivorType.Military, status.WeaponName);
            }
            else
            {
                status.WeaponName = config.Weapon ?? string.Empty;
                if (!string.IsNullOrEmpty(config.Weapon)) ArmPed(ped, config.Weapon, 120);
            }

            Logger.Info("Survivor {0} spawned ({1}/{2}).", status.Id, type, config.Faction);
            return ped;
        }

        public bool ArmPed(Ped ped, string weaponName, int ammo)
        {
            try
            {
                if (ped == null || !ped.Exists()) return false;
                if (string.IsNullOrEmpty(weaponName) || !TryParseWeapon(weaponName, out var hash)) return false;
                for (int attempt = 0; attempt < 2; attempt++)
                {
                    try
                    {
                        Function.Call(Hash.GIVE_WEAPON_TO_PED, ped, (uint)hash, Math.Max(1, ammo), false, false);
                        Function.Call(Hash.SET_CURRENT_PED_WEAPON, ped, (uint)hash, true);
                        if (Function.Call<bool>(Hash.HAS_PED_GOT_WEAPON, ped, (uint)hash, false)) return true;
                    }
                    catch (Exception ex) { Logger.Debug("Survivor weapon attempt failed: {0}", ex.Message); }
                }
                Logger.Warning("Survivor kept unarmed ({0}).", weaponName);
                return false;
            }
            catch (Exception ex) { Logger.Debug("Survivor weapon failed: {0}", ex.Message); return false; }
        }

        public string PickLoadoutWeapon()
        {
            if (_loadoutWeapons.Count == 0) return "WEAPON_PISTOL";
            return _loadoutWeapons[_random.Next(_loadoutWeapons.Count)];
        }

        private void ApplyHostileCombatSetup(Ped ped, bool elite, string weaponName)
        {
            if (ped == null || !ped.Exists()) return;
            try
            {
                var stats = World.HostileLoadoutPolicy.RollStats(_random.NextDouble(), elite);
                ped.Armor = stats.Armor;
                ped.Accuracy = stats.Accuracy;
                Function.Call(Hash.SET_PED_SHOOT_RATE, ped, stats.ShootRate);
                Function.Call(Hash.SET_PED_COMBAT_ABILITY, ped, stats.CombatAbility);
                Function.Call(Hash.SET_PED_COMBAT_ATTRIBUTES, ped, 5, true);
                Function.Call(Hash.SET_PED_COMBAT_ATTRIBUTES, ped, 46, true);
                Function.Call(Hash.SET_PED_RANDOM_COMPONENT_VARIATION, ped, 0);
                Function.Call(Hash.SET_PED_RANDOM_PROPS, ped, 0);
                if (TryParseWeapon(weaponName, out var hash))
                {
                    try { Function.Call(Hash.SET_PED_WEAPON_TINT_INDEX, ped, (uint)hash, stats.TintIndex); } catch { }
                    foreach (uint comp in World.HostileLoadoutPolicy.GetAttachmentsFor(hash))
                    {
                        try { Function.Call(Hash.GIVE_WEAPON_COMPONENT_TO_PED, ped, (uint)hash, comp); } catch { }
                    }
                }
            }
            catch (Exception ex) { Logger.Debug("Hostile combat setup failed: {0}", ex.Message); }
        }

        public bool ArmPedRandom(Ped ped)
        {
            return ArmPed(ped, PickLoadoutWeapon(), _random.Next(_loadoutAmmoMin, _loadoutAmmoMax + 1));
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
                    if (Core.GameClock.ElapsedMs(nowMs, status.DeathTimeMs) > 30000)
                    {
                        bool wasFollower = status.IsFollower;
                        entity.Delete();
                        RemoveAt(i);
                        if (wasFollower) SaveFollowers();
                    }
                    continue;
                }

                if (status.IsFollower && HandleFollowerVehicle(instance, player, playerPos, nowMs)) continue;
                var perception = BuildPerception(instance, player, playerPos);
                Ped threat = ResolvePed(status.TargetPedHandle);
                TryHostileDrive(instance, player, playerPos, nowMs);
                _ai.Update(status, perception, nowMs);
                entity.ApplyState(_ai, player, threat, nowMs);
                if (status.State == SurvivorState.Patrol && status.IsPatroller
                    && PatrolPolicy.Arrived(status.Position.DistanceTo(status.PatrolWaypoint), _aiConfig.PatrolArriveRadius))
                {
                    status.PatrolWaypoint = PatrolPolicy.NextWaypoint(status.PatrolAnchor, _patrolRadius, _random.NextDouble(), _random.NextDouble());
                    try { entity.RetaskPatrol(); } catch { }
                }
            }
        }

        private bool HandleFollowerVehicle(SurvivorInstance instance, Ped player, WorldPosition playerPos, long nowMs)
        {
            try
            {
                var status = instance.Entity.Status;
                var ped = instance.Entity.Ped;
                if (ped == null || !ped.Exists() || ped.IsDead) return false;
                bool playerInVeh = false;
                Vehicle playerVeh = null;
                float speed = 0f;
                try
                {
                    playerInVeh = player.IsInVehicle();
                    if (playerInVeh)
                    {
                        playerVeh = player.CurrentVehicle;
                        if (playerVeh != null && playerVeh.Exists()) speed = playerVeh.Speed;
                    }
                }
                catch { return false; }
                bool folInVeh = false;
                try { folInVeh = ped.IsInVehicle(); } catch { }
                if (playerInVeh)
                {
                    if (folInVeh || playerVeh == null || !playerVeh.Exists()) return false;
                    float dist = status.Position.DistanceTo(playerPos);
                    if (!FollowerVehiclePolicy.ShouldBoard(true, speed, dist, _vehicleBoardRadius, 5f)) return false;
                    if (Core.GameClock.ElapsedMs(nowMs, status.LastDriveMs) < 3000) return false;
                    status.LastDriveMs = nowMs;
                    try { Function.Call(Hash.TASK_ENTER_VEHICLE, ped, playerVeh, 5000, -2, 2f, 0, 0); } catch { return false; }
                    return true;
                }
                if (!folInVeh) return false;
                if (!FollowerVehiclePolicy.ShouldExit(playerInVeh)) return false;
                if (Core.GameClock.ElapsedMs(nowMs, status.LastDriveMs) < 3000) return false;
                status.LastDriveMs = nowMs;
                try
                {
                    var veh = ped.CurrentVehicle;
                    if (veh != null && veh.Exists()) Function.Call(Hash.TASK_LEAVE_VEHICLE, ped, veh, 0);
                }
                catch { }
                return true;
            }
            catch { return false; }
        }

        private void TryHostileDrive(SurvivorInstance instance, Ped player, WorldPosition playerPos, long nowMs)
        {
            try
            {
                var status = instance.Entity.Status;
                if (status.Faction != SurvivorFaction.Hostile || status.IsFollower) return;
                if (Core.GameClock.ElapsedMs(nowMs, status.LastDriveMs) < 3000) return;
                var ped = instance.Entity.Ped;
                if (ped == null || !ped.Exists() || ped.IsDead) return;
                Vehicle veh = null;
                try { veh = ped.CurrentVehicle; } catch { }
                if (veh == null || !veh.Exists()) return;
                try { if (veh.Driver == null || veh.Driver.Handle != ped.Handle) return; } catch { return; }
                if (player == null || !player.Exists() || player.IsDead) return;
                if (status.Position.DistanceTo(playerPos) > 150f) return;
                status.LastDriveMs = nowMs;
                var p = player.Position;
                try { ped.Task.DriveTo(veh, p, 25f, 75f); } catch { }
                BoardSquad(veh, status.Position);
            }
            catch { }
        }

        private void BoardSquad(Vehicle veh, WorldPosition driverPos)
        {
            int boarded = 0;
            foreach (var instance in _instances)
            {
                if (boarded >= 3) break;
                try
                {
                    var status = instance.Entity.Status;
                    if (status.Faction != SurvivorFaction.Hostile || status.IsFollower) continue;
                    if (status.State == SurvivorState.Dead) continue;
                    var ped = instance.Entity.Ped;
                    if (ped == null || !ped.Exists() || ped.IsDead) continue;
                    try { if (ped.IsInVehicle()) continue; } catch { continue; }
                    if (status.Position.DistanceTo(driverPos) > 12f) continue;
                    Function.Call(Hash.TASK_ENTER_VEHICLE, ped, veh, 4000, -2, 2f, 0, 0);
                    boarded++;
                }
                catch { }
            }
            if (boarded > 0) Logger.Debug("Hostile squad boarded ({0}).", boarded);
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
            try
            {
                if (entity.Ped != null) _pedHandles.Remove(entity.Ped.Handle);
                if (entity.OriginalPedHandle >= 0) _pedHandles.Remove(entity.OriginalPedHandle);
            }
            catch { }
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
                    return new SurvivorTypeConfig { Type = type, Faction = SurvivorFaction.Friendly, Chance = 0.1, MaxHealth = 100, Weapon = "WEAPON_PISTOL", PedModels = new[] { "S_M_M_DOCTOR_01", "S_F_M_NURSE_01" } };
                case SurvivorType.Police:
                    return new SurvivorTypeConfig { Type = type, Faction = SurvivorFaction.Friendly, Chance = 0.12, MaxHealth = 150, Weapon = "WEAPON_PISTOL", PedModels = new[] { "S_M_Y_COP_01", "S_F_Y_COP_01" } };
                case SurvivorType.Military:
                    return new SurvivorTypeConfig { Type = type, Faction = SurvivorFaction.Friendly, Chance = 0.08, MaxHealth = 200, Weapon = "WEAPON_CARBINERIFLE", PedModels = new[] { "S_M_M_MARINE_01", "S_M_Y_MARINE_01" } };
                case SurvivorType.Bandit:
                    return new SurvivorTypeConfig { Type = type, Faction = SurvivorFaction.Hostile, Chance = 0.15, MaxHealth = 120, Weapon = "WEAPON_PISTOL", PedModels = new[] { "A_M_M_HILLBILLY_01", "A_M_Y_STBLA_01" } };
                case SurvivorType.Trader:
                    return new SurvivorTypeConfig { Type = type, Faction = SurvivorFaction.Neutral, Chance = 0.05, MaxHealth = 150, PedModels = new[] { "A_M_M_HASJEW_01", "A_F_M_BUSINESS_02" } };
                default:
                    return new SurvivorTypeConfig { Type = type, Faction = SurvivorFaction.Neutral, Chance = 0.35, MaxHealth = 100, Weapon = "WEAPON_PISTOL", PedModels = new[] { "A_M_M_HILLBILLY_01", "A_M_M_TRAMP_01", "A_F_M_BUM_01" } };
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
            if (Enum.TryParse<WeaponHash>(Core.WeaponNames.Normalize(name), true, out hash)) return true;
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
            try { ClearPatrolBlips(); } catch { }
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
