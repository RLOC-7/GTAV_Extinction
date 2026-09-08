using System;
using System.Collections.Generic;
using System.Text;
using Extinction.Core;
using Extinction.Loot;
using Extinction.Survival;
using GTA;
using GTA.Math;
using GTA.Native;
using GTA.UI;

namespace Extinction.Shelter
{
    public sealed class ShelterManager : IGameSystem, IFrequencyTickable
    {
        private readonly GameContext _context;
        private readonly Random _rng = new Random();
        private readonly Dictionary<string, int> _storage = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        private readonly List<Recipe> _recipes = new List<Recipe>();
        private SurvivalManager _survivalManager;

        private string _savePath;
        private Prop _tentProp;
        private Blip _shelterBlip;

        public bool HasShelter { get; private set; }

        public WorldPosition Position { get; private set; }

        public int Level { get; private set; } = 1;

        public int MaxLevel => 4;

        public bool IsFortified => Level >= 4;

        public IReadOnlyDictionary<string, int> Storage => _storage;

        public IReadOnlyList<Recipe> Recipes => _recipes;

        public int StorageCapPerItem => 25 * Math.Max(1, Level);

        public float ProtectionRadius => 25f * Level;

        public ShelterManager(GameContext context) { _context = context; }

        public TickFrequency TickFrequency => TickFrequency.Regular;

        private Logger Logger => _context.Logger;

        public void Initialize()
        {
            LoadRecipes();
            var cfg = _context.Configuration;
            var configPath = cfg.FilePath;
            _savePath = !string.IsNullOrEmpty(configPath) ? System.IO.Path.Combine(System.IO.Path.GetDirectoryName(configPath), "extinction_shelter.ini") : null;
            LoadShelter();
            Logger.Info("Shelter system initialized (hasShelter={0}, recipes={1}).", HasShelter, _recipes.Count);
        }

        public bool IsProtected(WorldPosition pos)
        {
            if (!HasShelter) return false;
            return Position.DistanceTo(pos) < ProtectionRadius;
        }

        public bool TryShelterInteract()
        {
            var player = GamePlayer.TryGetPed();
            if (player == null || !player.Exists() || player.IsDead) return false;
            try { if (player.IsInVehicle()) return false; } catch { }
            var playerPos = ToWorld(player.Position);

            if (HasShelter && playerPos.DistanceTo(Position) < 5f)
            {
                ShelterHud panel = null;
                try { panel = _context.Services.Resolve<ShelterHud>(); } catch { }
                if (panel == null) return false;
                panel.Open();
                return true;
            }

            if (!HasShelter)
            {
                var survival = Survival();
                if (survival != null && survival.Inventory.Get("Tent") > 0)
                {
                    return PlaceTent(player, playerPos);
                }
            }
            return false;
        }

        private bool PlaceTent(Ped player, WorldPosition playerPos)
        {
            var survival = Survival();
            if (survival == null || !survival.Inventory.Consume("Tent")) return false;
            var forward = player.ForwardVector;
            var pos = Extinction.WorldGeometry.GroundClamp(
                playerPos.X + forward.X * 3f, playerPos.Y + forward.Y * 3f, playerPos.Z);
            Position = pos;
            Level = 1;
            HasShelter = true;
            SpawnTentProp();
            SpawnBlip();
            SaveShelter();
            Logger.Info("Shelter placed at {0}.", pos);
            Notification.Show("Abrigo montado! E para gerenciar");
            return true;
        }

        public bool PickupTent()
        {
            if (!HasShelter) return false;
            if (_storage.Count > 0)
            {
                Notification.Show("Esvazie o bau primeiro!");
                return true;
            }
            var survival = Survival();
            if (survival == null) return false;
            if (survival.Inventory.Get("Tent") >= survival.Inventory.MaxPerItem)
            {
                Notification.Show("Mochila cheia!");
                return true;
            }
            survival.Inventory.Add("Tent", 1);
            ClearWorldObjects();
            HasShelter = false;
            Level = 1;
            SaveShelter();
            Notification.Show("Tenda recolhida");
            return true;
        }

