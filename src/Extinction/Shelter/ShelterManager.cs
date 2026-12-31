using System;
using System.Collections.Generic;
using System.Drawing;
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
        private MenuTheme _theme = MenuTheme.Default();
        private readonly Dictionary<string, int> _storage = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        private readonly List<Recipe> _recipes = new List<Recipe>();
        private SurvivalManager _survivalManager;

        private sealed class OutpostEntry
        {
            public WorldPosition Pos;
            public Prop Prop;
            public Blip Blip;
            public readonly Dictionary<string, int> Storage = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        }

        private sealed class ForeignBaseVisual
        {
            public string OwnerKey;
            public WorldPosition TentPos;
            public Prop TentProp;
            public Blip TentBlip;
            public bool HasWorkbench;
            public WorldPosition WorkbenchPos;
            public Prop WorkbenchProp;
            public readonly List<WorldPosition> OutpostPositions = new List<WorldPosition>();
            public readonly List<Prop> OutpostProps = new List<Prop>();
            public readonly List<Blip> OutpostBlips = new List<Blip>();
        }

        private string _baseSavePath;
        private string _savePath;
        private string _activeCharacterKey = Core.CharacterProfilePolicy.DefaultKey;
        private bool _profileLoaded;
        private Prop _tentProp;
        private long _lastMaintenanceMs;
        private int _maintenanceScrap = 10;
        private int _maintenanceMetal = 5;
        private int _maintenancePlank = 5;
        private int _maintenanceCloth = 5;
        private long _maintenanceIntervalMs = 86400000;
        private Blip _shelterBlip;
        private Prop _workbenchProp;
        private bool _hasWorkbench;
        private WorldPosition _workbenchPos;

        private readonly List<PlacedPiece> _pieces = new List<PlacedPiece>();
        private readonly List<OutpostEntry> _outposts = new List<OutpostEntry>();
        private readonly List<ForeignBaseVisual> _foreignBases = new List<ForeignBaseVisual>();
        private readonly List<PlacedPiece> _foreignPieces = new List<PlacedPiece>();
        private int _activeOutpostIndex = -1;
        private string _placingBuildId;
        private bool _placingTent;
        private bool _placingOutpost;
        private bool _placingWorkbench;
        private bool _touchedHeight;
        private WorldPosition _placeAnchor;
        private int _editingIndex = -2;

        /// <summary>When false (default), pressing E/Shift+E near placed pieces will not open edit/removal mode.</summary>
        public bool BuildEditMode { get; private set; }

        public void SetBuildEditMode(bool enabled)
        {
            BuildEditMode = enabled;
            if (!enabled && IsPlacing && _editingIndex >= 0)
            {
                CancelPlacing();
            }
        }
        private WorldPosition _ghostPos;
        private float _ghostRot;
        private Prop _ghostProp;
        private bool _pieceFrame;

        public bool IsPlacing => !string.IsNullOrEmpty(_placingBuildId);

        public int PlacedCount => _pieces.Count;

        public int MaxPieces => int.MaxValue;

        public bool HasShelter { get; private set; }

        public WorldPosition Position { get; private set; }

        public int Level { get; private set; } = 1;

        public int MaxLevel => 4;

        public bool IsFortified => Level >= 4;

        public int OutpostCount => _outposts.Count;

        public int MaxOutposts => ShelterOutpostPolicy.MaxOutpostsForLevel(Level);

        public float OutpostSafezoneRadius => ShelterOutpostPolicy.OutpostRadius(_protectionRadius);

        public IReadOnlyDictionary<string, int> Storage => ActiveStorage;

        public bool IsAtOutpost => _activeOutpostIndex >= 0 && _activeOutpostIndex < _outposts.Count;

        public int ActiveOutpostNumber => IsAtOutpost ? _activeOutpostIndex + 1 : 0;

        public int ActiveStorageMaxSlots => IsAtOutpost ? ShelterOutpostPolicy.OutpostStorageMaxSlots : 0;

        private Dictionary<string, int> ActiveStorage =>
            IsAtOutpost ? _outposts[_activeOutpostIndex].Storage : _storage;

        public int StorageVersion { get; private set; }

        public IReadOnlyList<Recipe> Recipes => _recipes;

        public int StorageCapPerItem => IsAtOutpost
            ? ShelterOutpostPolicy.OutpostStorageItemCap
            : 25 * Math.Max(1, Level);

        private int StorageCapForItem(string id)
        {
            return IsAtOutpost
                ? ShelterOutpostPolicy.OutpostSlotCapForItem(id)
                : StorageCapPerItem;
        }

        public void SetMainChestContext()
        {
            if (_activeOutpostIndex != -1)
            {
                _activeOutpostIndex = -1;
                StorageVersion++;
            }
        }

        public void SetOutpostContext(int outpostIndex)
        {
            int next = (outpostIndex >= 0 && outpostIndex < _outposts.Count) ? outpostIndex : -1;
            if (_activeOutpostIndex != next)
            {
                _activeOutpostIndex = next;
                StorageVersion++;
            }
        }

        private float _protectionRadius = Zones.SafeZonePolicy.DefaultTentRadius;
        private float _sleepEnemyRadius = 50f;
        private int _sleepHours = 8;
        private bool _sleepWarnBlip = true;
        private readonly Dictionary<int, Blip> _sleepWarnBlips = new Dictionary<int, Blip>();

        public float ProtectionRadius => _protectionRadius;

        private List<WorldPosition> GetOutpostPositions()
        {
            var list = new List<WorldPosition>(_outposts.Count);
            for (int i = 0; i < _outposts.Count; i++) list.Add(_outposts[i].Pos);
            return list;
        }

        public bool IsInTentSafezone(WorldPosition pos)
        {
            return ShelterOutpostPolicy.IsInsideAnySafezone(
                pos,
                HasShelter,
                Position,
                _protectionRadius,
                GetOutpostPositions(),
                OutpostSafezoneRadius);
        }

        public bool IsNearAnyOutpost(WorldPosition pos, float maxDist = 5f)
        {
            return ShelterOutpostPolicy.FindNearestOutpostIndex(pos, GetOutpostPositions(), maxDist) >= 0;
        }

        public bool IsProtected(WorldPosition pos)
        {
            return IsInTentSafezone(pos);
        }

        public ShelterManager(GameContext context) { _context = context; }

        public TickFrequency TickFrequency => TickFrequency.EveryFrame;

        private Logger Logger => _context.Logger;

        public void Initialize()
        {
            LoadRecipes();
            var cfg = _context.Configuration;
            _theme = MenuTheme.FromConfig(cfg);
            _protectionRadius = Zones.SafeZonePolicy.ClampTentRadius(cfg.GetDouble("SafeArea", "TentRadius", Zones.SafeZonePolicy.DefaultTentRadius));
            _sleepEnemyRadius = Math.Max(10f, (float)cfg.GetDouble("Shelter", "SleepEnemyRadius", 50.0));
            _sleepHours = Math.Max(1, Math.Min(12, cfg.GetInt("Shelter", "SleepHours", 8)));
            _sleepWarnBlip = cfg.GetBool("Shelter", "SleepWarnBlip", true);
            _maintenanceScrap = Math.Max(0, cfg.GetInt("ShelterMaintenance", "MaintenanceScrap", 10));
            _maintenanceMetal = Math.Max(0, cfg.GetInt("ShelterMaintenance", "MaintenanceMetal", 5));
            _maintenancePlank = Math.Max(0, cfg.GetInt("ShelterMaintenance", "MaintenancePlank", 5));
            _maintenanceCloth = Math.Max(0, cfg.GetInt("ShelterMaintenance", "MaintenanceCloth", 5));
            _maintenanceIntervalMs = Math.Max(60000, cfg.GetInt("ShelterMaintenance", "MaintenanceIntervalMs", 86400000));
            var configPath = cfg.FilePath;
            _baseSavePath = !string.IsNullOrEmpty(configPath) ? System.IO.Path.Combine(System.IO.Path.GetDirectoryName(configPath), "extinction_shelter.ini") : null;
            _savePath = _baseSavePath;
            var initialPlayer = GamePlayer.TryGetPed();
            if (initialPlayer != null && initialPlayer.Exists() && !GamePlayer.IsSwitchInProgress())
            {
                EnsureCharacterProfile(initialPlayer);
            }
            Logger.Info("Shelter system initialized (char={0}, hasShelter={1}, outposts={2}, recipes={3}).",
                _activeCharacterKey, HasShelter, _outposts.Count, _recipes.Count);
        }

        private void EnsureCharacterProfile(Ped player)
        {
            var kind = GamePlayer.DetectPedKind(player);
            if (kind == PlayerPedKind.Other && _profileLoaded) return;
            string key = Core.CharacterProfilePolicy.KeyFor(kind);
            if (_profileLoaded && key == _activeCharacterKey) return;

            if (_profileLoaded)
            {
                SaveShelter();
                if (IsPlacing) CancelPlacing();
                try
                {
                    var hud = _context.Services.Resolve<ShelterHud>();
                    if (hud != null && hud.IsOpen) hud.Close();
                }
                catch { }
            }

            ResetProfileState();
            _activeCharacterKey = key;
            _savePath = Core.CharacterProfilePolicy.ResolveSavePath(_baseSavePath, key);

            if (!string.IsNullOrEmpty(_baseSavePath) && !string.IsNullOrEmpty(_savePath))
            {
                bool targetExists = System.IO.File.Exists(_savePath) || System.IO.File.Exists(_savePath + ".bak");
                bool legacyExists = System.IO.File.Exists(_baseSavePath) || System.IO.File.Exists(_baseSavePath + ".bak");
                bool anyNamedExists = Core.CharacterProfilePolicy.AnyNamedProfileExists(_baseSavePath, System.IO.File.Exists);
                if (Core.CharacterProfilePolicy.ShouldFallbackToLegacy(targetExists, legacyExists, anyNamedExists))
                {
                    string prevPath = _savePath;
                    _savePath = _baseSavePath;
                    LoadShelter();
                    _savePath = prevPath;
                    SaveShelter();
                    Logger.Info("Migrated legacy shelter save to character profile {0}.", key);
                }
                else
                {
                    LoadShelter();
                }
            }

            _profileLoaded = true;
            LoadForeignShelters();
            Logger.Info("Shelter profile active: {0} (hasShelter={1}, level={2}, outposts={3}, otherBases={4}).",
                Core.CharacterProfilePolicy.DisplayName(key), HasShelter, Level, _outposts.Count, _foreignBases.Count);
        }

        private void ResetProfileState()
        {
            ClearWorldObjects();
            _pieces.Clear();
            _outposts.Clear();
            _storage.Clear();
            _activeOutpostIndex = -1;
            StorageVersion++;
            HasShelter = false;
            Position = default;
            Level = 1;
            _hasWorkbench = false;
            _workbenchPos = default;
            _placingBuildId = null;
            _placingTent = false;
            _placingOutpost = false;
            _placingWorkbench = false;
            _editingIndex = -2;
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
                    if (!BuildEditMode)
                    {
                        Notify.Show("Modo edicao OFF (ative no F10).");
                        return true;
                    }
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
                        bool isGateSystem = def.Id.Equals("BUILD_IRONGATE", StringComparison.OrdinalIgnoreCase)
                            || def.Id.Equals("BUILD_FENCEGATE", StringComparison.OrdinalIgnoreCase);
                        if (isGateSystem)
                        {
                            ApplyGateFreeze(piece.Prop, true);
                            ApplyGateState(piece, def);
                        }
                        else if (def.SlideMeters > 0f) ApplyGateState(piece, def);
                        else ApplyCollision(piece);
                        SaveShelter();
                        Notify.Show(piece.Locked ? "Trancada!" : "Destrancada!");
                        return true;
                    }
                    if (def != null && def.IsContainer && !shift)
                    {
                        ShelterHud chest = null;
                        try { chest = _context.Services.Resolve<ShelterHud>(); } catch { }
                        if (chest == null) return false;
                        int nearOp = ShelterOutpostPolicy.FindNearestOutpostIndex(playerPos, GetOutpostPositions(), OutpostSafezoneRadius);
                        if (nearOp >= 0 && playerPos.DistanceTo(Position) > _protectionRadius) SetOutpostContext(nearOp);
                        else SetMainChestContext();
                        chest.OpenChest();
                        return true;
                    }
                    if (!BuildEditMode)
                    {
                        if (shift) Notify.Show("Modo edicao OFF (ative no F10).");
                        return shift;
                    }
                    StartEditing(pieceIndex);
                    return true;
                }

                if (playerPos.DistanceTo(Position) < 5f)
                {
                    ShelterHud panel = null;
                    try { panel = _context.Services.Resolve<ShelterHud>(); } catch { }
                    if (panel == null) return false;
                    SetMainChestContext();
                    panel.Open();
                    return true;
                }

                int outpostIndex = ShelterOutpostPolicy.FindNearestOutpostIndex(playerPos, GetOutpostPositions(), 5f);
                if (outpostIndex >= 0)
                {
                    if (shift && !inVehicle) return PickupOutpost(outpostIndex);
                    ShelterHud panel = null;
                    try { panel = _context.Services.Resolve<ShelterHud>(); } catch { }
                    if (panel == null) return false;
                    SetOutpostContext(outpostIndex);
                    panel.Open();
                    return true;
                }
            }

            if (!inVehicle && !shift)
            {
                int foreignIdx = NearestForeignPiece(playerPos, 3f);
                if (foreignIdx >= 0)
                {
                    var piece = _foreignPieces[foreignIdx];
                    var def = Buildables.ById(piece.BuildId);
                    if (def != null && def.IsDoor)
                    {
                        piece.Locked = !piece.Locked;
                        bool isGateSystem = def.Id.Equals("BUILD_IRONGATE", StringComparison.OrdinalIgnoreCase)
                            || def.Id.Equals("BUILD_FENCEGATE", StringComparison.OrdinalIgnoreCase);
                        if (isGateSystem)
                        {
                            ApplyGateFreeze(piece.Prop, true);
                            ApplyGateState(piece, def);
                        }
                        else if (def.SlideMeters > 0f) ApplyGateState(piece, def);
                        else ApplyCollision(piece);
                        Notify.Show(piece.Locked ? "Trancada!" : "Destrancada!");
                        return true;
                    }
                }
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

        private int NearestForeignPiece(WorldPosition pos, float maxDist)
        {
            int best = -1;
            float bestDist = maxDist;
            for (int i = 0; i < _foreignPieces.Count; i++)
            {
                float d = pos.DistanceTo(_foreignPieces[i].Pos);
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
            foreach (var piece in _foreignPieces)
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
            foreach (var piece in _foreignPieces)
            {
                if (pos.DistanceTo(piece.Pos) < radius) return true;
            }
            return false;
        }

        public bool PickupTent()
        {
            if (!HasShelter) return false;
            if (_outposts.Count > 0)
            {
                Notify.Show("Recolha os postos avancados primeiro!");
                return true;
            }
            if (_storage.Count > 0)
            {
                Notify.Show("Esvazie o bau primeiro!");
                return true;
            }
            if (_pieces.Count > 0 || _hasWorkbench)
            {
                Notify.Show("Desmonte as construcoes primeiro!");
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
            ClearOwnedWorldObjects();
            SetMainChestContext();
            HasShelter = false;
            Level = 1;
            SaveShelter();
            Notify.Show("Tenda recolhida");
            return true;
        }

        public bool PickupOutpost(int index)
        {
            if (index < 0 || index >= _outposts.Count) return false;
            var op = _outposts[index];
            if (op.Storage.Count > 0)
            {
                Notify.Show("Esvazie o bau do posto primeiro!");
                return true;
            }
            var survival = Survival();
            if (survival == null) return false;
            if (survival.Inventory.Get("Tent") >= survival.Inventory.MaxPerItem)
            {
                Notify.Show("Mochila cheia!");
                return true;
            }
            try { if (op.Prop != null && op.Prop.Exists()) op.Prop.Delete(); } catch { }
            try { if (op.Blip != null) op.Blip.Delete(); } catch { }
            _outposts.RemoveAt(index);
            if (_activeOutpostIndex == index) _activeOutpostIndex = -1;
            else if (_activeOutpostIndex > index) _activeOutpostIndex--;
            StorageVersion++;
            survival.Inventory.Add("Tent", 1);
            SaveShelter();
            Logger.Info("Outpost {0} picked up at {1}.", index, op.Pos);
            Notify.Show("Posto avancado recolhido");
            return true;
        }

        public bool PickupCurrentShelter()
        {
            if (!HasShelter) return false;
            var player = GamePlayer.TryGetPed();
            if (player != null && player.Exists())
            {
                int outpostIndex = ShelterOutpostPolicy.FindNearestOutpostIndex(ToWorld(player.Position), GetOutpostPositions(), 5f);
                if (outpostIndex >= 0) return PickupOutpost(outpostIndex);
            }
            return PickupTent();
        }

        public void Sleep()
        {
            var player = GamePlayer.TryGetPed();
            var survival = Survival();
            if (player == null || !player.Exists() || player.IsDead || survival == null) return;
            try { if (player.IsInVehicle()) { Notify.Show("Saia do veiculo!"); return; } } catch { return; }
            if (!HasShelter || !IsInTentSafezone(ToWorld(player.Position))) return;
            try
            {
                int foes = 0;
                try
                {
                    var zombies = _context.Services.Resolve<Zombies.ZombieManager>();
                    if (zombies != null) foes = zombies.HostilesNear(ToWorld(player.Position), _sleepEnemyRadius);
                }
                catch { }
                try
                {
                    var survivors = _context.Services.Resolve<Survivors.SurvivorManager>();
                    if (survivors != null) foes += survivors.HostilesNear(ToWorld(player.Position), _sleepEnemyRadius);
                }
                catch { }
                if (foes > 0)
                {
                    Notify.Show($"Inimigos proximos ({foes})! Limpe a area.");
                    Logger.Info("Sleep refused: {0} hostiles near.", foes);
                    if (SleepBlipPolicy.ShouldWarnBlip(_sleepWarnBlip, foes))
                    {
                        try { ShowSleepWarnBlips(player); } catch { }
                    }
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
            try { ClearSleepWarnBlips(); } catch { }
            Logger.Info("Slept at shelter (+{0}h).", _sleepHours);
            Notify.Show($"Descansado! +{_sleepHours}h, HP e vitais cheios");
        }

        /// <summary>
        /// Tags every zombie and hostile survivor inside SleepEnemyRadius
        /// with a persistent red blip (no cap). Blips survive until pruned
        /// (area cleared) or sleep succeeds.
        /// </summary>
        private void ShowSleepWarnBlips(Ped player)
        {
            Zombies.ZombieManager zombies = null;
            try { zombies = _context.Services.Resolve<Zombies.ZombieManager>(); } catch { }
            Survivors.SurvivorManager survivors = null;
            try { survivors = _context.Services.Resolve<Survivors.SurvivorManager>(); } catch { }
            if (zombies == null && survivors == null) return;
            Ped[] peds = null;
            try { peds = GTA.World.GetNearbyPeds(player.Position, _sleepEnemyRadius); } catch { }
            if (peds == null) return;
            int tagged = 0;
            foreach (var ped in peds)
            {
                try
                {
                    if (ped == null || !ped.Exists() || ped.IsDead) continue;
                    bool foe = zombies != null && zombies.IsPedConverted(ped);
                    bool bandit = !foe && survivors != null && survivors.IsHostile(ped.Handle);
                    if (!foe && !bandit) continue;
                    int handle = ped.Handle;
                    if (_sleepWarnBlips.ContainsKey(handle)) continue;
                    var blip = Function.Call<Blip>(Hash.ADD_BLIP_FOR_ENTITY, handle);
                    if (blip == null) continue;
                    blip.Sprite = BlipSprite.Standard;
                    blip.Color = BlipColor.Red;
                    blip.Name = foe ? "Zumbi" : "Hostil";
                    _sleepWarnBlips[handle] = blip;
                    tagged++;
                }
                catch { }
            }
            if (tagged > 0) Logger.Info("Sleep warn: {0} threat blips shown.", tagged);
        }

        private void PruneSleepWarnBlips()
        {
            if (_sleepWarnBlips.Count == 0) return;
            var player = GamePlayer.TryGetPed();
            if (player == null || !player.Exists())
            {
                ClearSleepWarnBlips();
                return;
            }
            HashSet<int> alive = null;
            try
            {
                Zombies.ZombieManager zombies = null;
                try { zombies = _context.Services.Resolve<Zombies.ZombieManager>(); } catch { }
                Survivors.SurvivorManager survivors = null;
                try { survivors = _context.Services.Resolve<Survivors.SurvivorManager>(); } catch { }
                if (zombies == null && survivors == null) return;
                var peds = GTA.World.GetNearbyPeds(player.Position, _sleepEnemyRadius);
                if (peds == null) return;
                alive = new HashSet<int>();
                foreach (var ped in peds)
                {
                    try
                    {
                        if (ped == null || !ped.Exists() || ped.IsDead) continue;
                        if (zombies != null && zombies.IsPedConverted(ped)) alive.Add(ped.Handle);
                        else if (survivors != null && survivors.IsHostile(ped.Handle)) alive.Add(ped.Handle);
                    }
                    catch { }
                }
            }
            catch { return; }
            var gone = new List<int>();
            foreach (var kv in _sleepWarnBlips)
            {
                if (!alive.Contains(kv.Key)) gone.Add(kv.Key);
            }
            foreach (int handle in gone)
            {
                try
                {
                    if (_sleepWarnBlips.TryGetValue(handle, out var blip) && blip != null)
                    {
                        try { blip.Delete(); } catch { }
                    }
                }
                catch { }
                _sleepWarnBlips.Remove(handle);
            }
        }

        private void ClearSleepWarnBlips()
        {
            foreach (var kv in _sleepWarnBlips)
            {
                try { kv.Value?.Delete(); } catch { }
            }
            _sleepWarnBlips.Clear();
        }

        public bool Deposit(string id, int qty = int.MaxValue)
        {
            var survival = Survival();
            if (survival == null || string.IsNullOrEmpty(id)) return false;
            if (id.StartsWith("WEAPON_", StringComparison.OrdinalIgnoreCase)) return DepositWeapon(id);
            var targetStorage = ActiveStorage;
            if (IsAtOutpost && !ShelterOutpostPolicy.CanAcceptOutpostSlot(targetStorage, id))
            {
                Notify.Show($"Bau do posto cheio ({ShelterOutpostPolicy.OutpostStorageMaxSlots} slots)!");
                return false;
            }
            int have = survival.Inventory.Get(id);
            if (have <= 0) return false;
            int want = qty <= 0 ? have : Math.Min(have, qty);
            int stored = targetStorage.TryGetValue(id, out var s) ? s : 0;
            int space = StorageCapForItem(id) - stored;
            if (space <= 0) { Notify.Show("Bau cheio!"); return false; }
            int move = Math.Min(want, space);
            if (!survival.Inventory.Consume(id, move)) return false;
            targetStorage[id] = stored + move;
            StorageVersion++;
            SaveShelter();
            return true;
        }

        public bool Withdraw(string id, int qty = int.MaxValue)
        {
            var survival = Survival();
            if (survival == null || string.IsNullOrEmpty(id)) return false;
            if (id.StartsWith("WEAPON_", StringComparison.OrdinalIgnoreCase)) return WithdrawWeapon(id, qty);
            var targetStorage = ActiveStorage;
            if (!targetStorage.TryGetValue(id, out var stored) || stored <= 0) return false;
            if (survival.Inventory.Get(id) >= survival.Inventory.MaxPerItem)
            {
                Notify.Show("Mochila cheia!");
                return false;
            }
            int want = qty <= 0 ? stored : Math.Min(stored, qty);
            int move = Math.Min(want, survival.Inventory.MaxPerItem - survival.Inventory.Get(id));
            if (move <= 0) return false;
            targetStorage[id] = stored - move;
            if (targetStorage[id] <= 0) targetStorage.Remove(id);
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
            var targetStorage = ActiveStorage;
            if (IsAtOutpost && !ShelterOutpostPolicy.CanAcceptOutpostSlot(targetStorage, id))
            {
                Notify.Show($"Bau do posto cheio ({ShelterOutpostPolicy.OutpostStorageMaxSlots} slots)!");
                return false;
            }
            int stored = targetStorage.TryGetValue(id, out var s) ? s : 0;
            int space = StorageCapForItem(id) - stored;
            if (space <= 0) { Notify.Show("Bau cheio!"); return false; }

            var survival = Survival();
            if (survival != null)
            {
                for (int i = 0; i < survival.EquipmentSlots.Count; i++)
                {
                    if (!string.Equals(survival.EquipmentSlots[i].ItemId, id, StringComparison.OrdinalIgnoreCase))
                        continue;

                    string ammoId = "AMMO:" + id;
                    int pedAmmo;
                    try { pedAmmo = Math.Max(0, Function.Call<int>(Hash.GET_AMMO_IN_PED_WEAPON, player, (uint)hash)); }
                    catch (Exception ex) { Logger.Warning("Could not read equipped weapon ammo {0}: {1}", id, ex.Message); return false; }
                    long totalAmmo = (long)pedAmmo + survival.Inventory.Get(ammoId);
                    if (totalAmmo > space)
                    {
                        Notify.Show("Libere espaco no bau antes de guardar a arma.");
                        return false;
                    }
                    if (!survival.TryDetachEquippedWeapon(id, out int detachedAmmo)) return false;
                    targetStorage[id] = stored + detachedAmmo;
                    StorageVersion++;
                    SaveShelter();
                    Logger.Info("Equipped weapon stored: {0} ({1} ammo).", id, detachedAmmo);
                    Notify.Show("Arma guardada!");
                    return true;
                }

                if (survival.Inventory.Get(id) > 0)
                {
                    string ammoId = "AMMO:" + id;
                    int storedAmmo = survival.Inventory.Get(ammoId);
                    bool owned;
                    int pedAmmo = 0;
                    try
                    {
                        owned = Function.Call<bool>(Hash.HAS_PED_GOT_WEAPON, player, (uint)hash, false);
                        if (owned) pedAmmo = Math.Max(0, Function.Call<int>(Hash.GET_AMMO_IN_PED_WEAPON, player, (uint)hash));
                    }
                    catch (Exception ex)
                    {
                        Logger.Warning("Could not read backpack weapon {0} for storage: {1}", id, ex.Message);
                        return false;
                    }

                    long totalAmmo = (long)pedAmmo + storedAmmo;
                    if (totalAmmo > space)
                    {
                        Notify.Show("Libere espaco no bau antes de guardar a arma.");
                        return false;
                    }
                    if (owned)
                    {
                        try
                        {
                            Extinction.Survival.SurvivalManager.RemovePedWeaponAndAmmo(player, hash);
                            if (Function.Call<bool>(Hash.HAS_PED_GOT_WEAPON, player, (uint)hash, false))
                                return false;
                        }
                        catch (Exception ex)
                        {
                            Logger.Warning("Could not remove backpack weapon {0}: {1}", id, ex.Message);
                            return false;
                        }
                    }

                    if (!survival.Inventory.Consume(id, 1))
                    {
                        if (owned)
                        {
                            try { Function.Call(Hash.GIVE_WEAPON_TO_PED, player, (uint)hash, pedAmmo, false, false); }
                            catch (Exception ex) { Logger.Warning("Could not restore backpack weapon {0}: {1}", id, ex.Message); }
                        }
                        return false;
                    }
                    if (storedAmmo > 0 && !survival.Inventory.Consume(ammoId, storedAmmo))
                    {
                        survival.Inventory.Add(id, 1);
                        if (owned)
                        {
                            try { Function.Call(Hash.GIVE_WEAPON_TO_PED, player, (uint)hash, pedAmmo, false, false); }
                            catch (Exception ex) { Logger.Warning("Could not restore backpack weapon {0}: {1}", id, ex.Message); }
                        }
                        return false;
                    }

                    targetStorage[id] = stored + (int)totalAmmo;
                    StorageVersion++;
                    SaveShelter();
                    Logger.Info("Backpack weapon stored: {0} ({1} ammo).", id, totalAmmo);
                    Notify.Show("Arma guardada!");
                    return true;
                }
            }

            int ammo = 0;
            try
            {
                if (!Function.Call<bool>(Hash.HAS_PED_GOT_WEAPON, player, (uint)hash, false)) return false;
                ammo = Math.Max(0, Function.Call<int>(Hash.GET_AMMO_IN_PED_WEAPON, player, (uint)hash));
                if (ammo > space)
                {
                    Notify.Show("Libere espaco no bau antes de guardar a arma.");
                    return false;
                }
                Extinction.Survival.SurvivalManager.RemovePedWeaponAndAmmo(player, hash);
                if (Function.Call<bool>(Hash.HAS_PED_GOT_WEAPON, player, (uint)hash, false)) return false;
            }
            catch (Exception ex) { Logger.Warning("Weapon deposit failed: {0}", ex.Message); return false; }
            targetStorage[id] = stored + ammo;
            StorageVersion++;
            SaveShelter();
            Logger.Info("Weapon stored: {0} ({1} ammo).", id, ammo);
            Notify.Show("Arma guardada!");
            return true;
        }

        private bool WithdrawWeapon(string id, int qty = int.MaxValue)
        {
            if (!TryParseWeaponHash(id, out _)) return false;
            var targetStorage = ActiveStorage;
            if (!targetStorage.TryGetValue(id, out var stored) || stored < 0) return false;
            int want = qty <= 0 ? stored : Math.Min(stored, qty);
            var survival = Survival();
            if (survival == null || !survival.TryStoreWeaponLoot(id, want, out bool duplicate))
            {
                Notify.Show("Mochila cheia; arma nao retirada.");
                return false;
            }
            int left = stored - want;
            if (left > 0) targetStorage[id] = left;
            else targetStorage.Remove(id);
            StorageVersion++;
            SaveShelter();
            Logger.Info("Weapon taken: {0} ({1} ammo).", id, want);
            Notify.Show(duplicate ? "Munição transferida para a mochila." : "Arma retirada para a mochila!");
            return true;
        }

        public bool CanCraftWithDiscount(Recipe recipe)
        {
            var survival = Survival();
            if (survival == null) return false;
            return CraftingPolicy.CanCraft(survival.Inventory, recipe, CraftDiscountRate());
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
                if (!TryParseWeapon(weaponName, out var hash))
                {
                    Notify.Show("Receita invalida!");
                    return false;
                }
                if (Core.WeaponPolicy.IsMeleeWeapon(hash))
                {
                    Notify.Show("Essa arma nao usa municao.");
                    return false;
                }
                int ammo = recipe.Count;
                foreach (var kv in cost)
                {
                    survival.Inventory.Consume(kv.Key, kv.Value);
                }
                if (!survival.TryStoreWeaponAmmo(weaponName, ammo))
                {
                    foreach (var kv in cost) survival.Inventory.Add(kv.Key, kv.Value);
                    Notify.Show("Mochila cheia; munição não fabricada.");
                    return false;
                }
                Logger.Info("Crafted {0} x{1}.", recipe.Result, ammo);
                Notify.Show($"Fabricado: +{ammo} balas para a mochila!");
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
            if (!TryParseWeapon(recipe.Result, out var hash))
            {
                Notify.Show("Receita invalida!");
                return false;
            }
            foreach (var kv in cost)
            {
                survival.Inventory.Consume(kv.Key, kv.Value);
            }
            bool stored = survival.TryStoreWeaponLoot(
                recipe.Result,
                Core.WeaponPolicy.IsMeleeWeapon(hash) ? 0 : recipe.Count,
                out bool duplicate);
            if (!stored || (duplicate && Core.WeaponPolicy.IsMeleeWeapon(hash)))
            {
                foreach (var kv in cost) survival.Inventory.Add(kv.Key, kv.Value);
                Notify.Show(duplicate ? "Voce ja possui essa arma." : "Mochila cheia; arma nao fabricada.");
                return false;
            }
            Logger.Info("Crafted {0}.", recipe.Result);
            Notify.Show(duplicate && recipe.Count > 0
                ? $"Arma repetida: +{recipe.Count} balas na mochila."
                : $"Fabricado: {Loot.InventoryLabels.DisplayName(recipe.Result)} na mochila!");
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
            string baseMsg = Level >= 4 ? "Abrigo FORTIFICADO!" : $"Abrigo nv. {Level}!";
            string unlockMsg = ShelterOutpostPolicy.UpgradeUnlockMessage(Level);
            Notify.Show(string.IsNullOrEmpty(unlockMsg) ? baseMsg : baseMsg + " " + unlockMsg);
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
                    if (key.Equals("Result", StringComparison.OrdinalIgnoreCase) || key.Equals("Count", StringComparison.OrdinalIgnoreCase) || key.Equals("Basic", StringComparison.OrdinalIgnoreCase) || key.Equals("Station", StringComparison.OrdinalIgnoreCase)) continue;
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

        /// <summary>Streaming budget for construction models (big map pieces stream slowly).</summary>
        private const int ModelRequestMs = 5000;

        private Prop TryCreateProp(string[] candidates, WorldPosition pos, float heading, bool missionFlag)
        {
            foreach (var name in candidates)
            {
                try
                {
                    var model = new Model(name);
                    if (!model.IsValid) continue;
                    model.Request(ModelRequestMs);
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

        private bool ModelAvailable(string[] candidates)
        {
            foreach (var name in candidates)
            {
                try
                {
                    var model = new Model(name);
                    bool valid = model.IsValid;
                    model.Request(ModelRequestMs);
                    bool loaded = model.IsLoaded;
                    model.MarkAsNoLongerNeeded();
                    Logger.Debug("Model check {0}: valid={1} loaded={2}.", name, valid, loaded);
                    if (valid && loaded) return true;
                }
                catch (Exception ex)
                {
                    Logger.Debug("Model check {0} threw: {1}", name, ex.Message);
                }
            }
            return false;
        }

        private Prop CreateTentProp(WorldPosition pos)
        {
            var prop = TryCreateProp(new[] { "prop_tent_01", "prop_skid_tent_01", "prop_skid_tent_02" }, pos, 0f, true);
            if (prop == null) Logger.Debug("No tent prop model available; shelter is blip-only.");
            return prop;
        }

        private void SpawnTentProp()
        {
            ClearTentProp();
            _tentProp = CreateTentProp(Position);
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
                Logger.Warning("No prop model available for {0} ({1}).", def.Id, string.Join(",", def.PropCandidates));
                Notify.Show($"Modelo indisponivel! ({def.PropCandidates[0]})");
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
            if (HasShelter)
            {
                if (!ShelterOutpostPolicy.CanCreateOutpost(HasShelter, Level, _outposts.Count))
                {
                    if (Level < ShelterOutpostPolicy.OutpostUnlockLevel)
                        Notify.Show($"Melhore seu abrigo p/ nv. {ShelterOutpostPolicy.OutpostUnlockLevel} para criar postos avancados!");
                    else
                        Notify.Show($"Limite de postos avancados atingido ({_outposts.Count}/{MaxOutposts}).");
                    return false;
                }
                _placingOutpost = true;
            }
            else
            {
                _placingOutpost = false;
            }

            _placingBuildId = "TENT";
            _editingIndex = -1;
            _placingTent = true;
            _placingWorkbench = false;
            _placeAnchor = playerPos;
            _touchedHeight = false;
            SpawnGhostInFront(player, playerPos);
            Notify.Show(_placingOutpost
                ? "Posto avancado: setas movem, Z/X gira, Enter monta"
                : "Tenda: setas movem, Z/X gira, Enter monta");
            return true;
        }

        private void SpawnGhostInFront(Ped player, WorldPosition playerPos)
        {
            var forward = player.ForwardVector;
            _ghostPos = Extinction.WorldGeometry.GroundClamp(
                playerPos.X + forward.X * 3f, playerPos.Y + forward.Y * 3f, playerPos.Z);
            var gdef = Buildables.ById(_placingBuildId);
            if (gdef != null && gdef.ZOffset != 0f) _ghostPos = new WorldPosition(_ghostPos.X, _ghostPos.Y, _ghostPos.Z + gdef.ZOffset);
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
            if (key == System.Windows.Forms.Keys.T)
            {
                _pieceFrame = !_pieceFrame;
                Notify.Show(_pieceFrame ? "Eixo: peça" : "Eixo: mundo");
                return true;
            }
            PlacementPolicy.NudgeSteps(fine, out float step, out float rot, out float hstep);
            if (key == System.Windows.Forms.Keys.Up) { NudgeGhost(0f, step); return true; }
            if (key == System.Windows.Forms.Keys.Down) { NudgeGhost(0f, -step); return true; }
            if (key == System.Windows.Forms.Keys.Left) { NudgeGhost(-step, 0f); return true; }
            if (key == System.Windows.Forms.Keys.Right) { NudgeGhost(step, 0f); return true; }
            if (key == System.Windows.Forms.Keys.Z) { UpdateGhost(0f, 0f, -rot); return true; }
            if (key == System.Windows.Forms.Keys.X) { UpdateGhost(0f, 0f, rot); return true; }
            if (key == System.Windows.Forms.Keys.PageUp) { UpdateGhostHeight(hstep); return true; }
            if (key == System.Windows.Forms.Keys.PageDown) { UpdateGhostHeight(-hstep); return true; }
            return false;
        }

        /// <summary>Arrow nudge honoring the active frame (world or piece).</summary>
        private void NudgeGhost(float dx, float dy)
        {
            if (_pieceFrame)
            {
                var moved = PlacementPolicy.NudgeHeading(_ghostPos, _ghostRot, dx, dy);
                _ghostPos = new WorldPosition(moved.X, moved.Y, _ghostPos.Z);
                if (_ghostProp != null && _ghostProp.Exists())
                {
                    try { _ghostProp.Position = new Vector3(_ghostPos.X, _ghostPos.Y, _ghostPos.Z); } catch { }
                }
                return;
            }
            UpdateGhost(dx, dy, 0f);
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
                        bool isGateSystemEdit = def.Id.Equals("BUILD_IRONGATE", StringComparison.OrdinalIgnoreCase)
                            || def.Id.Equals("BUILD_FENCEGATE", StringComparison.OrdinalIgnoreCase);
                        if (isGateSystemEdit) UnregisterGateDoor(piece);
                        piece.Prop.Position = new Vector3(gp.X, gp.Y, gp.Z);
                        piece.Prop.Heading = heading;
                        piece.Pos = new WorldPosition(gp.X, gp.Y, gp.Z);
                        piece.Heading = heading;
                        Function.Call(Hash.SET_ENTITY_VISIBLE, piece.Prop, true);
                        Function.Call(Hash.SET_ENTITY_ALPHA, piece.Prop, 255, false);
                        if (isGateSystemEdit)
                        {
                            ApplyGateFreeze(piece.Prop, true);
                            ApplyGateState(piece, def);
                        }
                        else ApplyCollision(piece);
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

            var anchor = HasShelter ? ShelterOutpostPolicy.NearestAnchor(_ghostPos, Position, GetOutpostPositions()) : _placeAnchor;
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
            bool startLocked = def.IsDoor;
            var placed = new PlacedPiece { BuildId = def.Id, Prop = prop, Pos = _ghostPos, Heading = _ghostRot, Locked = startLocked };
            SolidifyAdopted(prop, def.Id);
            _pieces.Add(placed);
            bool isGateSystemPlaced = def.Id.Equals("BUILD_IRONGATE", StringComparison.OrdinalIgnoreCase)
                || def.Id.Equals("BUILD_FENCEGATE", StringComparison.OrdinalIgnoreCase);
            if (isGateSystemPlaced)
            {
                UnregisterGateDoor(placed);
                ApplyGateFreeze(prop, true);
                ApplyGateState(placed, def);
            }
            else if (def.SlideMeters > 0f)
            {
                UnregisterGateDoor(placed);
                ApplyGateFreeze(prop, true);
                ApplyGateState(placed, def);
            }
            ClearGhost();
            _placingBuildId = null;
            SaveShelter();
            Logger.Info("Placed {0} at {1} (ghost matched).", def.Id, _ghostPos);
            Notify.Show($"{def.Label} colocada!");

            // Registra caixa de armas no sistema de WeaponCrate.
            if (def.Id.Equals("BUILD_WEAPONCRATE", StringComparison.OrdinalIgnoreCase))
            {
                try
                {
                    var wc = _context.Services.Resolve<Loot.WeaponCrate>();
                    wc?.AddCrate(_ghostPos, prop);
                }
                catch { }
            }
        }

        private void SnapGhostToGround()
        {
            if (_touchedHeight) return;
            var ground = Extinction.WorldGeometry.TryGetGround(_ghostPos.X, _ghostPos.Y, _ghostPos.Z);
            if (ground == null) return;
            var sdef = Buildables.ById(_placingBuildId);
            WorldPosition effective = ground.Value;
            if (sdef != null && sdef.ZOffset != 0f) effective = new WorldPosition(ground.Value.X, ground.Value.Y, ground.Value.Z + sdef.ZOffset);
            _ghostPos = effective;
            if (_ghostProp != null && _ghostProp.Exists())
            {
                try { _ghostProp.Position = new Vector3(_ghostPos.X, _ghostPos.Y, _ghostPos.Z); } catch { }
            }
        }

        private void ConfirmTent()
        {
            if (_placingOutpost || HasShelter)
            {
                ConfirmOutpost();
                return;
            }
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
            _placingOutpost = false;
            SpawnBlip();
            SaveShelter();
            Logger.Info("Shelter placed at {0} (profile={1}).", Position, _activeCharacterKey);
            Notify.Show("Abrigo montado! E para gerenciar");
        }

        private void ConfirmOutpost()
        {
            if (!ShelterOutpostPolicy.CanCreateOutpost(HasShelter, Level, _outposts.Count))
            {
                Notify.Show("Limite de postos avancados atingido!");
                CancelPlacing();
                return;
            }
            SnapGhostToGround();
            if (!ShelterOutpostPolicy.IsFarEnoughFromExisting(_ghostPos, HasShelter, Position, GetOutpostPositions()))
            {
                Notify.Show($"Afaste pelo menos {(int)ShelterOutpostPolicy.MinOutpostSpacingMeters}m de outra base!");
                return;
            }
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
            SolidifyAdopted(prop, "outpost");
            var entry = new OutpostEntry
            {
                Pos = _ghostPos,
                Prop = prop,
                Blip = SpawnOutpostBlip(_ghostPos)
            };
            _outposts.Add(entry);
            _placingBuildId = null;
            _placingTent = false;
            _placingOutpost = false;
            SaveShelter();
            Logger.Info("Outpost placed at {0} (profile={1}, total={2}).", entry.Pos, _activeCharacterKey, _outposts.Count);
            Notify.Show($"Posto avancado montado ({_outposts.Count}/{MaxOutposts})! E para usar, Shift+E recolhe");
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
            _placingOutpost = false;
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
                UnregisterGateDoor(piece);
                _pieces.RemoveAt(_editingIndex);
                SaveShelter();
                Notify.Show("Recolhido (50%)!");
            }
            ClearGhost();
            _placingBuildId = null;
            _placingTent = false;
            _placingOutpost = false;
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
            if (def != null && def.SlideMeters > 0f) return;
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
                _shelterBlip.Sprite = BlipSprite.Safehouse;
                _shelterBlip.Color = BlipColor.Green;
                _shelterBlip.Name = "Abrigo";
            }
            catch (Exception ex) { Logger.Debug("Shelter blip failed: {0}", ex.Message); }
        }

        private Blip SpawnOutpostBlip(WorldPosition pos)
        {
            try
            {
                var blip = Function.Call<Blip>(Hash.ADD_BLIP_FOR_COORD, pos.X, pos.Y, pos.Z);
                blip.Sprite = BlipSprite.Safehouse;
                blip.Color = BlipColor.Blue;
                blip.Name = "Posto Avancado";
                return blip;
            }
            catch (Exception ex)
            {
                Logger.Debug("Outpost blip failed: {0}", ex.Message);
                return null;
            }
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

        private Blip SpawnShortRangeBlip(WorldPosition pos, BlipColor color, string label)
        {
            try
            {
                var blip = Function.Call<Blip>(Hash.ADD_BLIP_FOR_COORD, pos.X, pos.Y, pos.Z);
                blip.Sprite = BlipSprite.Safehouse;
                blip.Color = color;
                blip.IsShortRange = true;
                blip.Name = label;
                return blip;
            }
            catch (Exception ex)
            {
                Logger.Debug("Foreign shelter blip failed: {0}", ex.Message);
                return null;
            }
        }

        private void ClearOwnedWorldObjects()
        {
            ClearTentProp();
            ClearWorkbenchProp();
            ClearGhost();
            foreach (var piece in _pieces)
            {
                UnregisterGateDoor(piece);
                try { if (piece.Prop != null && piece.Prop.Exists()) piece.Prop.Delete(); } catch { }
                piece.Prop = null;
            }
            foreach (var op in _outposts)
            {
                try { if (op.Prop != null && op.Prop.Exists()) op.Prop.Delete(); } catch { }
                op.Prop = null;
                try { if (op.Blip != null) op.Blip.Delete(); } catch { }
                op.Blip = null;
            }
            try { if (_shelterBlip != null) { _shelterBlip.Delete(); _shelterBlip = null; } } catch { }
        }

        private void ClearForeignWorldObjects()
        {
            foreach (var piece in _foreignPieces)
            {
                UnregisterGateDoor(piece);
                try { if (piece.Prop != null && piece.Prop.Exists()) piece.Prop.Delete(); } catch { }
                piece.Prop = null;
            }
            _foreignPieces.Clear();
            foreach (var fb in _foreignBases)
            {
                try { if (fb.TentProp != null && fb.TentProp.Exists()) fb.TentProp.Delete(); } catch { }
                try { if (fb.TentBlip != null) fb.TentBlip.Delete(); } catch { }
                try { if (fb.WorkbenchProp != null && fb.WorkbenchProp.Exists()) fb.WorkbenchProp.Delete(); } catch { }
                foreach (var prop in fb.OutpostProps)
                {
                    try { if (prop != null && prop.Exists()) prop.Delete(); } catch { }
                }
                foreach (var blip in fb.OutpostBlips)
                {
                    try { if (blip != null) blip.Delete(); } catch { }
                }
            }
            _foreignBases.Clear();
        }

        private void ClearWorldObjects()
        {
            ClearOwnedWorldObjects();
            ClearForeignWorldObjects();
        }

        private void LoadForeignShelters()
        {
            ClearForeignWorldObjects();
            if (string.IsNullOrEmpty(_baseSavePath)) return;

            foreach (var ownerKey in Core.CharacterProfilePolicy.AllKnownKeys)
            {
                if (string.Equals(ownerKey, _activeCharacterKey, StringComparison.OrdinalIgnoreCase)) continue;
                string path = Core.CharacterProfilePolicy.ResolveSavePath(_baseSavePath, ownerKey);
                if (string.IsNullOrEmpty(path)) continue;

                string text = null;
                if (Core.SaveFiles.TryReadText(path, out var main) && Core.SaveFiles.IsSupportedVersion(main))
                    text = main;
                else if (Core.SaveFiles.TryReadBackupText(path, out var backup) && Core.SaveFiles.IsSupportedVersion(backup))
                    text = backup;
                if (string.IsNullOrEmpty(text)) continue;

                var data = ShelterOutpostPolicy.ParseForeignShelterData(Core.SaveMigration.Migrate(text));
                if (!data.HasShelter && data.Buildables.Count == 0 && !data.HasWorkbench) continue;

                string ownerLabel = Core.CharacterProfilePolicy.DisplayName(ownerKey);
                var visual = new ForeignBaseVisual { OwnerKey = ownerKey };

                if (data.HasShelter)
                {
                    visual.TentPos = data.Pos;
                    visual.TentProp = CreateTentProp(data.Pos);
                    visual.TentBlip = SpawnShortRangeBlip(data.Pos, BlipColor.Orange, "Base (" + ownerLabel + ")");
                }

                if (data.HasWorkbench)
                {
                    visual.HasWorkbench = true;
                    visual.WorkbenchPos = data.WorkbenchPos;
                    visual.WorkbenchProp = TryCreateProp(
                        new[] { "prop_toolchest_01", "prop_workbench_01", "prop_barrier_work01" },
                        data.WorkbenchPos,
                        0f,
                        true);
                }

                for (int i = 0; i < data.Outposts.Count; i++)
                {
                    var opPos = data.Outposts[i];
                    visual.OutpostPositions.Add(opPos);
                    visual.OutpostProps.Add(CreateTentProp(opPos));
                    visual.OutpostBlips.Add(SpawnShortRangeBlip(opPos, BlipColor.Orange, "Posto (" + ownerLabel + ")"));
                }

                for (int i = 0; i < data.Buildables.Count; i++)
                {
                    var b = data.Buildables[i];
                    var def = Buildables.ById(b.BuildId);
                    if (def == null) continue;
                    var pos = b.Pos;
                    if (def.Id.Equals("BUILD_FENCEGATE", StringComparison.OrdinalIgnoreCase))
                    {
                        var g = Extinction.WorldGeometry.TryGetGround(pos.X, pos.Y, pos.Z);
                        if (g != null && pos.Z - g.Value.Z > 0.6f) pos = g.Value;
                    }
                    var prop = TryCreateProp(def.PropCandidates, pos, b.Heading, true);
                    if (prop == null) continue;
                    var piece = new PlacedPiece
                    {
                        BuildId = def.Id,
                        Prop = prop,
                        Pos = pos,
                        Heading = b.Heading,
                        Locked = b.Locked
                    };
                    _foreignPieces.Add(piece);
                    bool isGateSystem = def.Id.Equals("BUILD_IRONGATE", StringComparison.OrdinalIgnoreCase)
                        || def.Id.Equals("BUILD_FENCEGATE", StringComparison.OrdinalIgnoreCase);
                    if (isGateSystem)
                    {
                        UnregisterGateDoor(piece);
                        ApplyGateFreeze(prop, true);
                        ApplyGateState(piece, def);
                    }
                    else
                    {
                        ApplyCollision(piece);
                    }
                }

                _foreignBases.Add(visual);
            }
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
                for (int i = 0; i < _outposts.Count; i++)
                {
                    var op = _outposts[i];
                    sb.AppendLine("[Outpost." + i + "]");
                    sb.AppendLine("Pos=" + op.Pos.X.ToString(System.Globalization.CultureInfo.InvariantCulture) + "," + op.Pos.Y.ToString(System.Globalization.CultureInfo.InvariantCulture) + "," + op.Pos.Z.ToString(System.Globalization.CultureInfo.InvariantCulture));
                    if (op.Storage.Count > 0)
                    {
                        sb.AppendLine("[OutpostStorage." + i + "]");
                        foreach (var kv in op.Storage)
                        {
                            if (kv.Value > 0) sb.AppendLine(kv.Key + "=" + kv.Value);
                        }
                    }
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
                // Old FENCEGATE manual saves were at ground+1m (ZOffset); hinged needs ground
                if (def.Id.Equals("BUILD_FENCEGATE", StringComparison.OrdinalIgnoreCase))
                {
                    var g = Extinction.WorldGeometry.TryGetGround(pos.X, pos.Y, pos.Z);
                    if (g != null && pos.Z - g.Value.Z > 0.6f) pos = g.Value;
                }
                var prop = TryCreateProp(def.PropCandidates, pos, heading, true);
                if (prop == null) continue;
                var piece = new PlacedPiece { BuildId = def.Id, Prop = prop, Pos = pos, Heading = heading, Locked = locked };
                _pieces.Add(piece);
                bool isGateSystem = def.Id.Equals("BUILD_IRONGATE", StringComparison.OrdinalIgnoreCase)
                    || def.Id.Equals("BUILD_FENCEGATE", StringComparison.OrdinalIgnoreCase);
                if (isGateSystem)
                {
                    UnregisterGateDoor(piece);
                    ApplyGateFreeze(prop, true);
                    ApplyGateState(piece, def);
                }
                else ApplyCollision(piece);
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
            if (HasShelter)
            {
                var outpostEntries = new List<KeyValuePair<int, WorldPosition>>();
                foreach (var entry in values)
                {
                    if (!entry.Key.StartsWith("Outpost.", StringComparison.OrdinalIgnoreCase)) continue;
                    if (!int.TryParse(entry.Key.Substring(8), out int idx) || idx < 0) continue;
                    if (!entry.Value.TryGetValue("Pos", out var opPosRaw) || !Zones.ZonePolicy.TryParseCenter(opPosRaw, out var opPos)) continue;
                    outpostEntries.Add(new KeyValuePair<int, WorldPosition>(idx, opPos));
                }
                outpostEntries.Sort((a, b) => a.Key.CompareTo(b.Key));

                for (int n = 0; n < outpostEntries.Count; n++)
                {
                    if (_outposts.Count >= ShelterOutpostPolicy.MaxOutpostsForLevel(Level)) break;
                    int savedIndex = outpostEntries[n].Key;
                    var opPos = outpostEntries[n].Value;
                    var opEntry = new OutpostEntry
                    {
                        Pos = opPos,
                        Prop = CreateTentProp(opPos),
                        Blip = SpawnOutpostBlip(opPos)
                    };
                    if (values.TryGetValue("OutpostStorage." + savedIndex, out var opStorage))
                    {
                        foreach (var kv in opStorage)
                        {
                            if (!ShelterOutpostPolicy.CanAcceptOutpostSlot(opEntry.Storage, kv.Key)) continue;
                            if (int.TryParse(kv.Value, out var count) && count > 0)
                                opEntry.Storage[kv.Key] = Math.Min(ShelterOutpostPolicy.OutpostSlotCapForItem(kv.Key), count);
                        }
                    }
                    _outposts.Add(opEntry);
                }
            }
            if (HasShelter) Logger.Info("Shelter restored (level {0}, {1} stored, {2} outposts).", Level, _storage.Count, _outposts.Count);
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
        private long _lastManualMs;

        public void Tick()
        {
            if (!GamePlayer.IsSwitchInProgress())
            {
                var player = GamePlayer.TryGetPed(_context.Logger);
                if (player != null && player.Exists()) EnsureCharacterProfile(player);
            }
            long nowMs = System.Environment.TickCount;
            try { TickDoorPrompt(); } catch { }
            try { TickPlacingStatus(); } catch { }
            try { TickManualGates(nowMs); } catch { }
            if (Core.GameClock.ElapsedMs(nowMs, _lastDriftMs) < 5000) return;
            _lastDriftMs = nowMs;
            try { PruneSleepWarnBlips(); } catch { }
            try
            {
                if (_tentProp != null && _tentProp.Exists() && HasShelter)
                {
                    Recheck(_tentProp, Position, "tent");
                }
                foreach (var op in _outposts)
                {
                    if (op.Prop != null && op.Prop.Exists()) Recheck(op.Prop, op.Pos, "outpost");
                }
                if (_hasWorkbench && _workbenchProp != null && _workbenchProp.Exists())
                {
                    Recheck(_workbenchProp, _workbenchPos, "workbench");
                }
                foreach (var piece in _pieces)
                {
                    if (piece.Prop != null && piece.Prop.Exists())
                    {
                        var def = Buildables.ById(piece.BuildId);
                        if (def != null && def.SlideMeters > 0f) continue;
                        Recheck(piece.Prop, piece.Pos, piece.BuildId);
                    }
                }
                foreach (var fb in _foreignBases)
                {
                    if (fb.TentProp != null && fb.TentProp.Exists()) Recheck(fb.TentProp, fb.TentPos, "foreign_tent");
                    if (fb.HasWorkbench && fb.WorkbenchProp != null && fb.WorkbenchProp.Exists())
                        Recheck(fb.WorkbenchProp, fb.WorkbenchPos, "foreign_workbench");
                    for (int i = 0; i < fb.OutpostProps.Count; i++)
                    {
                        if (i < fb.OutpostPositions.Count && fb.OutpostProps[i] != null && fb.OutpostProps[i].Exists())
                            Recheck(fb.OutpostProps[i], fb.OutpostPositions[i], "foreign_outpost");
                    }
                }
                foreach (var piece in _foreignPieces)
                {
                    if (piece.Prop != null && piece.Prop.Exists())
                    {
                        var def = Buildables.ById(piece.BuildId);
                        if (def != null && def.SlideMeters > 0f) continue;
                        Recheck(piece.Prop, piece.Pos, piece.BuildId);
                    }
                }
            }
            catch { }

            try { TickShelterMaintenance(nowMs); } catch { }
        }

        private void TickShelterMaintenance(long nowMs)
        {
            if (!HasShelter) return;
            if (_lastMaintenanceMs == 0) _lastMaintenanceMs = nowMs;
            if (Core.GameClock.ElapsedMs(nowMs, _lastMaintenanceMs) < _maintenanceIntervalMs) return;
            _lastMaintenanceMs = nowMs;

            var survival = _context.Services.Resolve<Survival.SurvivalManager>();
            if (survival == null) return;

            // Try to pay maintenance from shelter storage first, then player inventory.
            bool paid = TryPayFromStorage(_maintenanceScrap, _maintenanceMetal, _maintenancePlank, _maintenanceCloth);
            if (!paid)
            {
                var inv = survival.Inventory;
                if (inv.Get("SCRAP") >= _maintenanceScrap
                    && inv.Get("METAL") >= _maintenanceMetal
                    && inv.Get("PLANK") >= _maintenancePlank
                    && inv.Get("CLOTH") >= _maintenanceCloth)
                {
                    inv.Consume("SCRAP", _maintenanceScrap);
                    inv.Consume("METAL", _maintenanceMetal);
                    inv.Consume("PLANK", _maintenancePlank);
                    inv.Consume("CLOTH", _maintenanceCloth);
                    paid = true;
                }
            }

            if (!paid)
            {
                // Shelter goes inactive: cannot sleep or use chest until maintained.
                Logger.Info("Shelter maintenance unpaid; deactivating shelter.");
                Notify.Show("Abrigo inativo: falha na manutencao!");
                HasShelter = false;
            }
            else
            {
                Logger.Info("Shelter maintenance paid.");
            }
        }

        private bool TryPayFromStorage(int scrap, int metal, int plank, int cloth)
        {
            int s, m, p, c;
            if (!_storage.TryGetValue("SCRAP", out s) || s < scrap) return false;
            if (!_storage.TryGetValue("METAL", out m) || m < metal) return false;
            if (!_storage.TryGetValue("PLANK", out p) || p < plank) return false;
            if (!_storage.TryGetValue("CLOTH", out c) || c < cloth) return false;
            _storage["SCRAP"] = s - scrap;
            _storage["METAL"] = m - metal;
            _storage["PLANK"] = p - plank;
            _storage["CLOTH"] = c - cloth;
            StorageVersion++;
            SaveShelter();
            return true;
        }

        private void TickManualGates(long nowMs)
        {
            long dt = Core.GameClock.ElapsedMs(nowMs, _lastManualMs);
            if (_lastManualMs == 0) dt = 0;
            if (dt < 0) dt = 0;
            if (dt > 100) dt = 100;
            _lastManualMs = nowMs;
            if (dt == 0) return;
            foreach (var piece in _pieces)
            {
                if (piece.SlideDir == 0) continue;
                var def = Buildables.ById(piece.BuildId);
                if (def == null || !def.Id.Equals("BUILD_FENCEGATE", StringComparison.OrdinalIgnoreCase)) continue;
                if (piece.Prop == null || !piece.Prop.Exists()) { piece.SlideDir = 0; continue; }
                piece.SlideT += piece.SlideDir * (dt / SlideAnim.DurationMs);
                bool done = false;
                if (piece.SlideT >= 1f) { piece.SlideT = 1f; done = true; }
                else if (piece.SlideT <= 0f) { piece.SlideT = 0f; done = true; }
                var off = SlideAnim.LateralOffset(piece.Heading, def.SlideMeters, SlideAnim.Ease(piece.SlideT));
                try { piece.Prop.Position = new Vector3(piece.Pos.X + off.X, piece.Pos.Y + off.Y, piece.Pos.Z); } catch { }
                bool solid = piece.Locked || piece.SlideT < 0.5f;
                try { Function.Call(Hash.SET_ENTITY_COLLISION, piece.Prop, solid, true); } catch { }
                if (done)
                {
                    piece.SlideDir = 0;
                    Logger.Info("Gate {0} manual slide done (locked={1}).", piece.BuildId, piece.Locked);
                }
            }
        }

        // ------------------------------------------------------------------
        // Portao deslizante: mesmo mecanismo do SP_ZombiesMod
        // (PropExt.SetStateOfDoor): portas nascem DESCONGELADAS para o
        // motor mover, e o toggle aciona o door-system por modelo+posicao
        // (nativa 0xF82D8F1926A02C3D), sem ADD, sem hash proprio, sem
        // animacao por frame. O motor desliza pelo trilho do arquetipo.
        // ------------------------------------------------------------------
        private static readonly Hash DoorSetStateHash = (Hash)0xF82D8F1926A02C3DUL;
        private static readonly Hash RemoveDoorFromSystemHash = (Hash)0x464D8E1427156FE4UL;

        private static uint GateDoorHash(WorldPosition pos)
        {
            try { return unchecked((uint)GTA.Game.GenerateHash($"EXT_GATE_{pos.X:F1}_{pos.Y:F1}_{pos.Z:F1}")); }
            catch { return unchecked((uint)(pos.X.GetHashCode() ^ pos.Y.GetHashCode() ^ pos.Z.GetHashCode())); }
        }

        /// <summary>Drives a door-archetype prop through the engine door
        /// system by model + current position. For hinged gates (FENCEGATE,
        /// like Franklin's house) heading toggles open/closed; for sliding
        /// gates heading stays closed and locked drives the slide.</summary>
        private void ApplyGateState(PlacedPiece piece, Buildable def = null)
        {
            try
            {
                if (piece.Prop == null || !piece.Prop.Exists()) return;
                var p = piece.Prop.Position;
                uint model = unchecked((uint)piece.Prop.Model.Hash);
                int heading = 0;
                if (def != null && def.Id.Equals("BUILD_FENCEGATE", StringComparison.OrdinalIgnoreCase))
                    heading = piece.Locked ? 0 : 1;
                Function.Call(DoorSetStateHash, model, p.X, p.Y, p.Z, piece.Locked, heading, 1);
                Logger.Info("Gate {0} door state set locked={1} heading={2}.", piece.BuildId, piece.Locked, heading);
            }
            catch (Exception ex) { Logger.Debug("Gate door state failed: {0}", ex.Message); }
        }

        /// <summary>Sliding gates stay dynamic (unfrozen) so the engine can
        /// move them; every other piece stays frozen.</summary>
        private static void ApplyGateFreeze(Prop prop, bool sliding)
        {
            try
            {
                if (prop != null && prop.Exists()) Function.Call(Hash.FREEZE_ENTITY_POSITION, prop, !sliding);
            }
            catch { }
        }

        private static void UnregisterGateDoor(PlacedPiece piece)
        {
            try
            {
                uint door = GateDoorHash(piece.Pos);
                Function.Call(RemoveDoorFromSystemHash, door);
            }
            catch { }
        }

        private void TickDoorPrompt()
        {
            if (IsPlacing) return;
            var player = GamePlayer.TryGetPed();
            if (player == null || !player.Exists() || player.IsDead) return;
            try { if (player.IsInVehicle()) return; } catch { return; }
            var playerPos = ToWorld(player.Position);

            PlacedPiece piece = null;
            if (HasShelter)
            {
                int index = NearestPiece(playerPos, 3f);
                if (index >= 0 && index < _pieces.Count) piece = _pieces[index];
            }
            if (piece == null)
            {
                int fIndex = NearestForeignPiece(playerPos, 3f);
                if (fIndex >= 0 && fIndex < _foreignPieces.Count) piece = _foreignPieces[fIndex];
            }
            if (piece == null) return;
            var def = Buildables.ById(piece.BuildId);
            if (def == null || !def.IsDoor) return;
            string label = (piece.Locked ? "E Abrir " : "E Fechar ") + def.Label;
            DrawPrompt(label);
        }

        private void TickPlacingStatus()
        {
            if (!IsPlacing) return;
            DrawStatus(PlacementPolicy.GhostStatus(_ghostPos.X, _ghostPos.Y, _ghostPos.Z, _ghostRot, _pieceFrame));
        }

        private void DrawStatus(string label)
        {
            MenuChrome.DrawPrompt(_theme, label, new PointF(640f, 632f), 0.30f);
        }

        private void DrawPrompt(string label)
        {
            MenuChrome.DrawPrompt(_theme, label, new PointF(640f, 600f), 0.35f);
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
            try { ClearSleepWarnBlips(); } catch { }
            try { ClearWorldObjects(); } catch { }
            Logger.Debug("Shelter system shut down.");
        }
    }
}
