using System;
using System.Collections.Generic;
using Extinction.Core;
using Extinction.Loot;
using Extinction.UI;
using GTA;
using GTA.Math;
using GTA.Native;

namespace Extinction.World
{
    /// <summary>
    /// Abandoned shops: config-driven stores ([Shop.*]) with locked doors
    /// (lockpick to open), per-type loot spots, proximity map blips and
    /// zombie pressure nearby. Doors use verified model+coords pairs;
    /// shops without door data are loot-gated only.
    /// </summary>
    public sealed class ShopManager : IGameSystem, IFrequencyTickable
    {
        private const float DoorInteractM = 3.5f;
        private const float ZombieNearM = 150f;
        private const float ZombieRingMinM = 15f;
        private const float ZombieRingMaxM = 60f;
        private const float ZombieCountM = 60f;
        private const float SpotRadiusM = 4f;
        private const long ZombiePassMs = 5000;

        private readonly GameContext _context;
        private readonly Random _rng = new Random();
        private readonly Dictionary<string, ShopData> _shops = new Dictionary<string, ShopData>(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<string, Blip> _blips = new Dictionary<string, Blip>(StringComparer.OrdinalIgnoreCase);
        private readonly HashSet<string> _unlocked = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        private Zombies.ZombieManager _zombies;
        private Loot.LootManager _loot;
        private Survival.SurvivalManager _survival;

        private bool _enabled = true;
        private int _shopZombies = 8;
        private double _lockpickChance = 0.5;
        private long _restockMs = 3600000;
        private string _savePath;
        private bool _spotsRegistered;
        private long _lastZombieMs;

        public ShopManager(GameContext context) { _context = context; }

        private Logger Logger => _context.Logger;

        public TickFrequency TickFrequency => TickFrequency.Regular;

        public void Initialize()
        {
            var cfg = _context.Configuration;
            _enabled = cfg.GetBool("Shops", "Enabled", true);
            _shopZombies = Math.Max(0, cfg.GetInt("Shops", "ShopZombies", 8));
            _lockpickChance = Math.Min(1.0, Math.Max(0.0, cfg.GetDouble("Shops", "ShopLockpickChance", 0.5)));
            _restockMs = Math.Max(60000, cfg.GetInt("Shops", "ShopRestockMs", 3600000));
            var configPath = cfg.FilePath;
            _savePath = !string.IsNullOrEmpty(configPath)
                ? System.IO.Path.Combine(System.IO.Path.GetDirectoryName(configPath), "extinction_shops.ini")
                : null;
            LoadShops();
            LoadUnlocked();
            LockAllDoors();
            int doors = 0;
            foreach (var kv in _shops) doors += kv.Value.Doors.Count;
            Logger.Info("Shop system initialized ({0} shops, {1} doors).", _shops.Count, doors);
        }

        public void Tick()
        {
            if (!_enabled) return;
            var player = GamePlayer.TryGetPed();
            if (player == null || !player.Exists() || player.IsDead) return;
            long nowMs = Environment.TickCount;
            var playerPos = ToWorld(player.Position);
            if (!_spotsRegistered) RegisterSpots();
            UpdateBlips(playerPos);
            SyncShopSpots(playerPos);
            MaintainZombies(playerPos, nowMs);
        }

        public void Shutdown()
        {
            try
            {
                foreach (var kv in _blips)
                {
                    try { kv.Value?.Delete(); } catch { }
                }
                _blips.Clear();
                foreach (var kv in _shops)
                {
                    try { SetShopDoors(kv.Value, false); } catch { }
                }
            }
            catch { }
        }

        private void LoadShops()
        {
            _shops.Clear();
            try
            {
                var cfg = _context.Configuration;
                var byType = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
                foreach (var section in cfg.GetSectionNames())
                {
                    if (!section.StartsWith("Shop.", StringComparison.OrdinalIgnoreCase)) continue;
                    var key = section.Substring(5).Trim();
                    if (string.IsNullOrEmpty(key)) continue;
                    try
                    {
                        var type = cfg.GetString(section, "Type", "Minimarket") ?? "Minimarket";
                        var label = cfg.GetString(section, "Label", key);
                        if (string.IsNullOrEmpty(label)) label = key;
                        if (!Zones.ZonePolicy.TryParseCenter(cfg.GetString(section, "Pos", string.Empty) ?? string.Empty, out var pos))
                        {
                            Logger.Warning("Shop {0}: invalid Pos skipped.", key);
                            continue;
                        }
                        var data = new ShopData
                        {
                            Key = key,
                            Type = type,
                            Label = label,
                            Table = ShopPolicy.TableFor(type),
                            X = pos.X, Y = pos.Y, Z = pos.Z
                        };
                        TryAddDoor(cfg, section, "DoorModel", "DoorPos", data);
                        TryAddDoor(cfg, section, "DoorModel2", "DoorPos2", data);
                        _shops[key] = data;
                        if (!byType.TryGetValue(data.Type, out var n)) n = 0;
                        byType[data.Type] = n + 1;
                    }
                    catch (Exception ex) { Logger.Debug("Shop {0} load failed: {1}", key, ex.Message); }
                }
                var doorShops = 0;
                foreach (var kv in _shops) if (kv.Value.Doors.Count > 0) doorShops++;
                Logger.Info("Shops loaded: {0} ({1} with doors).", _shops.Count, doorShops);
                foreach (var kv in byType) Logger.Info("Shop type {0}: {1}.", kv.Key, kv.Value);
            }
            catch (Exception ex) { Logger.Debug("Shop load failed: {0}", ex.Message); }
        }

        private static void TryAddDoor(Core.Configuration cfg, string section, string modelKey, string posKey, ShopData data)
        {
            try
            {
                int model = cfg.GetInt(section, modelKey, 0);
                if (model == 0) return;
                if (!Zones.ZonePolicy.TryParseCenter(cfg.GetString(section, posKey, string.Empty) ?? string.Empty, out var pos)) return;
                data.Doors.Add(new ShopDoor { Model = model, X = pos.X, Y = pos.Y, Z = pos.Z });
            }
            catch { }
        }

        private void LoadUnlocked()
        {
            _unlocked.Clear();
            if (string.IsNullOrEmpty(_savePath)) return;
            try
            {
                string text = null;
                if (Core.SaveFiles.TryReadText(_savePath, out var main)
                    && Core.SaveFiles.IsSupportedVersion(main)) text = main;
                else if (Core.SaveFiles.TryReadBackupText(_savePath, out var backup)
                    && Core.SaveFiles.IsSupportedVersion(backup)) text = backup;
                if (text == null) return;
                text = Core.SaveMigration.Migrate(text);
                if (ShopSave.TryParse(text, out var unlocked) && unlocked != null)
                {
                    foreach (var key in unlocked) _unlocked.Add(key);
                }
            }
            catch (Exception ex) { Logger.Debug("Shop unlock load failed: {0}", ex.Message); }
        }

        private void SaveUnlocked()
        {
            if (string.IsNullOrEmpty(_savePath)) return;
            try { Core.SaveFiles.WriteAtomic(_savePath, ShopSave.Format(_unlocked)); }
            catch (Exception ex) { Logger.Debug("Shop unlock save failed: {0}", ex.Message); }
        }

        private void LockAllDoors()
        {
            foreach (var kv in _shops)
            {
                try { SetShopDoors(kv.Value, !_unlocked.Contains(kv.Key)); } catch { }
            }
        }

        /// <summary>
        /// Door states drift as areas stream; re-assert nearby locks and keep
        /// loot spots in sync (locked door-shops have no loot until picked).
        /// </summary>
        private void SyncShopSpots(WorldPosition playerPos)
        {
            try
            {
                if (_loot == null)
                {
                    try { _loot = _context.Services.Resolve<Loot.LootManager>(); } catch { }
                }
                foreach (var kv in _shops)
                {
                    try
                    {
                        var s = kv.Value;
                        if (s == null) continue;
                        float dx = playerPos.X - s.X;
                        float dy = playerPos.Y - s.Y;
                        if (dx * dx + dy * dy > 150f * 150f) continue;
                        bool unlocked = _unlocked.Contains(s.Key);
                        if (s.Doors.Count > 0) SetShopDoors(s, !unlocked);
                        if (_loot == null) continue;
                        string name = "Shop." + s.Key;
                        bool hasSpot = _loot.FindSpot(name) != null;
                        if (s.Doors.Count > 0 && !unlocked)
                        {
                            if (hasSpot) _loot.RemoveSpot(name);
                        }
                        else if (!hasSpot)
                        {
                            _loot.AddDynamicSpot(name, new WorldPosition(s.X, s.Y, s.Z),
                                SpotRadiusM, s.Table, _restockMs, 0, oneShot: false);
                        }
                    }
                    catch { }
                }
            }
            catch (Exception ex) { Logger.Debug("Shop sync failed: {0}", ex.Message); }
        }

        private void SetShopDoors(ShopData shop, bool locked)
        {
            if (shop == null || shop.Doors.Count == 0) return;
            foreach (var door in shop.Doors)
            {
                try
                {
                    Function.Call(Hash.SET_STATE_OF_CLOSEST_DOOR_OF_TYPE,
                        unchecked((uint)door.Model), door.X, door.Y, door.Z, locked, 0f, 0);
                }
                catch (Exception ex) { Logger.Debug("Shop {0} door failed: {1}", shop.Key, ex.Message); }
            }
        }

        private void RegisterSpots()
        {
            try
            {
                if (_loot == null)
                {
                    try { _loot = _context.Services.Resolve<Loot.LootManager>(); } catch { }
                }
                if (_loot == null) return;
                foreach (var kv in _shops)
                {
                    try
                    {
                        var s = kv.Value;
                        if (s == null) continue;
                        string name = "Shop." + s.Key;
                        _loot.RemoveSpot(name);
                        _loot.AddDynamicSpot(name, new WorldPosition(s.X, s.Y, s.Z),
                            SpotRadiusM, s.Table, _restockMs, 0, oneShot: false);
                    }
                    catch (Exception ex) { Logger.Debug("Shop spot failed: {0}", ex.Message); }
                }
                _spotsRegistered = true;
                Logger.Info("Shop loot spots registered ({0}).", _shops.Count);
            }
            catch (Exception ex) { Logger.Debug("Shop spots failed: {0}", ex.Message); }
        }

        private void UpdateBlips(WorldPosition playerPos)
        {
            foreach (var kv in _shops)
            {
                try
                {
                    var s = kv.Value;
                    if (s == null) continue;
                    float dx = playerPos.X - s.X;
                    float dy = playerPos.Y - s.Y;
                    float d2 = dx * dx + dy * dy;
                    bool shown = _blips.ContainsKey(s.Key);
                    if (!ShopPolicy.ShouldShowBlip(d2, shown)) continue;
                    if (shown)
                    {
                        try
                        {
                            if (_blips.TryGetValue(s.Key, out var old))
                            {
                                _blips.Remove(s.Key);
                                try { old?.Delete(); } catch { }
                            }
                        }
                        catch { }
                    }
                    else
                    {
                        Blip blip = null;
                        try { blip = Function.Call<Blip>(Hash.ADD_BLIP_FOR_COORD, s.X, s.Y, s.Z); } catch { continue; }
                        if (blip == null) continue;
                        try
                        {
                            blip.Sprite = BlipSprite.Store;
                            blip.Color = BlipColor.White;
                            blip.Name = s.Label;
                        }
                        catch { try { blip.Delete(); } catch { } continue; }
                        _blips[s.Key] = blip;
                    }
                }
                catch { }
            }
        }

        private void MaintainZombies(WorldPosition playerPos, long nowMs)
        {
            if (_shopZombies <= 0) return;
            if (Core.GameClock.ElapsedMs(nowMs, _lastZombieMs) < ZombiePassMs) return;
            _lastZombieMs = nowMs;
            try
            {
                if (_zombies == null)
                {
                    try { _zombies = _context.Services.Resolve<Zombies.ZombieManager>(); } catch { }
                }
                if (_zombies == null) return;
                foreach (var kv in _shops)
                {
                    try
                    {
                        var s = kv.Value;
                        if (s == null) continue;
                        var spot = new WorldPosition(s.X, s.Y, s.Z);
                        float dx = playerPos.X - s.X;
                        float dy = playerPos.Y - s.Y;
                        if (dx * dx + dy * dy > ZombieNearM * ZombieNearM) continue;
                        int count = 0;
                        try { count = _zombies.HostilesNear(spot, ZombieCountM); } catch { continue; }
                        if (count >= _shopZombies) continue;
                        var pos = RingPoint(_rng, spot, ZombieRingMinM, ZombieRingMaxM);
                        if (pos == null) continue;
                        var type = _rng.NextDouble() < 0.8
                            ? Zombies.ZombieType.Walker
                            : Zombies.ZombieType.Runner;
                        _zombies.QueueSpawn(type, pos.Value, false, -1);
                    }
                    catch { }
                }
            }
            catch (Exception ex) { Logger.Debug("Shop zombies failed: {0}", ex.Message); }
        }

        private static WorldPosition? RingPoint(WorldPosition center, float minD, float maxD)
        {
            return RingPoint(new Random(), center, minD, maxD);
        }

        internal static WorldPosition? RingPoint(Random rng, WorldPosition center, float minD, float maxD)
        {
            try
            {
                for (int i = 0; i < 12; i++)
                {
                    double angle = rng.NextDouble() * Math.PI * 2.0;
                    float dist = minD + (float)rng.NextDouble() * Math.Max(1f, maxD - minD);
                    float x = center.X + (float)Math.Cos(angle) * dist;
                    float y = center.Y + (float)Math.Sin(angle) * dist;
                    var ground = Extinction.WorldGeometry.TryGetOutdoorGround(x, y, center.Z, true);
                    if (ground != null) return ground;
                }
            }
            catch { }
            return null;
        }

        /// <summary>
        /// E interaction at a locked shop door: with a lockpick consumes one
        /// and rolls the 50% open; without one just warns. Consumes the key
        /// press whenever a shop door is handled so loot behind it is gated.
        /// </summary>
        public bool TryShopInteract()
        {
            try
            {
                var player = GamePlayer.TryGetPed();
                if (player == null || !player.Exists() || player.IsDead) return false;
                ShopData best = null;
                float bestD = float.MaxValue;
                foreach (var kv in _shops)
                {
                    var s = kv.Value;
                    if (s == null || s.Doors.Count == 0) continue;
                    foreach (var d in s.Doors)
                    {
                        float dx = player.Position.X - d.X;
                        float dy = player.Position.Y - d.Y;
                        float dz = player.Position.Z - d.Z;
                        float dist = (float)Math.Sqrt(dx * dx + dy * dy + dz * dz);
                        if (dist < bestD) { bestD = dist; best = s; }
                    }
                }
                if (best == null || bestD > DoorInteractM) return false;
                if (_unlocked.Contains(best.Key)) return false;
                if (_survival == null)
                {
                    try { _survival = _context.Services.Resolve<Survival.SurvivalManager>(); } catch { }
                }
                int have = 0;
                try { have = _survival != null ? _survival.Inventory.Get("LOCKPICK") : 0; } catch { }
                if (have <= 0)
                {
                    Notify.Show("Trancada! Precisa de gazua.");
                    return true;
                }
                try { _survival.Inventory.Consume("LOCKPICK", 1); }
                catch { return false; }
                double chance = 0.5;
                try
                {
                    var cfg = _context.Configuration;
                    if (cfg != null) chance = cfg.GetDouble("Shops", "ShopLockpickChance", 0.5);
                }
                catch { }
                if (!ShopPolicy.TryPickLock(_rng.NextDouble(), chance))
                {
                    Notify.Show("Gazua quebrou! Tente de novo.");
                    return true;
                }
                SetShopDoors(best, false);
                _unlocked.Add(best.Key);
                SaveUnlocked();
                Notify.Show("Destrancada!");
                Logger.Info("Shop unlocked: {0}.", best.Key);
                return true;
            }
            catch (Exception ex) { Logger.Debug("Shop interact failed: {0}", ex.Message); return false; }
        }

        /// <summary>
        /// Sells <paramref name="count"/> units of <paramref name="itemId"/> to the trader,
        /// crediting gold to the player's wallet (weightless, unlimited stack).
        /// Requires the player to be near an unlocked shop. Returns false if the item
        /// cannot be sold, the player doesn't have enough, or no shop is nearby.
        /// </summary>
        public bool TrySellItem(string itemId, int count)
        {
            if (string.IsNullOrEmpty(itemId) || count <= 0) return false;
            if (!ShopPolicy.CanSell(itemId)) return false;

            var player = GamePlayer.TryGetPed();
            if (player == null || !player.Exists() || player.IsDead) return false;

            // Must be near an unlocked shop to trade.
            bool nearUnlockedShop = false;
            foreach (var kv in _shops)
            {
                var s = kv.Value;
                if (s == null || !_unlocked.Contains(s.Key)) continue;
                float dx = player.Position.X - s.X;
                float dy = player.Position.Y - s.Y;
                float dz = player.Position.Z - s.Z;
                if (Math.Sqrt(dx * dx + dy * dy + dz * dz) <= DoorInteractM)
                {
                    nearUnlockedShop = true;
                    break;
                }
            }
            if (!nearUnlockedShop) return false;

            var survival = Survival();
            if (survival == null) return false;
            int have = survival.Inventory.Get(itemId);
            if (have < count) return false;

            var cfg = _context.Configuration;
            int buyPrice = cfg != null ? cfg.GetInt("Trader", itemId, 0) : 0;
            double sellRate = cfg != null ? cfg.GetDouble("Trader", "SellRate", 0.3) : 0.3;
            int specificSell = cfg != null ? cfg.GetInt("Trader.Sell", itemId, -1) : -1;

            int unitPrice;
            if (specificSell > 0)
                unitPrice = specificSell;
            else
                unitPrice = ShopPolicy.GetSellPrice(buyPrice, sellRate);

            if (unitPrice <= 0) return false;

            int totalGold = unitPrice * count;

            // Consume items.
            for (int i = 0; i < count; i++)
            {
                if (!survival.Inventory.Consume(itemId, 1)) return false;
            }

            // Credit gold to the weightless wallet (unlimited stack).
            survival.Inventory.AddWithMaximum("GOLD", totalGold, int.MaxValue);

            Logger.Info("Shop: sold {0}x {1} for {2} gold.", count, itemId, totalGold);
            Notify.Show($"Vendeu {count}x {InventoryLabels.DisplayName(itemId)} por {totalGold} ouro.");
            Core.GameAudio.Select(_context.Configuration);
            return true;
        }

        private Survival.SurvivalManager Survival()
        {
            try
            {
                if (_survival == null) _survival = _context.Services.Resolve<Survival.SurvivalManager>();
                return _survival;
            }
            catch { return null; }
        }

        private static WorldPosition ToWorld(Vector3 v)
        {
            return new WorldPosition(v.X, v.Y, v.Z);
        }

        private sealed class ShopData
        {
            public string Key;
            public string Type;
            public string Label;
            public string Table;
            public float X;
            public float Y;
            public float Z;
            public readonly System.Collections.Generic.List<ShopDoor> Doors = new System.Collections.Generic.List<ShopDoor>();
        }

        private sealed class ShopDoor
        {
            public int Model;
            public float X;
            public float Y;
            public float Z;
        }
    }
}