        public void Sleep()
        {
            var player = GamePlayer.TryGetPed();
            var survival = Survival();
            if (player == null || !player.Exists() || survival == null) return;
            try
            {
                player.Health = player.MaxHealth;
                survival.RestoreHunger(100);
                survival.RestoreThirst(100);
                survival.RestoreFatigue(100);
                survival.Stats.BleedExpiries.Clear();
            }
            catch { }
            SaveShelter();
            Logger.Info("Slept at shelter (full restore, clock untouched).");
            Notification.Show("Descansado! HP e vitais cheios");
        }

        public bool Deposit(string id)
        {
            var survival = Survival();
            if (survival == null || string.IsNullOrEmpty(id)) return false;
            int have = survival.Inventory.Get(id);
            if (have <= 0) return false;
            int stored = _storage.TryGetValue(id, out var s) ? s : 0;
            int space = StorageCapPerItem - stored;
            if (space <= 0) { Notification.Show("Bau cheio!"); return true; }
            int move = Math.Min(have, space);
            if (!survival.Inventory.Consume(id, move)) return false;
            _storage[id] = stored + move;
            SaveShelter();
            return true;
        }

        public bool Withdraw(string id)
        {
            var survival = Survival();
            if (survival == null || string.IsNullOrEmpty(id)) return false;
            if (!_storage.TryGetValue(id, out var stored) || stored <= 0) return false;
            if (survival.Inventory.Get(id) >= survival.Inventory.MaxPerItem)
            {
                Notification.Show("Mochila cheia!");
                return true;
            }
            int move = Math.Min(stored, survival.Inventory.MaxPerItem - survival.Inventory.Get(id));
            _storage[id] = stored - move;
            if (_storage[id] <= 0) _storage.Remove(id);
            survival.Inventory.Add(id, move);
            SaveShelter();
            return true;
        }

        public bool Craft(string recipeName)
        {
            var survival = Survival();
            if (survival == null) return false;
            Recipe recipe = null;
            foreach (var r in _recipes)
            {
                if (r.Name.Equals(recipeName, StringComparison.OrdinalIgnoreCase)) { recipe = r; break; }
            }
            if (recipe == null) return false;

            if (recipe.Result.StartsWith("AMMO:", StringComparison.OrdinalIgnoreCase))
            {
                if (!CraftingPolicy.CanCraft(survival.Inventory.Counts, recipe)) return false;
                string weaponName = LootItem.AmmoWeaponName(recipe.Result);
                var player = GamePlayer.TryGetPed();
                if (player == null || !player.Exists()) return false;
                int ammo = recipe.Count;
                foreach (var kv in recipe.Ingredients)
                {
                    if (kv.Value > 0) survival.Inventory.Consume(kv.Key, kv.Value);
                }
                try
                {
                    if (!TryParseWeapon(weaponName, out var hash)) return false;
                    bool owned = Function.Call<bool>(Hash.HAS_PED_GOT_WEAPON, player, (uint)hash, false);
                    if (!owned) Function.Call(Hash.GIVE_WEAPON_TO_PED, player, (uint)hash, ammo, false, false);
                    else Function.Call(Hash.ADD_AMMO_TO_PED, player, (uint)hash, ammo);
                }
                catch (Exception ex) { Logger.Debug("Craft ammo failed: {0}", ex.Message); return false; }
                Logger.Info("Crafted {0} x{1}.", recipe.Result, ammo);
                Notification.Show($"Fabricado: +{ammo} balas!");
                return true;
            }

            if (CraftingPolicy.ApplyCraft(survival.Inventory, recipe))
            {
                Logger.Info("Crafted {0} x{1}.", recipe.Result, recipe.Count);
                Notification.Show($"Fabricado: {recipe.Result}!");
                return true;
            }
            return false;
        }

