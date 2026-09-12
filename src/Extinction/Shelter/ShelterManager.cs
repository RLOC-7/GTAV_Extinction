using System;
using System.Collections.Generic;
using System.Text;
using Extinction.Core;
using Extinction.Loot;
using Extinction.Survival;
using Extinction.UI;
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
        private Prop _workbenchProp;
        private bool _hasWorkbench;
        private WorldPosition _workbenchPos;

        private readonly List<PlacedPiece> _pieces = new List<PlacedPiece>();
        private string _placingBuildId;
        private bool _placingTent;
        private bool _placingWorkbench;
        private bool _touchedHeight;
        private WorldPosition _placeAnchor;
        private int _editingIndex = -2;
        private WorldPosition _ghostPos;
        private float _ghostRot;
        private Prop _ghostProp;

        public bool IsPlacing => !string.IsNullOrEmpty(_placingBuildId);

        public int PlacedCount => _pieces.Count;

        public int MaxPieces => int.MaxValue;

        public bool HasShelter { get; private set; }

        public WorldPosition Position { get; private set; }

        public int Level { get; private set; } = 1;

        public int MaxLevel => 4;

        public bool IsFortified => Level >= 4;

        public IReadOnlyDictionary<string, int> Storage => _storage;

        public int StorageVersion { get; private set; }

        public IReadOnlyList<Recipe> Recipes => _recipes;

        public int StorageCapPerItem => 25 * Math.Max(1, Level);

        private float _protectionRadius = Zones.SafeZonePolicy.DefaultTentRadius;
        private float _sleepEnemyRadius = 50f;
        private int _sleepHours = 8;

        public float ProtectionRadius => _protectionRadius;

        public bool IsInTentSafezone(WorldPosition pos)
        {
            return Zones.SafeZonePolicy.IsInTentRadius(Position, HasShelter, pos, _protectionRadius);
        }

        public bool IsProtected(WorldPosition pos)
        {
            return IsInTentSafezone(pos);
        }

        public ShelterManager(GameContext context) { _context = context; }

        public TickFrequency TickFrequency => TickFrequency.Regular;

        private Logger Logger => _context.Logger;

        public void Initialize()
        {
            LoadRecipes();
            var cfg = _context.Configuration;
            _protectionRadius = Zones.SafeZonePolicy.ClampTentRadius(cfg.GetDouble("SafeArea", "TentRadius", Zones.SafeZonePolicy.DefaultTentRadius));
            _sleepEnemyRadius = Math.Max(10f, (float)cfg.GetDouble("Shelter", "SleepEnemyRadius", 50.0));
            _sleepHours = Math.Max(1, Math.Min(12, cfg.GetInt("Shelter", "SleepHours", 8)));
            var configPath = cfg.FilePath;
            _savePath = !string.IsNullOrEmpty(configPath) ? System.IO.Path.Combine(System.IO.Path.GetDirectoryName(configPath), "extinction_shelter.ini") : null;
            LoadShelter();
            Logger.Info("Shelter system initialized (hasShelter={0}, recipes={1}).", HasShelter, _recipes.Count);
        }

        public bool TryShelterInteract(bool shift)
        {
            var player = GamePlayer.TryGetPed();
            if (player == null || !player.Exists() || player.IsDead) return false;
            bool inVehicle = false;
            try { inVehicle = player.IsInVehicle(); } catch { }
            var playerPos = ToWorld(player.Position);

            if (_hasWorkbench && playerPos.DistanceTo(_workbenchPos) < 3f)
            {
                if (shift && !inVehicle)
                {
                    return PickupWorkbench();
                }
                if (shift && inVehicle) return false;
                ShelterHud bench = null;
                try { bench = _context.Services.Resolve<ShelterHud>(); } catch { }
                if (bench == null) return false;
                bench.OpenWorkbench();
                return true;
            }

            if (IsPlacing)
            {
                if (inVehicle) return false;
                PickupPlacing();
                return true;
            }

            if (HasShelter)
            {
                int pieceIndex = NearestPiece(playerPos, 3f);
                if (pieceIndex >= 0)
                {
                    if (inVehicle) return false;
                    var piece = _pieces[pieceIndex];
                    var def = Buildables.ById(piece.BuildId);
                    if (def != null && def.IsDoor && !shift)
                    {
                        piece.Locked = !piece.Locked;
                        ApplyCollision(piece);
                        SaveShelter();
                        Notify.Show(piece.Locked ? "Trancada!" : "Destrancada!");
                        return true;
                    }
                    if (def != null && def.IsContainer && !shift)
                    {
                        ShelterHud chest = null;
                        try { chest = _context.Services.Resolve<ShelterHud>(); } catch { }
                        if (chest == null) return false;
                        chest.OpenChest();
                        return true;
                    }
                    StartEditing(pieceIndex);
                    return true;
                }

                if (playerPos.DistanceTo(Position) < 5f)
                {
                    ShelterHud panel = null;
                    try { panel = _context.Services.Resolve<ShelterHud>(); } catch { }
                    if (panel == null) return false;
                    panel.Open();
                    return true;
                }

                return false;
            }

            return false;
        }

        public bool TryShelterInteract()
        {
            return TryShelterInteract(false);
        }

        private int NearestPiece(WorldPosition pos, float maxDist)
        {
            int best = -1;
            float bestDist = maxDist;
            for (int i = 0; i < _pieces.Count; i++)
            {
                float d = pos.DistanceTo(_pieces[i].Pos);
                if (d < bestDist) { bestDist = d; best = i; }
            }
            return best;
        }

        private bool IsCampfireNearPlayer(float radius)
        {
            var player = GamePlayer.TryGetPed();
            if (player == null || !player.Exists()) return false;
            var p = player.Position;
            return IsCampfireNear(new WorldPosition(p.X, p.Y, p.Z), radius);
        }

        public bool IsCampfireNear(WorldPosition pos, float radius)
        {
            foreach (var piece in _pieces)
            {
                if (piece.BuildId.Equals("BUILD_CAMPFIRE", StringComparison.OrdinalIgnoreCase)
                    && pos.DistanceTo(piece.Pos) < radius) return true;
            }
            return false;
        }

        public bool IsNearBuildable(WorldPosition pos, float radius)
        {
            foreach (var piece in _pieces)
            {
                if (pos.DistanceTo(piece.Pos) < radius) return true;
            }
            return false;
        }

        public bool PickupTent()
        {
            if (!HasShelter) return false;
            if (_storage.Count > 0)
            {
                Notify.Show("Esvazie o bau primeiro!");
                return true;
            }
            var survival = Survival();
            if (survival == null) return false;
            if (survival.Inventory.Get("Tent") >= survival.Inventory.MaxPerItem)
            {
                Notify.Show("Mochila cheia!");
                return true;
            }
            survival.Inventory.Add("Tent", 1);
            ClearWorldObjects();
            HasShelter = false;
            Level = 1;
            SaveShelter();
            Notify.Show("Tenda recolhida");
            return true;
        }

        public void Sleep()
        {
            var player = GamePlayer.TryGetPed();
            var survival = Survival();
            if (player == null || !player.Exists() || survival == null) return;
            try
            {
                int foes = 0;
                try
                {
                    var zombies = _context.Services.Resolve<Zombies.ZombieManager>();
                    if (zombies != null) foes = zombies.HostilesNear(ToWorld(player.Position), _sleepEnemyRadius);
                }
                catch { }
                if (foes > 0)
                {
                    Notify.Show($"Inimigos proximos ({foes})! Limpe a area.");
                    Logger.Info("Sleep refused: {0} hostiles near.", foes);
                    return;
                }
            }
            catch { }
            try
            {
                player.Health = player.MaxHealth;
                survival.RestoreHunger(100);
                survival.RestoreThirst(100);
                survival.RestoreFatigue(100);
                survival.Stats.BleedExpiries.Clear();
            }
            catch { }
            try
            {
                var clock = GTA.World.CurrentTimeOfDay;
                GTA.World.CurrentTimeOfDay = clock.Add(new TimeSpan(_sleepHours, 0, 0));
            }
            catch (Exception ex) { Logger.Debug("Sleep clock failed: {0}", ex.Message); }
            try
            {
                Function.Call(Hash.CLEAR_PED_BLOOD_DAMAGE, player);
                Function.Call(Hash.CLEAR_PED_LAST_WEAPON_DAMAGE, player);
            }
            catch (Exception ex) { Logger.Debug("Sleep cleanup failed: {0}", ex.Message); }
            try
            {
                var skies = new[] { Weather.Clear, Weather.Clouds, Weather.Overcast, Weather.Smog, Weather.Foggy };
                GTA.World.Weather = skies[new Random().Next(skies.Length)];
            }
            catch (Exception ex) { Logger.Debug("Sleep weather failed: {0}", ex.Message); }
            SaveShelter();
            Logger.Info("Slept at shelter (+{0}h).", _sleepHours);
            Notify.Show($"Descansado! +{_sleepHours}h, HP e vitais cheios");
        }

        public bool Deposit(string id, int qty = int.MaxValue)
        {
            var survival = Survival();
            if (survival == null || string.IsNullOrEmpty(id)) return false;
            if (id.StartsWith("WEAPON_", StringComparison.OrdinalIgnoreCase)) return DepositWeapon(id);
            int have = survival.Inventory.Get(id);
            if (have <= 0) return false;
            int want = qty <= 0 ? have : Math.Min(have, qty);
            int stored = _storage.TryGetValue(id, out var s) ? s : 0;
            int space = StorageCapPerItem - stored;
            if (space <= 0) { Notify.Show("Bau cheio!"); return true; }
            int move = Math.Min(want, space);
            if (!survival.Inventory.Consume(id, move)) return false;
            _storage[id] = stored + move;
            StorageVersion++;
            SaveShelter();
            return true;
        }

        public bool Withdraw(string id, int qty = int.MaxValue)
        {
            var survival = Survival();
            if (survival == null || string.IsNullOrEmpty(id)) return false;
            if (id.StartsWith("WEAPON_", StringComparison.OrdinalIgnoreCase)) return WithdrawWeapon(id);
            if (!_storage.TryGetValue(id, out var stored) || stored <= 0) return false;
            if (survival.Inventory.Get(id) >= survival.Inventory.MaxPerItem)
            {
                Notify.Show("Mochila cheia!");
                return true;
            }
            int want = qty <= 0 ? stored : Math.Min(stored, qty);
            int move = Math.Min(want, survival.Inventory.MaxPerItem - survival.Inventory.Get(id));
            if (move <= 0) return false;
            _storage[id] = stored - move;
            if (_storage[id] <= 0) _storage.Remove(id);
            survival.Inventory.Add(id, move);
            StorageVersion++;
            SaveShelter();
            return true;
        }

        private static bool TryParseWeaponHash(string name, out WeaponHash hash)
        {
            hash = default;
            try
            {
                if (Enum.TryParse<WeaponHash>(Core.WeaponNames.Normalize(name), true, out hash)) return true;
                if (uint.TryParse(name, out var raw)) { hash = (WeaponHash)raw; return true; }
            }
            catch { }
            return false;
        }

        /// <summary>
        /// Owned ped weapons (id to ammo) for the chest UI. Weapons live on
        /// the ped, never in the inventory dict, so the chest lists them
        /// from here; deposit/withdraw move weapon + ammo together.
        /// </summary>
        public Dictionary<string, int> OwnedWeapons()
        {
            var owned = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            try
            {
                var player = GamePlayer.TryGetPed();
                if (player == null || !player.Exists() || player.IsDead) return owned;
                foreach (WeaponHash hash in Enum.GetValues(typeof(WeaponHash)))
                {
                    try
                    {
                        if (hash == WeaponHash.Unarmed) continue;
                        if (!Function.Call<bool>(Hash.HAS_PED_GOT_WEAPON, player, (uint)hash, false)) continue;
                        int ammo = 0;
                        try { ammo = Function.Call<int>(Hash.GET_AMMO_IN_PED_WEAPON, player, (uint)hash); } catch { }
                        string name = null;
                        try { name = Core.WeaponNames.ToId(Enum.GetName(typeof(WeaponHash), (uint)hash)); } catch { }
                        if (string.IsNullOrEmpty(name)
                            || name.Equals("WEAPON_UNARMED", StringComparison.OrdinalIgnoreCase)) continue;
                        owned[name] = Math.Max(0, ammo);
                    }
                    catch { }
                }
            }
            catch (Exception ex) { Logger.Debug("Owned weapons failed: {0}", ex.Message); }
            return owned;
        }

        private bool DepositWeapon(string id)
        {
            var player = GamePlayer.TryGetPed();
            if (player == null || !player.Exists()) return false;
            if (!TryParseWeaponHash(id, out var hash)) return false;
            int ammo = 0;
            try
            {
                if (!Function.Call<bool>(Hash.HAS_PED_GOT_WEAPON, player, (uint)hash, false)) return false;
                try { ammo = Function.Call<int>(Hash.GET_AMMO_IN_PED_WEAPON, player, (uint)hash); } catch { }
                Function.Call(Hash.REMOVE_WEAPON_FROM_PED, player, (uint)hash);
            }
            catch (Exception ex) { Logger.Debug("Weapon deposit failed: {0}", ex.Message); return false; }
            int stored = _storage.TryGetValue(id, out var s) ? s : 0;
            _storage[id] = stored + Math.Max(0, ammo);
            StorageVersion++;
            SaveShelter();
            Logger.Info("Weapon stored: {0} ({1} ammo).", id, ammo);
            Notify.Show("Arma guardada!");
            return true;
        }

        private bool WithdrawWeapon(string id)
        {
            var player = GamePlayer.TryGetPed();
            if (player == null || !player.Exists()) return false;
            if (!TryParseWeaponHash(id, out var hash)) return false;
            if (!_storage.TryGetValue(id, out var stored) || stored < 0) return false;
            try
            {
                bool owned = Function.Call<bool>(Hash.HAS_PED_GOT_WEAPON, player, (uint)hash, false);
                if (!owned) Function.Call(Hash.GIVE_WEAPON_TO_PED, player, (uint)hash, Math.Max(1, stored), false, false);
                else if (stored > 0) Function.Call(Hash.ADD_AMMO_TO_PED, player, (uint)hash, stored);
                Function.Call(Hash.SET_CURRENT_PED_WEAPON, player, (uint)hash, true);
            }
            catch (Exception ex) { Logger.Debug("Weapon withdraw failed: {0}", ex.Message); return false; }
            _storage.Remove(id);
            StorageVersion++;
            SaveShelter();
            Logger.Info("Weapon taken: {0} ({1} ammo).", id, stored);
            Notify.Show("Arma retirada!");
            return true;
        }

        public bool CanCraftWithDiscount(Recipe recipe)
        {
            var survival = Survival();
            if (survival == null) return false;
            return CraftingPolicy.CanCraft(survival.Inventory.Counts, recipe, CraftDiscountRate());
        }

        public double CraftDiscountRate()
        {
            try
            {
                var progression = _context.Services.Resolve<Progression.ProgressionManager>();
                return progression != null ? progression.CraftDiscount() : 0.0;
            }
            catch { return 0.0; }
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
            if (recipe.Station.Equals("Campfire", StringComparison.OrdinalIgnoreCase) && !IsCampfireNearPlayer(5f))
            {
                Notify.Show("Precisa de fogueira!");
                return false;
            }

            double discount = CraftDiscountRate();
            if (recipe.Result.StartsWith("WEAPON_", StringComparison.OrdinalIgnoreCase))
            {
                return CraftWeapon(survival, recipe, discount);
            }
            if (recipe.Result.StartsWith("AMMO:", StringComparison.OrdinalIgnoreCase))
            {
                var cost = CraftingPolicy.DiscountedCost(recipe, discount);
                if (cost.Count == 0) return false;
                foreach (var kv in cost)
                {
                    if (survival.Inventory.Get(kv.Key) < kv.Value)
                    {
                        Notify.Show($"Falta {kv.Key} ({survival.Inventory.Get(kv.Key)}/{kv.Value})!");
                        return false;
                    }
                }
                string weaponName = LootItem.AmmoWeaponName(recipe.Result);
                var player = GamePlayer.TryGetPed();
                if (player == null || !player.Exists()) return false;
                if (!TryParseWeapon(weaponName, out var hash))
                {
                    Notify.Show("Receita invalida!");
                    return false;
                }
                int ammo = recipe.Count;
                foreach (var kv in cost)
                {
                    survival.Inventory.Consume(kv.Key, kv.Value);
                }
                try
                {
                    bool owned = Function.Call<bool>(Hash.HAS_PED_GOT_WEAPON, player, (uint)hash, false);
                    if (!owned) Function.Call(Hash.GIVE_WEAPON_TO_PED, player, (uint)hash, ammo, false, false);
                    else Function.Call(Hash.ADD_AMMO_TO_PED, player, (uint)hash, ammo);
                }
                catch (Exception ex)
                {
                    foreach (var kv in cost) survival.Inventory.Add(kv.Key, kv.Value);
                    Logger.Debug("Craft ammo failed: {0}", ex.Message);
                    return false;
                }
                Logger.Info("Crafted {0} x{1}.", recipe.Result, ammo);
                Notify.Show($"Fabricado: +{ammo} balas!");
                PlayBuildAnim();
                GrantCraftXp();
                return true;
            }

            if (survival.Inventory.Get(recipe.Result) + recipe.Count > survival.Inventory.MaxPerItem)
            {
                Notify.Show("Mochila cheia!");
                return false;
            }
            if (CraftingPolicy.ApplyCraft(survival.Inventory, recipe, CraftDiscountRate()))
            {
                Logger.Info("Crafted {0} x{1}.", recipe.Result, recipe.Count);
                Notify.Show($"Fabricado: {Loot.InventoryLabels.DisplayName(recipe.Result)}!");
                PlayBuildAnim();
                GrantCraftXp();
                return true;
            }
            foreach (var kv in recipe.Ingredients)
            {
                if (kv.Value <= 0) continue;
                int have = survival.Inventory.Get(kv.Key);
                if (have < kv.Value)
                {
                    Notify.Show($"Falta {kv.Key} ({have}/{kv.Value})!");
                    break;
                }
            }
            return false;
        }

        private void PlayBuildAnim()
        {
            try
            {
                var player = GamePlayer.TryGetPed();
                Extinction.Survival.PlayerAnims.TryPlay(player, _context.Configuration, "Build");
            }
            catch { }
        }

        private void GrantCraftXp()
        {
            try
            {
                var progression = _context.Services.Resolve<Progression.ProgressionManager>();
                if (progression != null)
                {
                    progression.AddCraftXp();
                    progression.NotifyCraft();
                }
            }
            catch { }
        }

        private bool CraftWeapon(Survival.SurvivalManager survival, Recipe recipe, double discount)
        {
            var cost = CraftingPolicy.DiscountedCost(recipe, discount);
            if (cost.Count == 0) return false;
            foreach (var kv in cost)
            {
                if (survival.Inventory.Get(kv.Key) < kv.Value)
                {
                    Notify.Show($"Falta {kv.Key} ({survival.Inventory.Get(kv.Key)}/{kv.Value})!");
                    return false;
                }
            }
            var player = GamePlayer.TryGetPed();
            if (player == null || !player.Exists()) return false;
            if (!TryParseWeapon(recipe.Result, out var hash))
            {
                Notify.Show("Receita invalida!");
                return false;
            }
            foreach (var kv in cost)
            {
                survival.Inventory.Consume(kv.Key, kv.Value);
            }
            try
            {
                bool owned = Function.Call<bool>(Hash.HAS_PED_GOT_WEAPON, player, (uint)hash, false);
                if (!owned) Function.Call(Hash.GIVE_WEAPON_TO_PED, player, (uint)hash, Math.Max(1, recipe.Count), false, false);
                else if (recipe.Count > 0) Function.Call(Hash.ADD_AMMO_TO_PED, player, (uint)hash, recipe.Count);
            }
            catch (Exception ex)
            {
                foreach (var kv in cost) survival.Inventory.Add(kv.Key, kv.Value);
                Logger.Debug("Craft weapon failed: {0}", ex.Message);
                return false;
            }
            Logger.Info("Crafted {0}.", recipe.Result);
            Notify.Show($"Fabricado: {Loot.InventoryLabels.DisplayName(recipe.Result)}!");
            PlayBuildAnim();
            GrantCraftXp();
            return true;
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
                    Notify.Show($"Falta {kv.Key}!");
                    return true;
                }
            }
            foreach (var kv in cost) survival.Inventory.Consume(kv.Key, kv.Value);
            Level++;
            SaveShelter();
            Logger.Info("Shelter upgraded to level {0}.", Level);
            Notify.Show(Level >= 4 ? "Abrigo FORTIFICADO!" : $"Abrigo nv. {Level}!");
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
                recipe.Basic = cfg.GetBool(section, "Basic", false);
                recipe.Station = cfg.GetString(section, "Station", string.Empty) ?? string.Empty;
                foreach (var key in cfg.GetKeys(section))
                {
                    if (key.Equals("Result", StringComparison.OrdinalIgnoreCase) || key.Equals("Count", StringComparison.OrdinalIgnoreCase) || key.Equals("Basic", StringComparison.OrdinalIgnoreCase)) continue;
                    int qty = cfg.GetInt(section, key, 0);
                    if (qty > 0) recipe.Ingredients[key] = qty;
                }
                if (recipe.Ingredients.Count > 0) _recipes.Add(recipe);
            }
            _recipes.Sort((a, b) => string.Compare(a.Name, b.Name, StringComparison.OrdinalIgnoreCase));
            int basic = 0;
            foreach (var r in _recipes) if (r.Basic) basic++;
            Logger.Info("Recipes loaded ({0} total, {1} basic).", _recipes.Count, basic);
        }

        private Prop TryCreateProp(string[] candidates, WorldPosition pos, float heading, bool missionFlag)
        {
            foreach (var name in candidates)
            {
                try
                {
                    var model = new Model(name);
                    if (!model.IsValid) continue;
                    model.Request(2000);
                    if (!model.IsLoaded) continue;
                    var prop = GTA.World.CreateProp(model, new Vector3(pos.X, pos.Y, pos.Z), false, false);
                    model.MarkAsNoLongerNeeded();
                    if (prop == null || !prop.Exists()) continue;
                    try
                    {
                        prop.Heading = heading;
                        if (missionFlag) Function.Call(Hash.SET_ENTITY_AS_MISSION_ENTITY, prop, true, true);
                        Function.Call(Hash.FREEZE_ENTITY_POSITION, prop, true);
                    }
                    catch { }
                    return prop;
                }
                catch { }
            }
            return null;
        }

        private static bool ModelAvailable(string[] candidates)
        {
            foreach (var name in candidates)
            {
                try
                {
                    var model = new Model(name);
                    if (!model.IsValid) continue;
                    model.Request(2000);
                    bool loaded = model.IsLoaded;
                    model.MarkAsNoLongerNeeded();
                    if (loaded) return true;
                }
                catch { }
            }
            return false;
        }

        private void SpawnTentProp()
        {
            ClearTentProp();
            _tentProp = TryCreateProp(new[] { "prop_tent_01", "prop_skid_tent_01", "prop_skid_tent_02" }, Position, 0f, true);
            if (_tentProp == null) Logger.Debug("No tent prop model available; shelter is blip-only.");
        }

        public bool StartPlacing(string buildId, Ped player, WorldPosition playerPos)
        {
            var def = Buildables.ById(buildId);
            if (def == null) return false;
            if (_pieces.Count >= MaxPieces)
            {
                Notify.Show("Limite de pecas!");
                return true;
            }
            if (!ModelAvailable(def.PropCandidates))
            {
                Notify.Show("Modelo indisponivel!");
                return true;
            }
            _placingBuildId = def.Id;
            _editingIndex = -1;
            _placingTent = false;
            _placingWorkbench = false;
            _placeAnchor = playerPos;
            _touchedHeight = false;
            SpawnGhostInFront(player, playerPos);
            Notify.Show($"{def.Label}: setas movem, Z/X gira, PgUp/PgDn altura, Enter confirma");
            return true;
        }

        public bool StartTentPlacing(Ped player, WorldPosition playerPos)
        {
            _placingBuildId = "TENT";
            _editingIndex = -1;
            _placingTent = true;
            _placingWorkbench = false;
            _placeAnchor = playerPos;
            _touchedHeight = false;
            SpawnGhostInFront(player, playerPos);
            Notify.Show("Tenda: setas movem, Z/X gira, Enter monta");
            return true;
        }

        private void SpawnGhostInFront(Ped player, WorldPosition playerPos)
        {
            var forward = player.ForwardVector;
            _ghostPos = Extinction.WorldGeometry.GroundClamp(
                playerPos.X + forward.X * 3f, playerPos.Y + forward.Y * 3f, playerPos.Z);
            _ghostRot = player.Heading;
            SpawnGhost();
        }

        public void RecenterGhost()
        {
            if (!IsPlacing) return;
            var player = GamePlayer.TryGetPed();
            if (player == null || !player.Exists()) return;
            var p = player.Position;
            SpawnGhostInFront(player, ToWorld(p));
            Notify.Show("Fantasma recentralizado");
        }

        private Prop AdoptGhost()
        {
            var prop = _ghostProp;
            _ghostProp = null;
            if (prop == null || !prop.Exists()) return null;
            try
            {
                var gp = prop.Position;
                _ghostPos = new WorldPosition(gp.X, gp.Y, gp.Z);
                _ghostRot = prop.Heading;
                Function.Call(Hash.SET_ENTITY_ALPHA, prop, 255, false);
                Function.Call(Hash.SET_ENTITY_AS_MISSION_ENTITY, prop, true, true);
                Function.Call(Hash.FREEZE_ENTITY_POSITION, prop, true);
            }
            catch { return null; }
            return prop;
        }

        private void SolidifyAdopted(Prop prop, string label)
        {
            if (prop == null || !prop.Exists()) return;
            try
            {
                Function.Call(Hash.SET_ENTITY_COLLISION, prop, true, true);
                prop.Position = new Vector3(_ghostPos.X, _ghostPos.Y, _ghostPos.Z);
                prop.Heading = _ghostRot;
                var p = prop.Position;
                Logger.Info("Solidified {0}: ghost=({1:F2},{2:F2},{3:F2}) placed=({4:F2},{5:F2},{6:F2}).",
                    label, _ghostPos.X, _ghostPos.Y, _ghostPos.Z, p.X, p.Y, p.Z);
            }
            catch (Exception ex) { Logger.Debug("Solidify failed: {0}", ex.Message); }
        }

        public void MoveGhost(float dx, float dy, float rotDelta)
        {
            if (!IsPlacing) return;
            _ghostPos = PlacementPolicy.Nudge(_ghostPos, dx, dy);
            if (rotDelta != 0f) _ghostRot = PlacementPolicy.Rotate(_ghostRot, rotDelta);
            if (_ghostProp != null && _ghostProp.Exists())
            {
                try
                {
                    _ghostProp.Position = new Vector3(_ghostPos.X, _ghostPos.Y, _ghostPos.Z);
                    _ghostProp.Heading = _ghostRot;
                }
                catch { }
            }
        }

        public void MoveGhostHeight(float dz)
        {
            if (!IsPlacing) return;
            var ground = Extinction.WorldGeometry.TryGetGround(_ghostPos.X, _ghostPos.Y, _ghostPos.Z);
            float groundZ = ground != null ? ground.Value.Z : _ghostPos.Z;
            float z = PlacementPolicy.ClampGhostZ(groundZ, _ghostPos.Z + dz);
            _ghostPos = new WorldPosition(_ghostPos.X, _ghostPos.Y, z);
            if (dz != 0f) _touchedHeight = true;
            if (_ghostProp != null && _ghostProp.Exists())
            {
                try { _ghostProp.Position = new Vector3(_ghostPos.X, _ghostPos.Y, z); } catch { }
            }
        }

        public void StartEditing(int index)
        {
            if (index < 0 || index >= _pieces.Count) return;
            var piece = _pieces[index];
            var def = Buildables.ById(piece.BuildId);
            _placingBuildId = piece.BuildId;
            _editingIndex = index;
            _ghostPos = piece.Pos;
            _ghostRot = piece.Heading;
            piece.OrigPos = piece.Pos;
            piece.OrigRot = piece.Heading;
            try
            {
                if (piece.Prop != null && piece.Prop.Exists())
                {
                    Function.Call(Hash.SET_ENTITY_VISIBLE, piece.Prop, false);
                }
            }
            catch { }
            SpawnGhost();
            Notify.Show($"{(def != null ? def.Label : piece.BuildId)}: E recolhe (50%), Enter confirma");
        }

        public bool StartWorkbenchPlacing(Ped player, WorldPosition playerPos)
        {
            _placingBuildId = "WORKBENCH";
            _editingIndex = -1;
            _placingTent = false;
            _placingWorkbench = true;
            _placeAnchor = playerPos;
            _touchedHeight = false;
            SpawnGhostInFront(player, playerPos);
            Notify.Show("Bancada: setas movem, Z/X gira, Enter monta");
            return true;
        }

        private void SpawnGhost()
        {
            ClearGhost();
            string[] candidates = _placingTent
                ? new[] { "prop_tent_01", "prop_skid_tent_01", "prop_skid_tent_02" }
                : _placingWorkbench
                ? new[] { "prop_toolchest_01", "prop_workbench_01", "prop_barrier_work01" }
                : Buildables.ById(_placingBuildId)?.PropCandidates;
            if (candidates == null) return;
            _ghostProp = TryCreateProp(candidates, _ghostPos, _ghostRot, false);
            if (_ghostProp == null) { CancelPlacing(); return; }
            try
            {
                Function.Call(Hash.SET_ENTITY_ALPHA, _ghostProp, 150, false);
                Function.Call(Hash.SET_ENTITY_COLLISION, _ghostProp, false, false);
            }
            catch { }
        }

        public void UpdateGhost(float dx, float dy, float rotDelta)
        {
            MoveGhost(dx, dy, rotDelta);
        }

        public void UpdateGhostHeight(float dz)
        {
            MoveGhostHeight(dz);
        }

        public bool NudgePlacing(System.Windows.Forms.Keys key, bool fine)
        {
            if (!IsPlacing) return false;
            float step = fine ? 0.1f : 0.5f;
            float rot = fine ? 5f : 15f;
            float hstep = fine ? 0.1f : 0.5f;
            if (key == System.Windows.Forms.Keys.Up) { UpdateGhost(0f, step, 0f); return true; }
            if (key == System.Windows.Forms.Keys.Down) { UpdateGhost(0f, -step, 0f); return true; }
            if (key == System.Windows.Forms.Keys.Left) { UpdateGhost(-step, 0f, 0f); return true; }
            if (key == System.Windows.Forms.Keys.Right) { UpdateGhost(step, 0f, 0f); return true; }
            if (key == System.Windows.Forms.Keys.Z) { UpdateGhost(0f, 0f, -rot); return true; }
            if (key == System.Windows.Forms.Keys.X) { UpdateGhost(0f, 0f, rot); return true; }
            if (key == System.Windows.Forms.Keys.PageUp) { UpdateGhostHeight(hstep); return true; }
            if (key == System.Windows.Forms.Keys.PageDown) { UpdateGhostHeight(-hstep); return true; }
            return false;
        }

        public void ConfirmPlacing()
        {
            if (!IsPlacing) return;
            if (_placingTent)
            {
                ConfirmTent();
                return;
            }
            if (_placingWorkbench)
            {
                ConfirmWorkbench();
                return;
            }
            var def = Buildables.ById(_placingBuildId);
            if (def == null) { CancelPlacing(); return; }

            if (_editingIndex >= 0)
            {
                var piece = _pieces[_editingIndex];
                piece.Pos = _ghostPos;
                piece.Heading = _ghostRot;
                if (piece.Prop != null && piece.Prop.Exists())
                {
                    try
                    {
                        var gp = _ghostProp != null && _ghostProp.Exists() ? _ghostProp.Position : new Vector3(_ghostPos.X, _ghostPos.Y, _ghostPos.Z);
                        float heading = _ghostProp != null && _ghostProp.Exists() ? _ghostProp.Heading : _ghostRot;
                        piece.Prop.Position = new Vector3(gp.X, gp.Y, gp.Z);
                        piece.Prop.Heading = heading;
                        piece.Pos = new WorldPosition(gp.X, gp.Y, gp.Z);
                        piece.Heading = heading;
                        Function.Call(Hash.SET_ENTITY_VISIBLE, piece.Prop, true);
                        Function.Call(Hash.SET_ENTITY_ALPHA, piece.Prop, 255, false);
                        ApplyCollision(piece);
                    }
                    catch { }
                }
                ClearGhost();
                _placingBuildId = null;
                _editingIndex = -2;
                SaveShelter();
                Notify.Show("Posicao ajustada!");
                return;
            }

            var anchor = HasShelter ? Position : _placeAnchor;
            if (!PlacementPolicy.IsValidSpot(_ghostPos, anchor, 150f, _pieces.Count, MaxPieces))
            {
                Notify.Show("Local invalido!");
                return;
            }
            SnapGhostToGround();
            var survival = Survival();
            if (survival == null || !survival.Inventory.Consume(_placingBuildId))
            {
                Notify.Show("Sem material!");
                CancelPlacing();
                return;
            }
            var prop = AdoptGhost();
            if (prop == null)
            {
                survival.Inventory.Add(_placingBuildId, 1);
                Notify.Show("Falha ao criar!");
                CancelPlacing();
                return;
            }
            var placed = new PlacedPiece { BuildId = def.Id, Prop = prop, Pos = _ghostPos, Heading = _ghostRot, Locked = false };
            SolidifyAdopted(prop, def.Id);
            _pieces.Add(placed);
            ClearGhost();
            _placingBuildId = null;
            SaveShelter();
            Logger.Info("Placed {0} at {1} (ghost matched).", def.Id, _ghostPos);
            Notify.Show($"{def.Label} colocada!");
        }

        private void SnapGhostToGround()
        {
            if (_touchedHeight) return;
            var ground = Extinction.WorldGeometry.TryGetGround(_ghostPos.X, _ghostPos.Y, _ghostPos.Z);
            if (ground == null) return;
            _ghostPos = ground.Value;
            if (_ghostProp != null && _ghostProp.Exists())
            {
                try { _ghostProp.Position = new Vector3(_ghostPos.X, _ghostPos.Y, _ghostPos.Z); } catch { }
            }
        }

        private void ConfirmTent()
        {
            SnapGhostToGround();
            var survival = Survival();
            if (survival == null || !survival.Inventory.Consume("Tent"))
            {
                Notify.Show("Sem tenda!");
                CancelPlacing();
                return;
            }
            var prop = AdoptGhost();
            if (prop == null)
            {
                survival.Inventory.Add("Tent", 1);
                Notify.Show("Falha ao criar!");
                CancelPlacing();
                return;
            }
            ClearTentProp();
            _tentProp = prop;
            SolidifyAdopted(prop, "tent");
            Position = _ghostPos;
            Level = 1;
            HasShelter = true;
            _placingBuildId = null;
            _placingTent = false;
            SpawnBlip();
            SaveShelter();
            Logger.Info("Shelter placed at {0}.", Position);
            Notify.Show("Abrigo montado! E para gerenciar");
        }

        private void ConfirmWorkbench()
        {
            SnapGhostToGround();
            var survival = Survival();
            if (survival == null || !survival.Inventory.Consume("Workbench"))
            {
                Notify.Show("Sem bancada!");
                CancelPlacing();
                return;
            }
            ClearWorkbenchProp();
            var prop = AdoptGhost();
            if (prop == null)
            {
                survival.Inventory.Add("Workbench", 1);
                Notify.Show("Falha ao criar!");
                CancelPlacing();
                return;
            }
            _workbenchProp = prop;
            SolidifyAdopted(prop, "workbench");
            _workbenchPos = _ghostPos;
            _hasWorkbench = true;
            ClearGhost();
            _placingBuildId = null;
            _placingWorkbench = false;
            SaveShelter();
            Logger.Info("Workbench placed at {0}.", _ghostPos);
            Notify.Show("Bancada montada! E para usar");
        }

        public void CancelPlacing()
        {
            if (!IsPlacing) return;
            _placingTent = false;
            _placingWorkbench = false;
            if (_editingIndex >= 0 && _editingIndex < _pieces.Count)
            {
                var piece = _pieces[_editingIndex];
                piece.Pos = piece.OrigPos;
                piece.Heading = piece.OrigRot;
                try
                {
                    if (piece.Prop != null && piece.Prop.Exists())
                    {
                        Function.Call(Hash.SET_ENTITY_VISIBLE, piece.Prop, true);
                    }
                }
                catch { }
            }
            ClearGhost();
            _placingBuildId = null;
            _placingTent = false;
            _placingWorkbench = false;
            _editingIndex = -2;
            Notify.Show("Cancelado");
        }

        public void PickupPlacing()
        {
            if (!IsPlacing) return;
            if (_editingIndex >= 0 && _editingIndex < _pieces.Count)
            {
                var piece = _pieces[_editingIndex];
                var refund = PickupRefundFor(piece.BuildId);
                var survival = Survival();
                if (survival != null)
                {
                    foreach (var kv in refund)
                    {
                        int room = survival.Inventory.MaxPerItem - survival.Inventory.Get(kv.Key);
                        if (room > 0) survival.Inventory.Add(kv.Key, Math.Min(room, kv.Value));
                    }
                }
                try { if (piece.Prop != null && piece.Prop.Exists()) piece.Prop.Delete(); } catch { }
                _pieces.RemoveAt(_editingIndex);
                SaveShelter();
                Notify.Show("Recolhido (50%)!");
            }
            ClearGhost();
            _placingBuildId = null;
            _placingTent = false;
            _placingWorkbench = false;
            _editingIndex = -2;
        }

        private Dictionary<string, int> PickupRefundFor(string buildId)
        {
            foreach (var recipe in _recipes)
            {
                if (recipe.Result.Equals(buildId, StringComparison.OrdinalIgnoreCase))
                {
                    return PlacementPolicy.PickupRefund(new Dictionary<string, int>(recipe.Ingredients, StringComparer.OrdinalIgnoreCase));
                }
            }
            return new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase) { { "Scrap", 1 } };
        }

        private void ApplyCollision(PlacedPiece piece)
        {
            if (piece.Prop == null || !piece.Prop.Exists()) return;
            var def = Buildables.ById(piece.BuildId);
            bool locked = def == null || !def.IsDoor || piece.Locked;
            try { Function.Call(Hash.SET_ENTITY_COLLISION, piece.Prop, locked, true); } catch { }
        }

        private void ClearGhost()
        {
            try { if (_ghostProp != null && _ghostProp.Exists()) _ghostProp.Delete(); } catch { }
            _ghostProp = null;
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

        private bool PickupWorkbench()
        {
            if (!_hasWorkbench) return false;
            var survival = Survival();
            if (survival == null) return false;
            if (survival.Inventory.Get("Workbench") >= survival.Inventory.MaxPerItem)
            {
                Notify.Show("Mochila cheia!");
                return true;
            }
            survival.Inventory.Add("Workbench", 1);
            ClearWorkbenchProp();
            _hasWorkbench = false;
            SaveShelter();
            Notify.Show("Bancada recolhida");
            return true;
        }

        private void ClearWorkbenchProp()
        {
            try { if (_workbenchProp != null && _workbenchProp.Exists()) _workbenchProp.Delete(); } catch { }
            _workbenchProp = null;
        }

        private void ClearWorldObjects()
        {
            ClearTentProp();
            ClearWorkbenchProp();
            ClearGhost();
            foreach (var piece in _pieces)
            {
                try { if (piece.Prop != null && piece.Prop.Exists()) piece.Prop.Delete(); } catch { }
                piece.Prop = null;
            }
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
                sb.AppendLine("HasWorkbench=" + (_hasWorkbench ? "true" : "false"));
                sb.AppendLine("WorkbenchPos=" + _workbenchPos.X.ToString(System.Globalization.CultureInfo.InvariantCulture) + "," + _workbenchPos.Y.ToString(System.Globalization.CultureInfo.InvariantCulture) + "," + _workbenchPos.Z.ToString(System.Globalization.CultureInfo.InvariantCulture));
                sb.AppendLine("[Storage]");
                foreach (var kv in _storage)
                {
                    if (kv.Value > 0) sb.AppendLine(kv.Key + "=" + kv.Value);
                }
                for (int i = 0; i < _pieces.Count; i++)
                {
                    var piece = _pieces[i];
                    sb.AppendLine("[Buildable." + i + "]");
                    sb.AppendLine("Id=" + piece.BuildId);
                    sb.AppendLine("Heading=" + piece.Heading.ToString(System.Globalization.CultureInfo.InvariantCulture));
                    sb.AppendLine("Locked=" + (piece.Locked ? "true" : "false"));
                    sb.AppendLine("Pos=" + piece.Pos.X.ToString(System.Globalization.CultureInfo.InvariantCulture) + "," + piece.Pos.Y.ToString(System.Globalization.CultureInfo.InvariantCulture) + "," + piece.Pos.Z.ToString(System.Globalization.CultureInfo.InvariantCulture));
                }
                Core.SaveFiles.WriteAtomic(_savePath, sb.ToString());
            }
            catch (Exception ex) { Logger.Debug("Shelter save failed: {0}", ex.Message); }
        }

        private void LoadShelter()
        {
            if (string.IsNullOrEmpty(_savePath)) return;
            string text = null;
            if (Core.SaveFiles.TryReadText(_savePath, out var main)
                && Core.SaveFiles.IsSupportedVersion(main)) text = main;
            else if (Core.SaveFiles.TryReadBackupText(_savePath, out var backup)
                && Core.SaveFiles.IsSupportedVersion(backup))
            {
                text = backup;
                Logger.Warning("Shelter save corrupt; loaded backup.");
            }
            else if (main != null || backup != null)
            {
                Logger.Warning("Shelter save corrupt and no backup; starting fresh.");
            }
            if (text == null) return;
            string[] lines = Core.SaveMigration.Migrate(text).Split(new[] { '\r', '\n' }, System.StringSplitOptions.RemoveEmptyEntries);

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
                    if (int.TryParse(kv.Value, out var count) && count > 0) _storage[kv.Key] = Math.Min(StorageCapPerItem, count);
                }
            }
            foreach (var entry in values)
            {
                if (!entry.Key.StartsWith("Buildable.", StringComparison.OrdinalIgnoreCase)) continue;
                var sec = entry.Value;
                if (!sec.TryGetValue("Id", out var id) || Buildables.ById(id) == null) continue;
                if (!sec.TryGetValue("Pos", out var posRaw) || !Zones.ZonePolicy.TryParseCenter(posRaw, out var pos)) continue;
                float heading = 0f;
                if (sec.TryGetValue("Heading", out var hRaw)) float.TryParse(hRaw, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out heading);
                bool locked = true;
                if (sec.TryGetValue("Locked", out var lRaw)) bool.TryParse(lRaw, out locked);
                var def = Buildables.ById(id);
                var prop = TryCreateProp(def.PropCandidates, pos, heading, true);
                if (prop == null) continue;
                var piece = new PlacedPiece { BuildId = def.Id, Prop = prop, Pos = pos, Heading = heading, Locked = locked };
                _pieces.Add(piece);
                ApplyCollision(piece);
            }
            if (values.TryGetValue("Shelter", out var shelterSec)
                && shelterSec.TryGetValue("HasWorkbench", out var hasBench) && bool.TryParse(hasBench, out var hb) && hb
                && shelterSec.TryGetValue("WorkbenchPos", out var benchPos) && Zones.ZonePolicy.TryParseCenter(benchPos, out var bp))
            {
                var prop = TryCreateProp(new[] { "prop_toolchest_01", "prop_workbench_01", "prop_barrier_work01" }, bp, 0f, true);
                if (prop != null)
                {
                    _workbenchProp = prop;
                    _workbenchPos = bp;
                    _hasWorkbench = true;
                }
            }
            if (HasShelter) Logger.Info("Shelter restored (level {0}, {1} stored).", Level, _storage.Count);
        }

        private static bool TryParseWeapon(string name, out WeaponHash hash)
        {
            if (Enum.TryParse<WeaponHash>(Core.WeaponNames.Normalize(name), true, out hash)) return true;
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

        private long _lastDriftMs;

        public void Tick()
        {
            long nowMs = System.Environment.TickCount;
            if (Core.GameClock.ElapsedMs(nowMs, _lastDriftMs) < 5000) return;
            _lastDriftMs = nowMs;
            try
            {
                if (_tentProp != null && _tentProp.Exists() && HasShelter)
                {
                    Recheck(_tentProp, Position, "tent");
                }
                if (_hasWorkbench && _workbenchProp != null && _workbenchProp.Exists())
                {
                    Recheck(_workbenchProp, _workbenchPos, "workbench");
                }
                foreach (var piece in _pieces)
                {
                    if (piece.Prop != null && piece.Prop.Exists())
                    {
                        Recheck(piece.Prop, piece.Pos, piece.BuildId);
                    }
                }
            }
            catch { }
        }

        private void Recheck(Prop prop, WorldPosition saved, string label)
        {
            try
            {
                var p = prop.Position;
                double dx = p.X - saved.X;
                double dy = p.Y - saved.Y;
                double dz = p.Z - saved.Z;
                if (dx * dx + dy * dy + dz * dz > 0.25)
                {
                    prop.Position = new Vector3(saved.X, saved.Y, saved.Z);
                    Logger.Info("Drift corrected for {0}.", label);
                }
            }
            catch { }
        }

        public void Shutdown()
        {
            try { SaveShelter(); } catch { }
            try { ClearWorldObjects(); } catch { }
            Logger.Debug("Shelter system shut down.");
        }
    }
}
