using System;
using System.Collections.Generic;
using System.Drawing;
using Extinction.Core;
using Extinction.Survival;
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

        private SurvivalManager _survivalManager;
        private ZoneManager _zoneManager;

        private float _promptRadius = 3f;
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
            _promptRadius = Math.Max(1f, (float)cfg.GetDouble("Loot", "PromptRadius", 3.0));
            _scanIntervalMs = Math.Max(100, cfg.GetInt("Loot", "ScanMs", 250));
            _spotCooldownMs = Math.Max(0, cfg.GetInt("Loot", "SpotCooldownMs", 600000));
            _defaultAmmo = Math.Max(1, cfg.GetInt("Loot", "DefaultAmmo", 60));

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
                if (!section.StartsWith("LootSpot.", StringComparison.OrdinalIgnoreCase)) continue;
                var name = section.Substring(9).Trim();
                if (string.IsNullOrEmpty(name)) continue;
                if (!ZonePolicy.TryParseCenter(cfg.GetString(section, "Pos", "0,0,0"), out var pos))
                {
                    Logger.Warning("LootSpot {0}: invalid Pos skipped.", name);
                    continue;
                }
                float radius = Math.Max(1f, (float)cfg.GetDouble(section, "Radius", 3.0));
                string table = cfg.GetString(section, "Table", "Store");
                long cooldown = cfg.GetInt(section, "CooldownMs", (int)_spotCooldownMs);
                _spots.Add(new LootSpot(name, pos, radius, table, cooldown));
            }

            Logger.Info("Loot system initialized ({0} tables, {1} spots).", _tables.Count, _spots.Count);
        }

        public void Tick()
        {
            long nowMs = Environment.TickCount;
            if (nowMs - _lastScanMs >= _scanIntervalMs)
            {
                _lastScanMs = nowMs;
                Scan(nowMs);
            }
            if (!string.IsNullOrEmpty(_promptLabel))
            {
                DrawPrompt(_promptLabel);
            }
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
                Notification.Show("Integro!");
                return true;
            }
            var survival = Survival();
            if (survival == null) return false;
            if (survival.Inventory.Get("RepairKit") <= 0)
            {
                Notification.Show("Sem kit reparo!");
                return true;
            }
            survival.Inventory.Consume("RepairKit");
            try
            {
                nearest.EngineHealth = Math.Min(1000f, engine + 333f);
                nearest.BodyHealth = Math.Min(1000f, body + 333f);
            }
            catch { }
            int pct = (int)Math.Round(Math.Min(nearest.EngineHealth, nearest.BodyHealth) / 10.0);
            Logger.Info("Vehicle repaired to {0}%.", pct);
            Notification.Show($"Reparado {pct}%!");
            return true;
        }

        public void TryLoot()
        {
            long nowMs = Environment.TickCount;
            if (nowMs - _lastLootMs < 500) return;
            _lastLootMs = nowMs;

            var player = GamePlayer.TryGetPed();
            if (player == null || !player.Exists() || player.IsDead) return;
            try { if (player.IsInVehicle()) return; } catch { }

            var source = FindSource(player, nowMs);
            if (source == null) return;
            GrantLoot(source, player, nowMs);
        }

        private void Scan(long nowMs)
        {
            _promptLabel = null;
            var player = GamePlayer.TryGetPed();
            if (player == null || !player.Exists() || player.IsDead) return;
            try { if (player.IsInVehicle()) return; } catch { return; }
            var source = FindSource(player, nowMs);
            if (source != null) _promptLabel = source.Label;
        }

        private LootSource FindSource(Ped player, long nowMs)
        {
            var playerPos = ToWorld(player.Position);
            if (nowMs - _lastPruneMs > 10000) { _lastPruneMs = nowMs; PruneHandles(player); }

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
                if (_spotNextMs.TryGetValue(s.Name, out var next) && nowMs < next) continue;
                float d = playerPos.DistanceTo(s.Position);
                if (d <= s.Radius && d < spotDist) { spotDist = d; spot = s; }
            }

            if (corpse != null && corpseDist <= vehicleDist && corpseDist <= spotDist)
                return new LootSource { Kind = LootSourceKind.Corpse, Ped = corpse, Table = "Corpse", Label = "Pressione E para saquear o corpo" };
            if (vehicle != null && vehicleDist <= spotDist)
                return new LootSource { Kind = LootSourceKind.Vehicle, Vehicle = vehicle, Table = "Vehicle", Label = "Pressione E para saquear o veículo" };
            if (spot != null)
                return new LootSource { Kind = LootSourceKind.Spot, Spot = spot, Table = spot.Table, Label = "Pressione E para saquear (" + spot.Name + ")" };
            return null;
        }

        private void GrantLoot(LootSource source, Ped player, long nowMs)
        {
            if (!_tables.TryGetValue(source.Table, out var table))
            {
                Logger.Debug("Loot table '{0}' not found.", source.Table);
                return;
            }
            double multiplier = CurrentLootMultiplier();
            int rolls = LootTable.RollCount(_rng, multiplier) + ScavengingBonusRolls();
            var found = new List<string>();
            for (int i = 0; i < rolls; i++)
            {
                var item = table.Roll(_rng);
                if (item == null) continue;
                string label = GrantItem(item, player);
                if (!string.IsNullOrEmpty(label)) found.Add(label);
            }
            if (source.Kind == LootSourceKind.Corpse && source.Ped != null && IsSoldierCorpse(source.Ped.Handle)
                && _tables.TryGetValue("Military", out var military))
            {
                var bonus = military.Roll(_rng);
                if (bonus != null)
                {
                    string label = GrantItem(bonus, player);
                    if (!string.IsNullOrEmpty(label)) found.Add(label);
                }
            }
            if (found.Count > 0) MarkLooted(source, nowMs);
            _promptLabel = null;
            Logger.Info("Looted {0}: {1}.", source.Table, found.Count > 0 ? string.Join(", ", found) : "nothing");
            Notification.Show(found.Count > 0 ? string.Join(", ", found) : "Nada encontrado");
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

        private string GrantItem(LootItem item, Ped player)
        {
            var survival = Survival();
            switch (item.Kind)
            {
                case LootKind.Weapon:
                    {
                        if (!TryParseWeapon(item.Id, out var hash)) return null;
                        int ammo = AmmoFor(item.Id);
                        try
                        {
                            bool owned = Function.Call<bool>(Hash.HAS_PED_GOT_WEAPON, player, (uint)hash, false);
                            if (owned)
                            {
                                Function.Call(Hash.ADD_AMMO_TO_PED, player, (uint)hash, ammo);
                                return "+" + ammo + " " + InventoryLabels.DisplayName("AMMO:" + item.Id);
                            }
                            Function.Call(Hash.GIVE_WEAPON_TO_PED, player, (uint)hash, ammo, false, true);
                            return InventoryLabels.DisplayName(item.Id);
                        }
                        catch (Exception ex) { Logger.Debug("Give weapon failed: {0}", ex.Message); return null; }
                    }
                case LootKind.Ammo:
                    {
                        string weaponName = LootItem.AmmoWeaponName(item.Id);
                        if (!TryParseWeapon(weaponName, out var hash)) return null;
                        int ammo = AmmoFor(weaponName);
                        try
                        {
                            bool owned = Function.Call<bool>(Hash.HAS_PED_GOT_WEAPON, player, (uint)hash, false);
                            if (!owned)
                            {
                                Function.Call(Hash.GIVE_WEAPON_TO_PED, player, (uint)hash, ammo, false, false);
                                return InventoryLabels.DisplayName(weaponName) + " (+" + ammo + ")";
                            }
                            Function.Call(Hash.ADD_AMMO_TO_PED, player, (uint)hash, ammo);
                            return "+" + ammo + " " + InventoryLabels.DisplayName(item.Id);
                        }
                        catch (Exception ex) { Logger.Debug("Give ammo failed: {0}", ex.Message); return null; }
                    }
                default:
                    {
                        if (survival == null) return null;
                        if (survival.Inventory.Get(item.Id) >= survival.Inventory.MaxPerItem)
                        {
                            Notification.Show("Mochila cheia!");
                            return null;
                        }
                        survival.Inventory.Add(item.Id, 1);
                        return "+1 " + InventoryLabels.DisplayName(item.Id);
                    }
            }
        }

        private readonly Dictionary<int, long> _lootedPedMs = new Dictionary<int, long>();

        public long LastLootedMs(int pedHandle)
        {
            return _lootedPedMs.TryGetValue(pedHandle, out var ms) ? ms : 0;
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
            }
        }

        private void PruneHandles(Ped player)
        {
            try
            {
                var nearbyPeds = new HashSet<int>();
                foreach (var ped in GTA.World.GetNearbyPeds(player.Position, 120f))
                {
                    try { if (ped != null && ped.Exists()) nearbyPeds.Add(ped.Handle); } catch { }
                }
                _lootedPeds.RemoveWhere(h => !nearbyPeds.Contains(h));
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
                var driver = veh.GetPedOnSeat(VehicleSeat.Driver);
                return driver == null || !driver.Exists();
            }
            catch { return true; }
        }

        private int AmmoFor(string weaponName)
        {
            if (_ammoPerFind.TryGetValue(weaponName, out var ammo) && ammo > 0) return ammo;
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
            if (Enum.TryParse<WeaponHash>(name, true, out hash)) return true;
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
                return (int)Math.Floor(progression.SkillBonus(Progression.SkillId.Scavenging) * 4.0);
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

        private static void DrawPrompt(string label)
        {
            try
            {
                var txt = new TextElement(label, new PointF(640f, 600f), 0.35f, Color.FromArgb(255, 240, 240, 240), GTA.UI.Font.ChaletLondon, Alignment.Center, true, true);
                txt.Draw();
            }
            catch { }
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
            public string Table;
            public string Label;
        }

        private enum LootSourceKind
        {
            Corpse = 0,
            Vehicle = 1,
            Spot = 2
        }

        public void AddDynamicSpot(string name, WorldPosition pos, float radius, string table, long cooldownMs)
        {
            if (string.IsNullOrEmpty(name)) return;
            RemoveSpot(name);
            _spots.Add(new LootSpot(name, pos, radius, table, cooldownMs));
        }

        public bool IsSpotAvailable(string name, long nowMs)
        {
            if (string.IsNullOrEmpty(name)) return false;
            foreach (var s in _spots)
            {
                if (s.Name.Equals(name, StringComparison.OrdinalIgnoreCase))
                {
                    return !_spotNextMs.TryGetValue(name, out var next) || nowMs >= next;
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

        public bool ForceCooldownNearest(WorldPosition from, long nowMs)
        {
            LootSpot best = null;
            float bestDist = float.MaxValue;
            foreach (var s in _spots)
            {
                float d = from.DistanceTo(s.Position);
                if (d < bestDist) { bestDist = d; best = s; }
            }
            if (best == null) return false;
            _spotNextMs[best.Name] = nowMs + best.CooldownMs;
            return true;
        }

        public WorldPosition? NearestSpotPosition(WorldPosition from)
        {
            LootSpot best = null;
            float bestDist = float.MaxValue;
            foreach (var s in _spots)
            {
                float d = from.DistanceTo(s.Position);
                if (d < bestDist) { bestDist = d; best = s; }
            }
            return best != null ? (WorldPosition?)best.Position : null;
        }

        public void Shutdown() { }
    }
}