        public bool Upgrade()
        {
            if (!HasShelter || Level >= MaxLevel) return false;
            var survival = Survival();
            if (survival == null) return false;
            var cost = UpgradeCost(Level + 1);
            foreach (var kv in cost)
            {
                if (survival.Inventory.Get(kv.Key) < kv.Value)
                {
                    Notification.Show($"Falta {kv.Key}!");
                    return true;
                }
            }
            foreach (var kv in cost) survival.Inventory.Consume(kv.Key, kv.Value);
            Level++;
            SaveShelter();
            Logger.Info("Shelter upgraded to level {0}.", Level);
            Notification.Show(Level >= 4 ? "Abrigo FORTIFICADO!" : $"Abrigo nv. {Level}!");
            return true;
        }

        public static Dictionary<string, int> UpgradeCost(int level)
        {
            switch (level)
            {
                case 2: return new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase) { { "Cloth", 4 }, { "Scrap", 4 } };
                case 3: return new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase) { { "Cloth", 8 }, { "Scrap", 8 }, { "Metal", 4 } };
                default: return new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase) { { "Cloth", 12 }, { "Scrap", 12 }, { "Metal", 8 } };
            }
        }

        private void LoadRecipes()
        {
            _recipes.Clear();
            var cfg = _context.Configuration;
            foreach (var section in cfg.GetSectionNames())
            {
                if (!section.StartsWith("Recipe.", StringComparison.OrdinalIgnoreCase)) continue;
                var name = section.Substring(7).Trim();
                if (string.IsNullOrEmpty(name)) continue;
                string result = cfg.GetString(section, "Result", null);
                if (string.IsNullOrEmpty(result)) continue;
                int count = Math.Max(1, cfg.GetInt(section, "Count", 1));
                var recipe = new Recipe(name, result, count);
                foreach (var key in cfg.GetKeys(section))
                {
                    if (key.Equals("Result", StringComparison.OrdinalIgnoreCase) || key.Equals("Count", StringComparison.OrdinalIgnoreCase)) continue;
                    int qty = cfg.GetInt(section, key, 0);
                    if (qty > 0) recipe.Ingredients[key] = qty;
                }
                if (recipe.Ingredients.Count > 0) _recipes.Add(recipe);
            }
            _recipes.Sort((a, b) => string.Compare(a.Name, b.Name, StringComparison.OrdinalIgnoreCase));
        }

        private void SpawnTentProp()
        {
            ClearTentProp();
            string[] candidates = { "prop_tent_01", "prop_skid_tent_01", "prop_skid_tent_02" };
            foreach (var name in candidates)
            {
                try
                {
                    var model = new Model(name);
                    if (!model.IsValid) continue;
                    model.Request(2000);
                    if (!model.IsLoaded) continue;
                    _tentProp = GTA.World.CreateProp(model, new Vector3(Position.X, Position.Y, Position.Z), false, false);
                    model.MarkAsNoLongerNeeded();
                    if (_tentProp != null && _tentProp.Exists()) return;
                }
                catch { }
            }
            Logger.Debug("No tent prop model available; shelter is blip-only.");
        }

        private void SpawnBlip()
        {
            try
            {
                if (_shelterBlip != null) { try { _shelterBlip.Delete(); } catch { } _shelterBlip = null; }
                _shelterBlip = Function.Call<Blip>(Hash.ADD_BLIP_FOR_COORD, Position.X, Position.Y, Position.Z);
                _shelterBlip.Sprite = BlipSprite.Standard;
                _shelterBlip.Color = BlipColor.Yellow;
                _shelterBlip.Name = "Abrigo";
            }
            catch (Exception ex) { Logger.Debug("Shelter blip failed: {0}", ex.Message); }
        }

        private void ClearTentProp()
        {
            try { if (_tentProp != null && _tentProp.Exists()) _tentProp.Delete(); } catch { }
            _tentProp = null;
        }

        private void ClearWorldObjects()
        {
            ClearTentProp();
            try { if (_shelterBlip != null) { _shelterBlip.Delete(); _shelterBlip = null; } } catch { }
        }

        private void SaveShelter()
        {
            if (string.IsNullOrEmpty(_savePath)) return;
            try
            {
                var sb = new StringBuilder();
                sb.AppendLine("SaveVersion=" + Core.SaveFiles.SaveVersion);
                sb.AppendLine("[Shelter]");
                sb.AppendLine("HasShelter=" + (HasShelter ? "true" : "false"));
                sb.AppendLine("Level=" + Level);
                sb.AppendLine("Pos=" + Position.X.ToString(System.Globalization.CultureInfo.InvariantCulture) + "," + Position.Y.ToString(System.Globalization.CultureInfo.InvariantCulture) + "," + Position.Z.ToString(System.Globalization.CultureInfo.InvariantCulture));
                sb.AppendLine("[Storage]");
                foreach (var kv in _storage)
                {
                    if (kv.Value > 0) sb.AppendLine(kv.Key + "=" + kv.Value);
                }
                Core.SaveFiles.WriteAtomic(_savePath, sb.ToString());
            }
            catch (Exception ex) { Logger.Debug("Shelter save failed: {0}", ex.Message); }
        }

        private void LoadShelter()
        {
            if (string.IsNullOrEmpty(_savePath)) return;
            string[] lines;
            try
            {
                if (!System.IO.File.Exists(_savePath)) return;
                lines = System.IO.File.ReadAllLines(_savePath, System.Text.Encoding.UTF8);
            }
            catch (Exception ex) { Logger.Debug("Shelter load failed: {0}", ex.Message); return; }

            string section = string.Empty;
            var values = new Dictionary<string, Dictionary<string, string>>(StringComparer.OrdinalIgnoreCase);
            foreach (var rawLine in lines)
            {
                var line = rawLine.Trim();
                if (line.Length == 0 || line.StartsWith("#") || line.StartsWith(";")) continue;
                if (line.StartsWith("[") && line.EndsWith("]")) { section = line.Substring(1, line.Length - 2).Trim(); continue; }
                int eq = line.IndexOf('=');
                if (eq <= 0) continue;
                if (!values.TryGetValue(section, out var sec)) { sec = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase); values[section] = sec; }
                sec[line.Substring(0, eq).Trim()] = line.Substring(eq + 1).Trim();
            }

            if (values.TryGetValue("Shelter", out var shelter))
            {
                if (shelter.TryGetValue("HasShelter", out var has) && bool.TryParse(has, out var h)) HasShelter = h;
                if (shelter.TryGetValue("Level", out var lvl) && int.TryParse(lvl, out var l)) Level = Math.Max(1, Math.Min(MaxLevel, l));
                if (HasShelter && shelter.TryGetValue("Pos", out var pos) && Zones.ZonePolicy.TryParseCenter(pos, out var p))
                {
                    Position = p;
                    SpawnTentProp();
                    SpawnBlip();
                }
                else HasShelter = false;
            }
            if (values.TryGetValue("Storage", out var storage))
            {
                foreach (var kv in storage)
                {
                    if (int.TryParse(kv.Value, out var count) && count > 0) _storage[kv.Key] = Math.Min(999, count);
                }
            }
            if (HasShelter) Logger.Info("Shelter restored (level {0}, {1} stored).", Level, _storage.Count);
        }

        private static bool TryParseWeapon(string name, out WeaponHash hash)
        {
            if (Enum.TryParse<WeaponHash>(name, true, out hash)) return true;
            if (uint.TryParse(name, out var raw)) { hash = (WeaponHash)raw; return true; }
            hash = default;
            return false;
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

        private static WorldPosition ToWorld(Vector3 v)
        {
            return new WorldPosition(v.X, v.Y, v.Z);
        }

        public void Tick() { }

        public void Shutdown()
        {
            try { SaveShelter(); } catch { }
            try { ClearWorldObjects(); } catch { }
            Logger.Debug("Shelter system shut down.");
        }
    }
}
