using System;
using System.Collections.Generic;
using System.Drawing;
using Extinction.Core;
using Extinction.Survival;
using Extinction.UI;
using Extinction.Zones;
using GTA;
using GTA.Math;
using GTA.Native;
using GTA.UI;

namespace Extinction.Loot
{
    public sealed class LootManager : IGameSystem, IFrequencyTickable
    {
        private readonly GameContext _context;
        private readonly Dictionary<string, LootTable> _tables = new Dictionary<string, LootTable>(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<string, int> _ammoPerFind = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        private readonly List<LootSpot> _spots = new List<LootSpot>();
        private readonly HashSet<int> _lootedPeds = new HashSet<int>();
        private readonly HashSet<int> _lootedVehicles = new HashSet<int>();
        private readonly Dictionary<string, long> _spotNextMs = new Dictionary<string, long>(StringComparer.OrdinalIgnoreCase);
        private readonly Random _rng = new Random();
        private readonly HashSet<string> _lootedShelfKeys = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        private SurvivalManager _survivalManager;
        private ZoneManager _zoneManager;
        private MenuTheme _theme = MenuTheme.Default();
        private Model[] _shelfModels = Array.Empty<Model>();
        private float _shelfScanRadius = ShelfLootPolicy.DefaultScanRadius;
        private float _shelfInteractRadius = ShelfLootPolicy.DefaultInteractRadius;
        private long _shelfScanIntervalMs = ShelfLootPolicy.DefaultScanMs;
        private long _lastShelfScanMs;
        private Prop _nearestShelf;
        private string _nearestShelfKey;
        private float _nearestShelfDist = float.MaxValue;

        private float _promptRadius = 3f;
        private long _corpseLootCapMs = 300000;
        private long _scanIntervalMs = 250;
        private long _spotCooldownMs = 600000;
        private int _defaultAmmo = 60;
        private long _lastScanMs;
        private long _lastLootMs;
        private long _lastPruneMs;
        private string _promptLabel;

        public LootManager(GameContext context) { _context = context; }

        public TickFrequency TickFrequency => TickFrequency.EveryFrame;

        private Logger Logger => _context.Logger;

        public void Initialize()
        {
            var cfg = _context.Configuration;
            _theme = MenuTheme.FromConfig(cfg);
            _promptRadius = Math.Max(1f, (float)cfg.GetDouble("Loot", "PromptRadius", 3.0));
            _corpseLootCapMs = Math.Max(60000, cfg.GetInt("Despawn", "CorpseLootCapMs", 300000));
            _scanIntervalMs = Math.Max(100, cfg.GetInt("Loot", "ScanMs", 250));
            _spotCooldownMs = Math.Max(0, cfg.GetInt("Loot", "SpotCooldownMs", 600000));
            _defaultAmmo = Math.Max(1, cfg.GetInt("Loot", "DefaultAmmo", 20));
            _repairMs = Math.Max(2000, cfg.GetInt("Loot", "RepairMs", 7000));
            _shelfScanRadius = Math.Max(1f, (float)cfg.GetDouble("Loot", "ShelfScanRadius", ShelfLootPolicy.DefaultScanRadius));
            _shelfInteractRadius = Math.Max(0.5f, (float)cfg.GetDouble("Loot", "ShelfInteractRadius", ShelfLootPolicy.DefaultInteractRadius));
            _shelfScanIntervalMs = Math.Max(100, cfg.GetInt("Loot", "ShelfScanMs", ShelfLootPolicy.DefaultScanMs));
            var shelfNames = ShelfLootPolicy.ParseModels(cfg.GetString("Loot", "ShelfModels", ShelfLootPolicy.DefaultModelsCsv));
            var shelfList = new List<Model>();
            for (int i = 0; i < shelfNames.Length; i++)
            {
                try
                {
                    var model = new Model(shelfNames[i]);
                    if (model.IsValid) shelfList.Add(model);
                }
                catch { }
            }
            _shelfModels = shelfList.ToArray();
            _lootedShelfKeys.Clear();
            _nearestShelf = null;
            _nearestShelfKey = null;
            _nearestShelfDist = float.MaxValue;

            _tables.Clear();
            foreach (var section in cfg.GetSectionNames())
            {
                if (!section.StartsWith("Loot.", StringComparison.OrdinalIgnoreCase)) continue;
                var tableName = section.Substring(5).Trim();
                if (string.IsNullOrEmpty(tableName)
                    || tableName.Equals("Ammo", StringComparison.OrdinalIgnoreCase)
                    || tableName.Equals("Amount", StringComparison.OrdinalIgnoreCase)) continue;
                var table = new LootTable(tableName);
                foreach (var key in cfg.GetKeys(section))
                {
                    double weight = cfg.GetDouble(section, key, 0);
                    if (weight <= 0) continue;
                    table.Items.Add(new LootItem(key, LootItem.Classify(key), weight));
                }
                if (table.Items.Count > 0) _tables[tableName] = table;
            }

            _ammoPerFind.Clear();
            foreach (var key in cfg.GetKeys("Loot.Ammo"))
            {
                int ammo = cfg.GetInt("Loot.Ammo", key, _defaultAmmo);
                if (ammo > 0) _ammoPerFind[key] = ammo;
            }

            _spots.Clear();
            foreach (var section in cfg.GetSectionNames())
            {
                string name = null;
                string anim = string.Empty;
                if (section.StartsWith("LootSpot.", StringComparison.OrdinalIgnoreCase))
                {
                    name = section.Substring(9).Trim();
                }
                else if (section.StartsWith("ShelfSpot.", StringComparison.OrdinalIgnoreCase))
                {
                    name = "Shelf." + section.Substring(10).Trim();
                    anim = "Robbery";
                }
                else continue;
                if (string.IsNullOrEmpty(name) || name.Equals("Shelf.", StringComparison.OrdinalIgnoreCase)) continue;
                if (!ZonePolicy.TryParseCenter(cfg.GetString(section, "Pos", "0,0,0"), out var pos))
                {
                    Logger.Warning("LootSpot {0}: invalid Pos skipped.", name);
                    continue;
                }
                float radius = Math.Max(1f, (float)cfg.GetDouble(section, "Radius", 3.0));
                string table = cfg.GetString(section, "Table", "Store");
                long cooldown = cfg.GetInt(section, "CooldownMs", (int)_spotCooldownMs);
                string animOverride = cfg.GetString(section, "Anim", anim);
                _spots.Add(new LootSpot(name, pos, radius, table, cooldown, 0, false, animOverride));
            }

            Logger.Info("Loot system initialized ({0} tables, {1} spots, {2} shelf models).", _tables.Count, _spots.Count, _shelfModels.Length);
        }

        private Vehicle _repairVeh;
        private long _repairStartMs;
        private long _repairMs = 7000;
        private float _repairHealthAtStart;

        private readonly List<Vector3> _sensedLootPositions = new List<Vector3>();

        public void Tick()
        {
            long nowMs = Environment.TickCount;
            if (Core.GameClock.ElapsedMs(nowMs, _lastScanMs) >= _scanIntervalMs)
            {
                _lastScanMs = nowMs;
                Scan(nowMs);
            }
            UpdateRepair(nowMs);
            DrawSensedLootMarkers();
            if (!string.IsNullOrEmpty(_promptLabel))
            {
                DrawPrompt(_promptLabel);
            }
        }

        private void DrawSensedLootMarkers()
        {
            if (_sensedLootPositions.Count == 0) return;
            try
            {
                var color = Color.FromArgb(180, 235, 195, 95);
                for (int i = 0; i < _sensedLootPositions.Count; i++)
                {
                    var pos = _sensedLootPositions[i];
                    GTA.World.DrawMarker(
                        MarkerType.ChevronUpx1,
                        new Vector3(pos.X, pos.Y, pos.Z + 1.15f),
                        Vector3.Zero,
                        new Vector3(180f, 0f, 0f),
                        new Vector3(0.28f, 0.28f, 0.28f),
                        color);
                }
            }
            catch { }
        }

        public bool TryRepair()
        {
            var player = GamePlayer.TryGetPed();
            if (player == null || !player.Exists() || player.IsDead) return false;
            try { if (player.IsInVehicle()) return false; } catch { }
            var playerPos = ToWorld(player.Position);

            Vehicle nearest = null;
            float nearestDist = 3.5f;
            try
            {
                foreach (var veh in GTA.World.GetNearbyVehicles(player.Position, 3.5f))
                {
                    try
                    {
                        if (veh == null || !veh.Exists()) continue;
                        float d = playerPos.DistanceTo(ToWorld(veh.Position));
                        if (d < nearestDist) { nearestDist = d; nearest = veh; }
                    }
                    catch { }
                }
            }
            catch { }
            if (nearest == null) return false;

            float engine;
            float body;
            try
            {
                engine = nearest.EngineHealth;
                body = nearest.BodyHealth;
            }
            catch { return false; }
            if (engine >= 990f && body >= 990f)
            {
                Notify.Show("Integro!");
                return true;
            }
            var survival = Survival();
            if (survival == null) return false;
            if (survival.Inventory.Get("RepairKit") <= 0)
            {
                Notify.Show("Sem kit reparo!");
                return true;
            }
            if (_repairVeh != null) return true;
            _repairVeh = nearest;
            _repairStartMs = Environment.TickCount;
            _repairHealthAtStart = Math.Min(engine, body);
            try { Function.Call(Hash.SET_VEHICLE_DOOR_OPEN, nearest, 4, false, false); } catch { }
            try { Extinction.Survival.PlayerAnims.TryPlay(player, _context.Configuration, "Repair"); } catch { }
            Notify.Show("Reparando... nao se mova!");
            Logger.Info("Repair started.");
            return true;
        }

        private void UpdateRepair(long nowMs)
        {
            if (_repairVeh == null) return;
            var player = GamePlayer.TryGetPed();
            bool abort = player == null || !player.Exists() || player.IsDead;
            float health = 0f;
            if (!abort)
            {
                try
                {
                    if (player.IsInVehicle()) abort = true;
                    else if (!_repairVeh.Exists()) abort = true;
                    else if (IsPlayerFarFrom(player, _repairVeh)) abort = true;
                    else
                    {
                        health = Math.Min(_repairVeh.EngineHealth, _repairVeh.BodyHealth);
                        if (health < _repairHealthAtStart - 1f) abort = true;
                    }
                }
                catch { abort = true; }
            }
            if (abort)
            {
                AbortRepair("Interrompido!");
                return;
            }
            long elapsed = Core.GameClock.ElapsedMs(nowMs, _repairStartMs);
            if (elapsed < _repairMs)
            {
                _promptLabel = $"Reparando {Math.Max(0, (_repairMs - elapsed + 999) / 1000)}s... fique perto!";
                return;
            }
            var survival = Survival();
            if (survival == null || survival.Inventory.Get("RepairKit") <= 0)
            {
                AbortRepair("Sem kit reparo!");
                return;
            }
            survival.Inventory.Consume("RepairKit");
            try
            {
                _repairVeh.EngineHealth = Math.Min(1000f, _repairVeh.EngineHealth + 333f);
                _repairVeh.BodyHealth = Math.Min(1000f, _repairVeh.BodyHealth + 333f);
            }
            catch { }
            int pct = 0;
            try { pct = (int)Math.Round(Math.Min(_repairVeh.EngineHealth, _repairVeh.BodyHealth) / 10.0); } catch { }
            Logger.Info("Vehicle repaired to {0}%.", pct);
            Notify.Show($"Reparado {pct}%!");
            CloseRepairHood();
            _repairVeh = null;
        }

        private bool IsPlayerFarFrom(Ped player, Vehicle veh)
        {
            try { return player.Position.DistanceTo(veh.Position) > 4f; }
            catch { return true; }
        }

        private void AbortRepair(string message)
        {
            CloseRepairHood();
            _repairVeh = null;
            Notify.Show(message);
            Logger.Info("Repair aborted.");
        }

        private void CloseRepairHood()
        {
            try
            {
                if (_repairVeh != null && _repairVeh.Exists())
                    Function.Call(Hash.SET_VEHICLE_DOOR_SHUT, _repairVeh, 4, false);
            }
            catch { }
        }

        public void TryLoot()
        {
            long nowMs = Environment.TickCount;
            if (Core.GameClock.ElapsedMs(nowMs, _lastLootMs) < 500) return;
            _lastLootMs = nowMs;

            var player = GamePlayer.TryGetPed();
            if (player == null || !player.Exists() || player.IsDead) return;
            try { if (player.IsInVehicle()) return; } catch { }

            if (_repairVeh != null) return;
            var source = FindSource(player, nowMs);
            if (source == null) return;
            try
            {
                string anim = !string.IsNullOrEmpty(source.Anim) ? source.Anim
                    : source.Kind == LootSourceKind.Corpse ? "LootCorpse" : "LootCrate";
                Extinction.Survival.PlayerAnims.TryPlay(player, _context.Configuration, anim);
            }
            catch { }
            if (source.Kind == LootSourceKind.Shelf && source.Shelf != null)
            {
                try { player.Heading = (source.Shelf.Position - player.Position).ToHeading(); } catch { }
            }
            if (source.Kind == LootSourceKind.Corpse && source.Ped != null && World.AnimalPed.IsAnimal(source.Ped))
            {
                SkinAnimal(source, player, nowMs);
                return;
            }
            GrantLoot(source, player, nowMs);
        }

        private void SkinAnimal(LootSource source, Ped player, long nowMs)
        {
            var survival = Survival();
            if (survival == null) return;
            bool hasKnife = false;
            try { hasKnife = Function.Call<bool>(Hash.HAS_PED_GOT_WEAPON, player, (uint)WeaponHash.Knife, false); } catch { }
            if (!hasKnife)
            {
                Notify.Show("Precisa de faca!");
                return;
            }
            int yield = World.HuntPolicy.SkinYield(World.AnimalPed.ModelName(source.Ped));
            if (yield <= 0) yield = 1;
            int room = survival.Inventory.MaxPerItem - survival.Inventory.Get("RawMeat");
            if (room <= 0)
            {
                Notify.Show("Mochila cheia!");
                Core.GameAudio.Error(_context.Configuration);
                return;
            }
            int granted = Math.Min(room, yield);
            survival.Inventory.Add("RawMeat", granted);
            MarkLooted(source, nowMs);
            _promptLabel = null;
            Logger.Info("Skinned animal: +{0} RawMeat (lost={1}).", granted, yield - granted);
            Notify.Show("+" + granted + " Carne crua" + (yield > granted ? $" (+{yield - granted} perdidos)" : string.Empty));
            Core.GameAudio.Select(_context.Configuration);
            try
            {
                var progression = _context.Services.Resolve<Progression.ProgressionManager>();
                if (progression != null)
                {
                    progression.AddLootXp(granted);
                    progression.NotifyLoot();
                }
            }
            catch { }
        }

        private void Scan(long nowMs)
        {
            _promptLabel = null;
            _sensedLootPositions.Clear();
            var player = GamePlayer.TryGetPed();
            if (player == null || !player.Exists() || player.IsDead) return;
            try { if (player.IsInVehicle()) return; } catch { return; }
            var source = FindSource(player, nowMs);
            if (source != null) _promptLabel = source.Label;
            ScanSensedLoot(player, nowMs);
        }

        private void ScanSensedLoot(Ped player, long nowMs)
        {
            float senseRadius = 0f;
            try
            {
                var progression = _context.Services.Resolve<Progression.ProgressionManager>();
                if (progression != null) senseRadius = progression.LootSenseRadius;
            }
            catch { }
            if (senseRadius <= 0f) return;

            const int maxMarkers = 12;
            var playerPos = ToWorld(player.Position);
            foreach (var s in _spots)
            {
                if (_sensedLootPositions.Count >= maxMarkers) break;
                if (_spotNextMs.TryGetValue(s.Name, out var next) && Core.GameClock.ElapsedMs(nowMs, next) < 0) continue;
                if (playerPos.DistanceTo(s.Position) <= senseRadius)
                    _sensedLootPositions.Add(new Vector3(s.Position.X, s.Position.Y, s.Position.Z));
            }

            if (_sensedLootPositions.Count >= maxMarkers) return;
            try
            {
                foreach (var ped in GTA.World.GetNearbyPeds(player.Position, senseRadius))
                {
                    if (_sensedLootPositions.Count >= maxMarkers) break;
                    try
                    {
                        if (ped == null || !ped.Exists() || !ped.IsDead) continue;
                        if (ped.Handle == player.Handle || _lootedPeds.Contains(ped.Handle)) continue;
                        _sensedLootPositions.Add(ped.Position);
                    }
                    catch { }
                }
            }
            catch { }
        }

        private LootSource FindSource(Ped player, long nowMs)
        {
            var playerPos = ToWorld(player.Position);
            if (Core.GameClock.ElapsedMs(nowMs, _lastPruneMs) > 10000) { _lastPruneMs = nowMs; PruneHandles(player); }

            Ped corpse = null;
            float corpseDist = float.MaxValue;
            try
            {
                foreach (var ped in GTA.World.GetNearbyPeds(player.Position, _promptRadius))
                {
                    try
                    {
                        if (ped == null || !ped.Exists() || !ped.IsDead) continue;
                        if (player.Handle == ped.Handle) continue;
                        if (_lootedPeds.Contains(ped.Handle)) continue;
                        float d = playerPos.DistanceTo(ToWorld(ped.Position));
                        if (d < corpseDist) { corpseDist = d; corpse = ped; }
                    }
                    catch { }
                }
            }
            catch { }

            Vehicle vehicle = null;
            float vehicleDist = float.MaxValue;
            try
            {
                foreach (var veh in GTA.World.GetNearbyVehicles(player.Position, _promptRadius))
                {
                    try
                    {
                        if (veh == null || !veh.Exists()) continue;
                        if (_lootedVehicles.Contains(veh.Handle)) continue;
                        if (!IsVehicleEmpty(veh)) continue;
                        float d = playerPos.DistanceTo(ToWorld(veh.Position));
                        if (d < vehicleDist) { vehicleDist = d; vehicle = veh; }
                    }
                    catch { }
                }
            }
            catch { }

            LootSpot spot = null;
            float spotDist = float.MaxValue;
            foreach (var s in _spots)
            {
                if (_spotNextMs.TryGetValue(s.Name, out var next) && Core.GameClock.ElapsedMs(nowMs, next) < 0) continue;
                float d = playerPos.DistanceTo(s.Position);
                if (d <= s.Radius && d < spotDist) { spotDist = d; spot = s; }
            }

            // 24/7 store shelves are physical props, not fixed coordinates:
            // refresh the nearest lootable shelf on its own throttled scan.
            Prop shelf = null;
            string shelfKey = null;
            float shelfDist = float.MaxValue;
            RefreshNearestShelf(player.Position, playerPos, nowMs);
            if (_nearestShelf != null && !string.IsNullOrEmpty(_nearestShelfKey)
                && !_lootedShelfKeys.Contains(_nearestShelfKey))
            {
                shelf = _nearestShelf;
                shelfKey = _nearestShelfKey;
                shelfDist = _nearestShelfDist;
            }

            if (corpse != null && corpseDist <= vehicleDist && corpseDist <= spotDist && corpseDist <= shelfDist)
            {
                bool animal = false;
                try { animal = World.AnimalPed.IsAnimal(corpse); } catch { }
                return new LootSource
                {
                    Kind = LootSourceKind.Corpse,
                    Ped = corpse,
                    Table = "Corpse",
                    Label = animal ? "E: esfolar (faca)" : "E: saquear corpo"
                };
            }
            if (vehicle != null && vehicleDist <= spotDist && vehicleDist <= shelfDist)
                return new LootSource { Kind = LootSourceKind.Vehicle, Vehicle = vehicle, Table = "Vehicle", Label = "E: saquear veículo" };
            if (spot != null && spotDist <= shelfDist)
                return new LootSource
                {
                    Kind = LootSourceKind.Spot,
                    Spot = spot,
                    Table = spot.Table,
                    Label = "E: saquear",
                    Anim = string.IsNullOrEmpty(spot.AnimAction) ? "LootCrate" : spot.AnimAction
                };
            if (shelf != null)
                return new LootSource
                {
                    Kind = LootSourceKind.Shelf,
                    Shelf = shelf,
                    ShelfKey = shelfKey,
                    Table = "Store",
                    Label = ShelfLootPolicy.PromptLabel,
                    Anim = ShelfLootPolicy.ShelfAnimAction
                };
            return null;
        }

        private void RefreshNearestShelf(Vector3 playerVec, WorldPosition playerPos, long nowMs)
        {
            if (_shelfModels == null || _shelfModels.Length == 0) return;
            if (Core.GameClock.ElapsedMs(nowMs, _lastShelfScanMs) < _shelfScanIntervalMs) return;
            _lastShelfScanMs = nowMs;
            _nearestShelf = null;
            _nearestShelfKey = null;
            _nearestShelfDist = float.MaxValue;
            Prop[] props = null;
            try { props = GTA.World.GetNearbyProps(playerVec, _shelfScanRadius, _shelfModels); } catch { }
            if (props == null) return;
            for (int i = 0; i < props.Length; i++)
            {
                var prop = props[i];
                try
                {
                    if (prop == null || !prop.Exists()) continue;
                    var p = prop.Position;
                    float d = playerPos.DistanceTo(ToWorld(p));
                    if (!ShelfLootPolicy.IsInInteractRange(d, _shelfInteractRadius)) continue;
                    if (d >= _nearestShelfDist) continue;
                    string key = ShelfLootPolicy.ShelfKey((uint)prop.Model.Hash, p.X, p.Y, p.Z);
                    if (_lootedShelfKeys.Contains(key)) continue;
                    _nearestShelf = prop;
                    _nearestShelfKey = key;
                    _nearestShelfDist = d;
                }
                catch { }
            }
        }

        private void GrantLoot(LootSource source, Ped player, long nowMs)
        {
            if (source.Kind == LootSourceKind.Shelf)
            {
                GrantShelfLoot(source, nowMs);
                return;
            }
            if (!_tables.TryGetValue(source.Table, out var table))
            {
                Logger.Debug("Loot table '{0}' not found.", source.Table);
                return;
            }
            double multiplier = CurrentLootMultiplier();
            var grantSpot = source.Kind == LootSourceKind.Spot ? source.Spot : null;
            int rolls = LootTable.RollCount(_rng, multiplier) + ScavengingBonusRolls();
            if (grantSpot != null) rolls += grantSpot.BonusRolls;
            // Spots always pay at least one roll; corpses/vehicles in poor
            // zones may yield nothing (scarcity is real, no floor).
            rolls = Math.Max(grantSpot != null ? 1 : 0, rolls);
            var found = new List<string>();
            int lost = 0;
            for (int i = 0; i < rolls; i++)
            {
                var item = table.Roll(_rng);
                if (item == null) continue;
                if (!IsSupportedItem(item))
                {
                    Logger.Debug("Loot item '{0}' unsupported; skipped.", item.Id);
                    continue;
                }
                string label = GrantItem(item, out bool full);
                if (full) lost++;
                if (!string.IsNullOrEmpty(label)) found.Add(label);
            }
            if (source.Kind == LootSourceKind.Corpse && source.Ped != null && IsSoldierCorpse(source.Ped.Handle)
                && _tables.TryGetValue("Military", out var military))
            {
                var bonus = military.Roll(_rng);
                if (bonus != null)
                {
                    string label = GrantItem(bonus, out bool full);
                    if (full) lost++;
                    if (!string.IsNullOrEmpty(label)) found.Add(label);
                }
            }
            if (grantSpot != null && grantSpot.BonusWeapons > 0)
            {
                int bonusLost;
                var bonusWeapons = GrantRandomWeapons(player, grantSpot.BonusWeapons, grantSpot.ModdedWeaponChance, out bonusLost);
                foreach (var label in bonusWeapons)
                {
                    found.Add(label);
                }
                lost += bonusLost;
            }
            // Backpack full and nothing fit: keep the source (no cooldown,
            // no one-shot consume) so nothing is destroyed.
            if (found.Count == 0 && lost > 0)
            {
                _promptLabel = null;
                Logger.Info("Looted {0}: nothing fit (lost={1}); source kept.", source.Table, lost);
                Notify.Show("Mochila cheia! Nada coube.");
                return;
            }
            if (grantSpot != null && grantSpot.OneShot) RemoveSpot(grantSpot.Name);
            else MarkLooted(source, nowMs);
            if (found.Count > 0) Core.GameAudio.Select(_context.Configuration);
            _promptLabel = null;
            Logger.Info("Looted {0}: {1} (lost={2}).", source.Table, found.Count > 0 ? string.Join(", ", found) : "nothing", lost);
            if (found.Count > 0) Notify.Show(string.Join(", ", found) + (lost > 0 ? $" (+{lost} perdidos, mochila cheia)" : string.Empty));
            else Notify.Show(lost > 0 ? "Mochila cheia! Nada coube." : "Nada encontrado");
            if (found.Count > 0)
            {
                try
                {
                    var progression = _context.Services.Resolve<Progression.ProgressionManager>();
                    if (progression != null)
                    {
                        progression.AddLootXp(found.Count);
                        progression.NotifyLoot();
                    }
                }
                catch { }
            }
        }

        private void GrantShelfLoot(LootSource source, long nowMs)
        {
            if (source == null || source.Shelf == null) return;
            try { if (!source.Shelf.Exists()) return; } catch { return; }
            var survival = Survival();
            if (survival == null) return;
            var cfg = _context.Configuration;
            double chance = cfg != null
                ? cfg.GetDouble("Loot", "ShelfFoodChance", ShelfLootPolicy.DefaultFoodChance)
                : ShelfLootPolicy.DefaultFoodChance;
            string food = cfg != null
                ? cfg.GetString("Loot", "ShelfFoodItem", ShelfLootPolicy.DefaultFoodItem)
                : ShelfLootPolicy.DefaultFoodItem;
            string water = cfg != null
                ? cfg.GetString("Loot", "ShelfWaterItem", ShelfLootPolicy.DefaultWaterItem)
                : ShelfLootPolicy.DefaultWaterItem;
            string itemId = ShelfLootPolicy.PickItem(_rng.NextDouble(), chance, food, water);
            var item = new LootItem(itemId, LootKind.Item, 1.0);
            string label = GrantItem(item, out bool full);
            if (full || string.IsNullOrEmpty(label))
            {
                _promptLabel = null;
                Logger.Info("Looted 24/7 shelf: nothing fit; shelf kept.");
                return;
            }
            string key = source.ShelfKey ?? string.Empty;
            if (key.Length == 0)
            {
                try
                {
                    var p = source.Shelf.Position;
                    key = ShelfLootPolicy.ShelfKey((uint)source.Shelf.Model.Hash, p.X, p.Y, p.Z);
                }
                catch { }
            }
            source.ShelfKey = key;
            MarkLooted(source, nowMs);
            _nearestShelf = null;
            _nearestShelfKey = null;
            _nearestShelfDist = float.MaxValue;
            _promptLabel = null;
            Core.GameAudio.Select(_context.Configuration);
            Logger.Info("Looted 24/7 shelf: {0}.", label);
            Notify.Show(label);
            try
            {
                var progression = _context.Services.Resolve<Progression.ProgressionManager>();
                if (progression != null)
                {
                    progression.AddLootXp(1);
                    progression.NotifyLoot();
                }
            }
            catch { }
        }

        private List<string> GrantRandomWeapons(Ped player, int count, double moddedChance, out int lost)
        {
            var labels = new List<string>();
            lost = 0;
            var survival = Survival();
            if (survival == null)
            {
                lost = count;
                return labels;
            }
            try
            {
                // Curated pool only (no heavies/explosives/throwables/melee).
                var pool = new List<WeaponHash>();
                foreach (var name in BonusWeaponPolicy.AllowedWeapons)
                {
                    try
                    {
                        if (!TryParseWeapon(name, out var hash)) continue;
                        if (Function.Call<bool>(Hash.HAS_PED_GOT_WEAPON, player, (uint)hash, false)) continue;
                        string id = Core.WeaponNames.ToId(Enum.GetName(typeof(WeaponHash), hash));
                        if (survival.Inventory.Get(id) > 0) continue;
                        pool.Add(hash);
                    }
                    catch { }
                }
                for (int i = pool.Count - 1; i > 0; i--)
                {
                    int j = _rng.Next(i + 1);
                    var tmp = pool[i];
                    pool[i] = pool[j];
                    pool[j] = tmp;
                }
                int n = Math.Min(count, pool.Count);
                for (int i = 0; i < n; i++)
                {
                    try
                    {
                        int ammo = _rng.Next(10, 21);
                        string weaponId = Core.WeaponNames.ToId(Enum.GetName(typeof(WeaponHash), pool[i]));
                        if (!survival.TryStoreWeaponLoot(weaponId, ammo, out bool duplicate))
                        {
                            lost++;
                            continue;
                        }

                        if (duplicate)
                        {
                            labels.Add("+" + ammo + " " + InventoryLabels.DisplayName(Core.AmmoCaliberPolicy.ResolveAmmoId(weaponId)));
                            continue;
                        }

                        string label = InventoryLabels.DisplayName(weaponId) + " (+" + ammo + " balas)";
                        if (moddedChance > 0)
                        {
                            bool previewGiven = false;
                            try
                            {
                                Function.Call(Hash.GIVE_WEAPON_TO_PED, player, (uint)pool[i], 0, false, false);
                                previewGiven = Function.Call<bool>(Hash.HAS_PED_GOT_WEAPON, player, (uint)pool[i], false);
                            }
                            catch (Exception ex) { Logger.Debug("Bonus weapon preview failed: {0}", ex.Message); }

                            if (previewGiven && TryAttachWeaponMod(player, pool[i], moddedChance))
                            {
                                label += " (+mod)";
                                if (!survival.TryStoreWeaponLoot(weaponId, 0, out _))
                                {
                                    Logger.Warning("Could not stow modded bonus weapon {0}.", weaponId);
                                    try { SurvivalManager.RemovePedWeaponAndAmmo(player, pool[i]); }
                                    catch (Exception ex) { Logger.Warning("Could not remove modded bonus weapon: {0}", ex.Message); }
                                }
                            }
                            else if (previewGiven)
                            {
                                try { SurvivalManager.RemovePedWeaponAndAmmo(player, pool[i]); }
                                catch (Exception ex) { Logger.Warning("Could not remove unmodded bonus weapon: {0}", ex.Message); }
                            }
                        }
                        labels.Add(label);
                    }
                    catch (Exception ex) { Logger.Debug("Random weapon failed: {0}", ex.Message); }
                }
            }
            catch (Exception ex) { Logger.Debug("Random weapons failed: {0}", ex.Message); }
            return labels;
        }

        private bool TryAttachWeaponMod(Ped player, WeaponHash weapon, double moddedChance)
        {
            try
            {
                if (!WeaponModPolicy.ShouldAttachMod(_rng.NextDouble(), moddedChance)) return false;
                uint hash = (uint)weapon;
                string weaponName = "WEAPON_" + weapon.ToString().ToUpperInvariant();
                bool modded = false;
                try
                {
                    if (WeaponSuppressorPolicy.TryGetComponent(weaponName, out var component) && component != 0)
                    {
                        Function.Call(Hash.GIVE_WEAPON_COMPONENT_TO_PED, player, hash, component);
                        try { modded = Function.Call<bool>(Hash.HAS_PED_GOT_WEAPON_COMPONENT, player, hash, component); }
                        catch { modded = true; }
                    }
                }
                catch (Exception ex) { Logger.Debug("Weapon suppressor failed: {0}", ex.Message); }
                if (!modded)
                {
                    try
                    {
                        int tint = WeaponModPolicy.PickTintIndex(_rng.NextDouble());
                        Function.Call(Hash.SET_PED_WEAPON_TINT_INDEX, player, hash, tint);
                        modded = true;
                    }
                    catch (Exception ex) { Logger.Debug("Weapon tint failed: {0}", ex.Message); }
                }
                return modded;
            }
            catch { return false; }
        }

        private string GrantItem(LootItem item, out bool full)
        {
            full = false;
            var survival = Survival();
            switch (item.Kind)
            {
                case LootKind.Weapon:
                    {
                        if (!TryParseWeapon(item.Id, out var hash)) return null;
                        if (survival == null) return null;
                        int ammo = Core.WeaponPolicy.IsAmmoBearingWeapon(hash) ? AmmoFor(item.Id) : 0;
                        if (!survival.TryStoreWeaponLoot(item.Id, ammo, out bool duplicate))
                        {
                            full = true;
                            Notify.Show("Mochila cheia!");
                            Core.GameAudio.Error(_context.Configuration);
                            return null;
                        }

                        if (duplicate && !Core.WeaponPolicy.IsAmmoBearingWeapon(hash))
                            return InventoryLabels.DisplayName(item.Id) + " (já tem)";
                        if (duplicate && ammo > 0)
                            return "+" + ammo + " " + InventoryLabels.DisplayName(Core.AmmoCaliberPolicy.ResolveAmmoId(item.Id));
                        if (duplicate)
                            return InventoryLabels.DisplayName(item.Id) + " (já tem)";
                        return InventoryLabels.DisplayName(item.Id)
                            + (ammo > 0 ? " (+" + ammo + " balas)" : string.Empty);
                    }
                case LootKind.Ammo:
                    {
                        string canonicalAmmo = Core.AmmoCaliberPolicy.NormalizeAmmoId(item.Id);
                        string targetKey;
                        if (Core.AmmoCaliberPolicy.IsCanonicalCaliber(canonicalAmmo))
                        {
                            targetKey = canonicalAmmo;
                        }
                        else
                        {
                            string weaponName = LootItem.AmmoWeaponName(item.Id);
                            if (!TryParseWeapon(weaponName, out var hash) || !Core.WeaponPolicy.IsAmmoBearingWeapon(hash)) return null;
                            targetKey = Core.AmmoCaliberPolicy.ResolveAmmoId(weaponName);
                        }
                        int ammo = AmmoFor(targetKey);
                        if (survival == null) return null;
                        if (!survival.TryStoreWeaponAmmo(targetKey, ammo))
                        {
                            full = true;
                            Notify.Show("Mochila cheia!");
                            Core.GameAudio.Error(_context.Configuration);
                            return null;
                        }
                        return "+" + ammo + " " + InventoryLabels.DisplayName(targetKey);
                    }
                default:
                    {
                        if (survival == null) return null;
                        // Ouro e carteira: sem peso, sem limite de stack (acumulável livremente).
                        bool isWallet = string.Equals(item.Id, "GOLD", StringComparison.OrdinalIgnoreCase);
                        if (!isWallet && survival.Inventory.Get(item.Id) >= survival.Inventory.MaxPerItem)
                        {
                            full = true;
                            Notify.Show("Mochila cheia!");
                            Core.GameAudio.Error(_context.Configuration);
                            return null;
                        }
                        // Bloqueio por peso total: não deixa carregar além da capacidade.
                        var newTotalKg = InventoryWeight.TotalKg(survival.Inventory.Counts, survival.EquipmentSlots)
                            + InventoryWeight.UnitKg(item.Id);
                        if (newTotalKg > survival.EffectiveCapacityKg)
                        {
                            full = true;
                            Notify.Show("Mochila cheia (peso)!");
                            Core.GameAudio.Error(_context.Configuration);
                            return null;
                        }
                        if (isWallet)
                        {
                            survival.Inventory.AddWithMaximum(item.Id, 1, int.MaxValue);
                        }
                        else
                        {
                            survival.Inventory.Add(item.Id, 1);
                        }
                        return "+1 " + InventoryLabels.DisplayName(item.Id);
                    }
            }
        }

        private readonly Dictionary<int, long> _lootedPedMs = new Dictionary<int, long>();

        public long LastLootedMs(int pedHandle)
        {
            return _lootedPedMs.TryGetValue(pedHandle, out var ms) ? ms : 0;
        }

        public bool TryGetLastLootedMs(int pedHandle, out long lootedMs)
        {
            return _lootedPedMs.TryGetValue(pedHandle, out lootedMs);
        }

        /// <summary>
        /// Drops loot bookkeeping for a handle (zombie removed): a recycled
        /// game handle must not inherit corpse grace or looted flags.
        /// </summary>
        public void ForgetPed(int pedHandle)
        {
            try
            {
                _lootedPeds.Remove(pedHandle);
                _lootedPedMs.Remove(pedHandle);
            }
            catch { }
        }

        private void MarkLooted(LootSource source, long nowMs)
        {
            switch (source.Kind)
            {
                case LootSourceKind.Corpse:
                    if (source.Ped != null)
                    {
                        _lootedPeds.Add(source.Ped.Handle);
                        _lootedPedMs[source.Ped.Handle] = nowMs;
                    }
                    break;
                case LootSourceKind.Vehicle:
                    if (source.Vehicle != null) _lootedVehicles.Add(source.Vehicle.Handle);
                    break;
                case LootSourceKind.Spot:
                    if (source.Spot != null) _spotNextMs[source.Spot.Name] = nowMs + source.Spot.CooldownMs;
                    break;
                case LootSourceKind.Shelf:
                    if (!string.IsNullOrEmpty(source.ShelfKey)) _lootedShelfKeys.Add(source.ShelfKey);
                    break;
            }
        }

        private void PruneHandles(Ped player)
        {
            PruneHandles(player, Environment.TickCount);
        }

        private void PruneHandles(Ped player, long nowMs)
        {
            try
            {
                var nearbyPeds = new HashSet<int>();
                foreach (var ped in GTA.World.GetNearbyPeds(player.Position, 120f))
                {
                    try { if (ped != null && ped.Exists()) nearbyPeds.Add(ped.Handle); } catch { }
                }
                _lootedPeds.RemoveWhere(h => !nearbyPeds.Contains(h));
                var stale = new List<int>();
                foreach (var kv in _lootedPedMs)
                {
                    if (!nearbyPeds.Contains(kv.Key) || Core.GameClock.ElapsedMs(nowMs, kv.Value) > _corpseLootCapMs) stale.Add(kv.Key);
                }
                foreach (var h in stale) _lootedPedMs.Remove(h);
                var nearbyVehicles = new HashSet<int>();
                foreach (var veh in GTA.World.GetNearbyVehicles(player.Position, 120f))
                {
                    try { if (veh != null && veh.Exists()) nearbyVehicles.Add(veh.Handle); } catch { }
                }
                _lootedVehicles.RemoveWhere(h => !nearbyVehicles.Contains(h));
            }
            catch { }
        }

        private static bool IsVehicleEmpty(Vehicle veh)
        {
            try
            {
                Ped[] occupants = null;
                try { occupants = veh.Occupants; } catch { }
                if (occupants != null)
                {
                    foreach (var p in occupants)
                    {
                        try { if (p != null && p.Exists() && !p.IsDead) return false; } catch { }
                    }
                    return true;
                }
                var driver = veh.GetPedOnSeat(VehicleSeat.Driver);
                return driver == null || !driver.Exists() || driver.IsDead;
            }
            catch { return true; }
        }

        private static bool IsSupportedItem(LootItem item)
        {
            if (item == null) return false;
            if (item.Kind == LootKind.Weapon) return TryParseWeapon(item.Id, out _);
            if (item.Kind == LootKind.Ammo)
                return Core.AmmoCaliberPolicy.IsCanonicalCaliber(Core.AmmoCaliberPolicy.NormalizeAmmoId(item.Id))
                    || TryParseWeapon(LootItem.AmmoWeaponName(item.Id), out _);
            return true;
        }

        private readonly HashSet<string> _warnedAmmo = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        private int AmmoFor(string weaponOrCaliber)
        {
            if (_ammoPerFind.TryGetValue(weaponOrCaliber, out var ammo) && ammo > 0) return ammo;
            string caliberKey = Core.AmmoCaliberPolicy.GetCaliberKey(weaponOrCaliber);
            if (!string.IsNullOrEmpty(caliberKey) && _ammoPerFind.TryGetValue(caliberKey, out ammo) && ammo > 0) return ammo;
            if (_warnedAmmo.Add(weaponOrCaliber)) Logger.Debug("Ammo table missing '{0}'; using default {1}.", weaponOrCaliber, _defaultAmmo);
            return _defaultAmmo;
        }

        private static string ShortAmmoName(string weaponName)
        {
            return weaponName.StartsWith("WEAPON_", StringComparison.OrdinalIgnoreCase)
                ? weaponName.Substring(7)
                : weaponName;
        }

        private static bool TryParseWeapon(string name, out WeaponHash hash)
        {
            if (Enum.TryParse<WeaponHash>(Core.WeaponNames.Normalize(name), true, out hash)) return true;
            if (uint.TryParse(name, out var raw)) { hash = (WeaponHash)raw; return true; }
            hash = default;
            return false;
        }

        private double CurrentLootMultiplier()
        {
            try
            {
                if (_zoneManager == null) _zoneManager = _context.Services.Resolve<ZoneManager>();
                var zone = _zoneManager?.CurrentZone;
                if (zone != null && zone.LootMultiplier > 0) return zone.LootMultiplier;
            }
            catch { }
            return 1.0;
        }

        private bool IsSoldierCorpse(int handle)
        {
            try
            {
                var zombies = _context.Services.Resolve<Zombies.ZombieManager>();
                return zombies != null && zombies.GetZombieType(handle) == Zombies.ZombieType.Soldier;
            }
            catch { return false; }
        }

        private int ScavengingBonusRolls()
        {
            try
            {
                var progression = _context.Services.Resolve<Progression.ProgressionManager>();
                if (progression == null) return 0;
                double chance = Progression.ProgressionPolicy.ScavengingBonusRollChance(
                    progression.SkillBonus(Progression.SkillId.Scavenging));
                return chance > 0.0 && _rng.NextDouble() < chance ? 1 : 0;
            }
            catch { return 0; }
        }

        private SurvivalManager Survival()
        {
            try
            {
                if (_survivalManager == null) _survivalManager = _context.Services.Resolve<SurvivalManager>();
                return _survivalManager;
            }
            catch { return null; }
        }

        private void DrawPrompt(string label)
        {
            MenuChrome.DrawPrompt(_theme, label, new PointF(640f, 600f), 0.35f);
        }

        private static WorldPosition ToWorld(Vector3 v)
        {
            return new WorldPosition(v.X, v.Y, v.Z);
        }

        private sealed class LootSource
        {
            public LootSourceKind Kind;
            public Ped Ped;
            public Vehicle Vehicle;
            public LootSpot Spot;
            public Prop Shelf;
            public string ShelfKey;
            public string Table;
            public string Label;
            public string Anim;
        }

        private enum LootSourceKind
        {
            Corpse = 0,
            Vehicle = 1,
            Spot = 2,
            Shelf = 3
        }

        public LootSpot FindSpot(string name)
        {
            if (string.IsNullOrEmpty(name)) return null;
            foreach (var s in _spots)
            {
                if (s.Name.Equals(name, StringComparison.OrdinalIgnoreCase)) return s;
            }
            return null;
        }

        public void AddDynamicSpot(string name, WorldPosition pos, float radius, string table, long cooldownMs, int bonusRolls = 0, bool oneShot = false, string animAction = null, int bonusWeapons = 0, double moddedChance = 0.0)
        {
            if (string.IsNullOrEmpty(name)) return;
            RemoveSpot(name);
            _spots.Add(new LootSpot(name, pos, radius, table, cooldownMs, bonusRolls, oneShot, animAction, bonusWeapons, moddedChance));
        }

        public bool IsSpotAvailable(string name, long nowMs)
        {
            if (string.IsNullOrEmpty(name)) return false;
            foreach (var s in _spots)
            {
                if (s.Name.Equals(name, StringComparison.OrdinalIgnoreCase))
                {
                    return !_spotNextMs.TryGetValue(name, out var next) || Core.GameClock.ElapsedMs(nowMs, next) >= 0;
                }
            }
            return false;
        }

        public void RemoveSpot(string name)
        {
            if (string.IsNullOrEmpty(name)) return;
            _spots.RemoveAll(s => s.Name.Equals(name, StringComparison.OrdinalIgnoreCase));
            _spotNextMs.Remove(name);
        }

        public void ForceCooldownSpot(string name, long nowMs)
        {
            if (string.IsNullOrEmpty(name)) return;
            foreach (var s in _spots)
            {
                if (s.Name.Equals(name, StringComparison.OrdinalIgnoreCase))
                {
                    _spotNextMs[name] = nowMs + s.CooldownMs;
                    return;
                }
            }
        }

        public bool ForceCooldownNearest(WorldPosition from, long nowMs, float maxDist = float.MaxValue)
        {
            LootSpot best = null;
            float bestDist = float.MaxValue;
            foreach (var s in _spots)
            {
                float d = from.DistanceTo(s.Position);
                if (d > maxDist || d >= bestDist) continue;
                if (_spotNextMs.TryGetValue(s.Name, out var next) && Core.GameClock.ElapsedMs(nowMs, next) < 0) continue;
                bestDist = d;
                best = s;
            }
            if (best == null) return false;
            _spotNextMs[best.Name] = nowMs + best.CooldownMs;
            return true;
        }

        public WorldPosition? NearestSpotPosition(WorldPosition from, float maxDist = float.MaxValue)
        {
            LootSpot best = null;
            float bestDist = float.MaxValue;
            foreach (var s in _spots)
            {
                float d = from.DistanceTo(s.Position);
                if (d > maxDist || d >= bestDist) continue;
                bestDist = d;
                best = s;
            }
            return best != null ? (WorldPosition?)best.Position : null;
        }

        public void Shutdown()
        {
            _lootedShelfKeys.Clear();
            _nearestShelf = null;
            _nearestShelfKey = null;
            _nearestShelfDist = float.MaxValue;
        }
    }
}
