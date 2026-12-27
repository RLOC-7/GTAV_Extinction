using System;
using System.Collections.Generic;
using Extinction.Core;
using Extinction.Loot;
using Extinction.Survival;
using GTA;
using GTA.Native;

namespace Extinction.Vehicles
{
    public sealed class VehicleStorageManager : IGameSystem, IFrequencyTickable
    {
        private readonly GameContext _context;
        private readonly string _savePath;

        private readonly Dictionary<int, VehicleStorage> _storages = new Dictionary<int, VehicleStorage>();
        private readonly Dictionary<string, string> _plateModelToStorageId = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<string, VehicleStorage> _byStorageId = new Dictionary<string, VehicleStorage>(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<int, string> _garageStorageIdBySlot = new Dictionary<int, string>();

        private SurvivalManager _survivalManager;
        private World.VehicleGarage _garage;
        private bool _dirty;
        private long _lastSaveMs;
        private const long SaveIntervalMs = 5000;

        public VehicleStorageManager(GameContext context)
        {
            _context = context ?? throw new ArgumentNullException(nameof(context));
            var configPath = _context.Configuration?.FilePath;
            _savePath = !string.IsNullOrEmpty(configPath)
                ? System.IO.Path.Combine(System.IO.Path.GetDirectoryName(configPath), "extinction_vehicle_storages.ini")
                : null;
        }

        private Logger Logger => _context.Logger;

        private SurvivalManager Survival()
        {
            if (_survivalManager == null)
                _survivalManager = _context.Services.Resolve<SurvivalManager>();
            return _survivalManager;
        }

        private World.VehicleGarage Garage()
        {
            if (_garage == null)
                _garage = _context.Services.Resolve<World.VehicleGarage>();
            return _garage;
        }

        public void Initialize()
        {
            LoadAll();
            Logger.Info("Vehicle storage manager initialized ({0} storages, {1} plate/model links, save={2}).",
                _byStorageId.Count, _plateModelToStorageId.Count, _savePath ?? "(disabled)");
        }

        public void Shutdown()
        {
            SaveAll();
            _storages.Clear();
            _byStorageId.Clear();
        }

        public TickFrequency TickFrequency => TickFrequency.Regular;

        public void Tick()
        {
            try
            {
                TickSaveIfDirty(Environment.TickCount);
            }
            catch (Exception ex)
            {
                Logger.Debug("Vehicle storage tick failed: {0}", ex.Message);
            }
        }

        // ====================================================================
        // Acesso a storages por veículo
        // ====================================================================

        public static bool IsVehicleDestroyed(Vehicle veh)
        {
            if (veh == null) return true;
            try
            {
                bool exists = veh.Exists();
                if (!exists) return true;
                bool isDead = veh.IsDead;
                float engine = veh.EngineHealth;
                float body = veh.BodyHealth;
                return VehicleStoragePolicy.IsVehicleDestroyed(exists, isDead, engine, body);
            }
            catch { return true; }
        }

        public VehicleStorage GetOrCreateForVehicle(Vehicle veh)
        {
            if (veh == null || !veh.Exists() || IsVehicleDestroyed(veh)) return null;
            int handle = veh.Handle;
            if (_storages.TryGetValue(handle, out var storage)) return storage;

            string storageId = null;
            string plate = string.Empty;
            string key = null;
            try
            {
                plate = TryGetPlate(veh);
                key = PlateModelKey(plate, (uint)veh.Model.Hash);
                if (!string.IsNullOrEmpty(key) && _plateModelToStorageId.TryGetValue(key, out var sid))
                    storageId = sid;

                // Se o mapa de vínculos se perdeu, recupera um storage salvo
                // com a mesma placa+modelo antes de gerar um GUID novo (que
                // deixaria os itens órfãos e sobrescreveria o save).
                if (string.IsNullOrEmpty(storageId) && !string.IsNullOrEmpty(plate))
                {
                    foreach (var candidate in _byStorageId.Values)
                    {
                        if (candidate != null
                            && candidate.ModelHash == (uint)veh.Model.Hash
                            && string.Equals((candidate.Plate ?? string.Empty).Trim(), plate, StringComparison.OrdinalIgnoreCase))
                        {
                            storageId = candidate.StorageId;
                            break;
                        }
                    }
                }

                // Se a placa mudou entre sessões (veículos spawnados pelo mod
                // recebem placa aleatória do jogo), recupera um storage órfão
                // COM itens do mesmo modelo que não esteja vinculado a outro
                // veículo/slot ativo, registrando a nova placa no mapa.
                if (string.IsNullOrEmpty(storageId))
                {
                    var linked = new HashSet<string>(_plateModelToStorageId.Values, StringComparer.OrdinalIgnoreCase);
                    foreach (var gid in _garageStorageIdBySlot.Values) linked.Add(gid);
                    VehicleStorage best = null;
                    foreach (var candidate in _byStorageId.Values)
                    {
                        if (candidate == null || candidate.ModelHash != (uint)veh.Model.Hash
                            || candidate.IsEmpty || linked.Contains(candidate.StorageId)) continue;
                        if (best == null || candidate.UsedSlots > best.UsedSlots) best = candidate;
                    }
                    if (best != null) storageId = best.StorageId;
                }
            }
            catch { }

            if (!string.IsNullOrEmpty(storageId) && _byStorageId.TryGetValue(storageId, out var existingStorage) && existingStorage != null)
            {
                storage = existingStorage;
                storage.ModelHash = (uint)veh.Model.Hash;
                storage.ModelName = veh.DisplayName ?? veh.Model.ToString();
                if (!string.IsNullOrEmpty(plate)) storage.Plate = plate;
                _storages[handle] = storage;
                if (!string.IsNullOrEmpty(key))
                    _plateModelToStorageId[key] = storage.StorageId;
                return storage;
            }

            storage = new VehicleStorage(storageId)
            {
                ModelHash = (uint)veh.Model.Hash,
                ModelName = veh.DisplayName ?? veh.Model.ToString(),
                Plate = plate
            };
            _storages[handle] = storage;
            _byStorageId[storage.StorageId] = storage;

            // Auto-vinculo IMEDIATO por placa|modelo: sem isso, um novo GUID e
            // gerado a cada sessao e os itens do veiculo nunca sao reencontrados.
            if (!string.IsNullOrEmpty(key))
                _plateModelToStorageId[key] = storage.StorageId;
            _dirty = true;
            return storage;
        }

        public bool TryGetForVehicle(Vehicle veh, out VehicleStorage storage)
        {
            storage = null;
            if (veh == null || !veh.Exists()) return false;
            return _storages.TryGetValue(veh.Handle, out storage);
        }

        public void ReleaseVehicle(Vehicle veh)
        {
            if (veh == null) return;
            int handle = veh.Handle;
            if (!_storages.TryGetValue(handle, out var storage)) return;
            _storages.Remove(handle);

            try
            {
                var plate = TryGetPlate(veh);
                var key = PlateModelKey(plate, (uint)veh.Model.Hash);
                if (!string.IsNullOrEmpty(key))
                    _plateModelToStorageId[key] = storage.StorageId;
                MarkDirty();
            }
            catch { }
        }

        // ====================================================================
        // Transferência jogador <-> veículo
        // ====================================================================

        public bool StoreItemsFromPlayer(Vehicle veh, string itemId, int count)
        {
            if (veh == null || !veh.Exists() || IsVehicleDestroyed(veh) || string.IsNullOrEmpty(itemId) || count <= 0) return false;
            var survival = Survival();
            if (survival == null) return false;

            var storage = GetOrCreateForVehicle(veh);
            if (storage == null) return false;

            if (SurvivalManager.TryParseWeapon(itemId, out _))
                return StoreWeaponFromPlayer(survival, storage, itemId);

            bool isAmmo = VehicleStoragePolicy.IsAmmoId(itemId);
            string normalizedItemId = isAmmo ? AmmoCaliberPolicy.NormalizeAmmoId(itemId) : itemId;
            // Para munição, considera também a munição carregada na arma equipada
            // no ped, para que "guardar tudo" guarde a munição real do jogador.
            int have = isAmmo ? survival.GetPlayerAmmoTotal(normalizedItemId) : survival.Inventory.Get(normalizedItemId);
            if (have < count) count = have;
            if (count <= 0) return false;

            if (!VehicleStoragePolicy.HasSpace(storage, normalizedItemId, count))
            {
                Notify("Porta-malas cheio (1000 slots)!");
                return false;
            }

            int added;
            if (!storage.TryAddItem(normalizedItemId, count, out added) || added <= 0) return false;
            int consumed = isAmmo
                ? survival.ConsumeAmmoFromPlayer(normalizedItemId, added)
                : (survival.Inventory.Consume(normalizedItemId, added) ? added : 0);
            if (consumed < added)
            {
                storage.TryRemoveItem(normalizedItemId, added - consumed, out _);
                if (consumed <= 0) return false;
                added = consumed;
            }

            MarkDirty();
            Notify(InventoryLabels.DisplayName(normalizedItemId) + " x" + added + " guardado no veículo.");
            return true;
        }

        private bool StoreWeaponFromPlayer(SurvivalManager survival, VehicleStorage storage, string weaponId)
        {
            if (storage.HasWeapon(weaponId) && !VehicleStoragePolicy.HasSpace(storage, weaponId, 1))
            {
                Notify("Porta-malas cheio (1000 slots)!");
                return false;
            }

            var player = GamePlayer.TryGetPed();
            if (player == null || !player.Exists()) return false;

            if (!SurvivalManager.TryParseWeapon(weaponId, out var hash)) return false;
            bool carryAmmo = Core.WeaponPolicy.IsAmmoBearingWeapon(hash);

            int slotIndex = -1;
            for (int i = 0; i < survival.EquipmentSlotsInstance.Count; i++)
            {
                if (string.Equals(survival.EquipmentSlotsInstance.GetEquipped(i), weaponId, StringComparison.OrdinalIgnoreCase))
                {
                    slotIndex = i;
                    break;
                }
            }

            WeaponSnapshot snapshot = null;
            int storedAmmo = 0;
            string ammoId = AmmoCaliberPolicy.ResolveAmmoId(weaponId);

            if (slotIndex >= 0)
            {
                int pedAmmo = 0;
                bool owned = false;
                try
                {
                    owned = Function.Call<bool>(Hash.HAS_PED_GOT_WEAPON, player, (uint)hash, false);
                    if (owned)
                    {
                        pedAmmo = Math.Max(0, Function.Call<int>(Hash.GET_AMMO_IN_PED_WEAPON, player, (uint)hash));
                        snapshot = CaptureWeaponLoadout(player, hash, weaponId);
                        if (snapshot == null) return false;
                    }
                }
                catch (Exception ex)
                {
                    Logger.Warning("Could not read equipped weapon {0} for vehicle storage: {1}", weaponId, ex.Message);
                    return false;
                }

                try
                {
                    if (owned)
                    {
                        SurvivalManager.RemovePedWeaponAndAmmo(player, hash);
                        if (Function.Call<bool>(Hash.HAS_PED_GOT_WEAPON, player, (uint)hash, false))
                            return false;
                    }
                }
                catch (Exception ex)
                {
                    Logger.Warning("Could not remove equipped weapon {0}: {1}", weaponId, ex.Message);
                    return false;
                }

                if (!string.Equals(survival.EquipmentSlotsInstance.Unequip(slotIndex), weaponId, StringComparison.OrdinalIgnoreCase))
                {
                    if (owned)
                    {
                        try
                        {
                            Function.Call(Hash.GIVE_WEAPON_TO_PED, player, (uint)hash, pedAmmo, false, false);
                            ApplyWeaponLoadout(player, hash, weaponId, snapshot);
                        }
                        catch { }
                    }
                    return false;
                }

                // Munição agora é compartilhada por calibre: devolve a munição da arma
                // equipada para o stack AMMO:<calibre> na mochila; só guarda excedente no carro.
                if (pedAmmo > 0 && carryAmmo)
                {
                    int before = survival.Inventory.Get(ammoId);
                    int returned = survival.Inventory.AddWithMaximum(ammoId, pedAmmo, SurvivalManager.MaxStoredWeaponAmmo) - before;
                    storedAmmo = Math.Max(0, pedAmmo - returned);
                }
            }
            else if (survival.Inventory.Get(weaponId) > 0)
            {
                if (!survival.Inventory.Consume(weaponId, 1)) return false;
                // Preserva pintura e acessórios salvos na mochila ao guardar no carro.
                var savedLoadout = survival.GetWeaponLoadout(weaponId);
                snapshot = new WeaponSnapshot
                {
                    WeaponId = weaponId,
                    TintIndex = savedLoadout != null ? savedLoadout.TintIndex : -1,
                    Components = savedLoadout != null ? new List<uint>(savedLoadout.Components) : new List<uint>()
                };
                // Munição é compartilhada por calibre: nunca move o stack AMMO:* junto com a arma.
                storedAmmo = 0;
            }
            else
            {
                bool owned = false;
                int pedAmmo = 0;
                try
                {
                    owned = Function.Call<bool>(Hash.HAS_PED_GOT_WEAPON, player, (uint)hash, false);
                    if (owned)
                    {
                        pedAmmo = Math.Max(0, Function.Call<int>(Hash.GET_AMMO_IN_PED_WEAPON, player, (uint)hash));
                        snapshot = CaptureWeaponLoadout(player, hash, weaponId);
                        if (snapshot == null) return false;
                        SurvivalManager.RemovePedWeaponAndAmmo(player, hash);
                        if (Function.Call<bool>(Hash.HAS_PED_GOT_WEAPON, player, (uint)hash, false))
                            return false;
                    }
                    else
                    {
                        return false;
                    }
                }
                catch (Exception ex)
                {
                    Logger.Warning("Could not stow player weapon {0}: {1}", weaponId, ex.Message);
                    return false;
                }
                if (pedAmmo > 0 && carryAmmo)
                {
                    int before = survival.Inventory.Get(ammoId);
                    int returned = survival.Inventory.AddWithMaximum(ammoId, pedAmmo, SurvivalManager.MaxStoredWeaponAmmo) - before;
                    storedAmmo = Math.Max(0, pedAmmo - returned);
                }
            }

            if (snapshot == null) snapshot = new WeaponSnapshot { WeaponId = weaponId };

            if (!storage.TryAddWeapon(snapshot, out _))
            {
                RestoreWeaponToPlayer(player, survival, weaponId, snapshot, storedAmmo, slotIndex);
                return false;
            }

            if (storedAmmo > 0 && carryAmmo)
            {
                int ammoAdded;
                if (!storage.TryAddItem(ammoId, storedAmmo, out ammoAdded) || ammoAdded < storedAmmo)
                {
                    storage.TryRemoveWeaponById(weaponId, out _);
                    RestoreWeaponToPlayer(player, survival, weaponId, snapshot, storedAmmo, slotIndex);
                    return false;
                }
            }

            MarkDirty();
            Notify("Arma guardada no veículo.");
            return true;
        }

        public bool TakeItemsToPlayer(Vehicle veh, string itemId, int count)
        {
            if (veh == null || !veh.Exists() || IsVehicleDestroyed(veh) || string.IsNullOrEmpty(itemId) || count <= 0) return false;
            var survival = Survival();
            if (survival == null) return false;

            if (!TryGetForVehicle(veh, out var storage) || storage == null) return false;

            if (SurvivalManager.TryParseWeapon(itemId, out _))
                return TakeWeaponToPlayer(survival, storage, itemId);

            int have = storage.GetItemCount(itemId);
            if (have < count) count = have;
            if (count <= 0) return false;

            bool isAmmo = VehicleStoragePolicy.IsAmmoId(itemId);
            string playerItemId = isAmmo ? AmmoCaliberPolicy.NormalizeAmmoId(itemId) : itemId;
            int maxForPlayer = isAmmo ? SurvivalManager.MaxStoredWeaponAmmo : survival.Inventory.MaxPerItem;
            int free = maxForPlayer - survival.Inventory.Get(playerItemId);
            if (free <= 0)
            {
                Notify("Mochila cheia!");
                return false;
            }
            int take = Math.Min(count, free);

            int removed;
            if (!storage.TryRemoveItem(itemId, take, out removed) || removed <= 0) return false;

            int before = survival.Inventory.Get(playerItemId);
            int actuallyAdded = isAmmo
                ? survival.Inventory.AddWithMaximum(playerItemId, removed, SurvivalManager.MaxStoredWeaponAmmo) - before
                : survival.Inventory.Add(playerItemId, removed) - before;
            if (actuallyAdded <= 0)
            {
                storage.TryAddItem(itemId, removed, out _);
                Notify("Mochila cheia!");
                return false;
            }
            if (actuallyAdded < removed)
                storage.TryAddItem(itemId, removed - actuallyAdded, out _);

            MarkDirty();
            Notify(InventoryLabels.DisplayName(playerItemId) + " x" + actuallyAdded + " retirado do veículo.");
            return true;
        }

        public bool TakeWeaponToPlayer(SurvivalManager survival, VehicleStorage storage, string weaponId)
        {
            if (storage.WeaponCount(weaponId) <= 0) return false;

            var playerInventory = survival.Inventory;
            var equippedIds = new List<string>();
            for (int i = 0; i < survival.EquipmentSlotsInstance.Count; i++)
            {
                var id = survival.EquipmentSlotsInstance.GetEquipped(i);
                if (!string.IsNullOrEmpty(id)) equippedIds.Add(id);
            }
            if (VehicleStoragePolicy.PlayerHasWeapon(weaponId, playerInventory.Counts, equippedIds))
            {
                Notify("Você já carrega esta arma!");
                return false;
            }

            if (!SurvivalManager.TryParseWeapon(weaponId, out _)) return false;
            if (!storage.TryRemoveWeaponById(weaponId, out var snapshot) || snapshot == null) return false;

            // Munição é compartilhada por calibre: retirar a arma move APENAS a arma.
            // Os stacks AMMO:<calibre> permanecem independentes no porta-malas.
            int beforeWeapon = playerInventory.Get(weaponId);
            playerInventory.Add(weaponId, 1);
            if (playerInventory.Get(weaponId) != beforeWeapon + 1)
            {
                storage.TryAddWeapon(snapshot, out _);
                return false;
            }

            // Preserva tint/acessórios para aplicar quando o jogador equipar a arma.
            survival.RestoreWeaponLoadout(weaponId, snapshot.TintIndex, snapshot.Components);

            MarkDirty();
            Notify("Arma retirada do veículo.");
            return true;
        }

        // ====================================================================
        // Integração com a garagem
        // ====================================================================

        public void BindToGarageSlot(int slotIndex, Vehicle veh)
        {
            if (veh == null || !veh.Exists()) return;
            var storage = GetOrCreateForVehicle(veh);
            if (storage == null) return;
            _garageStorageIdBySlot[slotIndex] = storage.StorageId;
            MarkDirty();
        }

        public void RestoreFromGarageSlot(int slotIndex, Vehicle veh, string fallbackStorageId = null)
        {
            if (veh == null || !veh.Exists()) return;
            string storageId = GetGarageSlotStorageId(slotIndex);
            if (string.IsNullOrEmpty(storageId))
                storageId = fallbackStorageId;
            if (string.IsNullOrEmpty(storageId)) return;

            VehicleStorage storage = null;
            if (!_byStorageId.TryGetValue(storageId, out storage))
            {
                storage = LoadStorageById(storageId);
                if (storage != null)
                    _byStorageId[storageId] = storage;
            }

            if (storage == null) return;
            _storages[veh.Handle] = storage;
            _garageStorageIdBySlot[slotIndex] = storage.StorageId;
            storage.ModelHash = (uint)veh.Model.Hash;
            storage.Plate = TryGetPlate(veh);
            var key = PlateModelKey(storage.Plate, storage.ModelHash);
            if (!string.IsNullOrEmpty(key))
                _plateModelToStorageId[key] = storage.StorageId;
            MarkDirty();
        }

        public void UnbindGarageSlot(int slotIndex)
        {
            _garageStorageIdBySlot.Remove(slotIndex);
        }

        private string GetGarageSlotStorageId(int slotIndex)
        {
            return _garageStorageIdBySlot.TryGetValue(slotIndex, out var id) ? id : null;
        }

        // ====================================================================
        // Persistencia
        // ====================================================================

        /// <summary>
        /// Salva IMEDIATAMENTE após cada mudança (ação discreta do jogador, nunca
        /// por frame), eliminando a janela de até 5 s em que um reloadscripts
        /// podia descartar itens recém-guardados antes do save periódico.
        /// </summary>
        private void MarkDirty()
        {
            _dirty = true;
            SaveAll();
        }

        public void TickSaveIfDirty(long nowMs)
        {
            if (!_dirty) return;
            if (GameClock.ElapsedMs(nowMs, _lastSaveMs) < SaveIntervalMs) return;
            SaveAll();
        }

        public void SaveAll()
        {
            if (string.IsNullOrEmpty(_savePath)) return;
            try
            {
                var text = VehicleStorageCompoundSave.Format(
                    _byStorageId,
                    _plateModelToStorageId,
                    _garageStorageIdBySlot);

                Core.SaveFiles.WriteAtomic(_savePath, text);
                _dirty = false;
                _lastSaveMs = Environment.TickCount;
                Logger.Info("Vehicle storages saved ({0} storages, {1} plate/model links, {2} garage links) -> {3}",
                    _byStorageId.Count, _plateModelToStorageId.Count, _garageStorageIdBySlot.Count, _savePath);
            }
            catch (Exception ex)
            {
                Logger.Warning("Vehicle storage save FAILED at {0}: {1}", _savePath, ex.Message);
            }
        }

        private void LoadAll()
        {
            if (string.IsNullOrEmpty(_savePath)) return;

            if (TryLoadFrom(Core.SaveFiles.TryReadText(_savePath, out var primary) ? primary : null))
                return;

            if (TryLoadFrom(Core.SaveFiles.TryReadBackupText(_savePath, out var backup) ? backup : null))
            {
                Logger.Warning("Vehicle storages loaded from .bak fallback.");
                return;
            }

            Logger.Debug("No valid vehicle storage save at {0}.", _savePath);
        }

        private bool TryLoadFrom(string text)
        {
            if (!VehicleStorageCompoundSave.TryParse(
                    text,
                    out var storages,
                    out var plateModelMap,
                    out var garageSlotMap))
                return false;

            foreach (var kv in storages)
            {
                NormalizeStorageAmmo(kv.Value);
                _byStorageId[kv.Key] = kv.Value;
            }
            foreach (var kv in plateModelMap)
            {
                string normalizedKey = NormalizePlateModelKey(kv.Key);
                _plateModelToStorageId[normalizedKey] = kv.Value;
            }
            foreach (var kv in garageSlotMap)
                _garageStorageIdBySlot[kv.Key] = kv.Value;

            Logger.Info("Vehicle storages loaded ({0} storages, {1} plate/model links, {2} garage links).",
                _byStorageId.Count, _plateModelToStorageId.Count, _garageStorageIdBySlot.Count);
            return true;
        }

        private static void NormalizeStorageAmmo(VehicleStorage storage)
        {
            if (storage == null) return;
            var toMigrate = new List<KeyValuePair<string, int>>();
            foreach (var stack in storage.Items)
            {
                if (stack == null || !VehicleStoragePolicy.IsAmmoId(stack.ItemId)) continue;
                string canonical = AmmoCaliberPolicy.NormalizeAmmoId(stack.ItemId);
                if (!string.Equals(stack.ItemId, canonical, StringComparison.OrdinalIgnoreCase))
                    toMigrate.Add(new KeyValuePair<string, int>(stack.ItemId, stack.Count));
            }
            foreach (var entry in toMigrate)
            {
                string canonical = AmmoCaliberPolicy.NormalizeAmmoId(entry.Key);
                if (storage.TryRemoveItem(entry.Key, entry.Value, out int removed) && removed > 0)
                    storage.TryAddItem(canonical, removed, out _);
            }
        }

        private static string PlateModelKey(string plate, uint modelHash)
        {
            string p = (plate ?? string.Empty).Trim().ToUpperInvariant();
            return p + "|" + modelHash;
        }

        private static string NormalizePlateModelKey(string key)
        {
            if (string.IsNullOrEmpty(key)) return string.Empty;
            int sep = key.LastIndexOf('|');
            if (sep < 0) return key.Trim();
            string plate = key.Substring(0, sep).Trim().ToUpperInvariant();
            string model = key.Substring(sep + 1).Trim();
            return plate + "|" + model;
        }

        private VehicleStorage LoadStorageById(string storageId)
        {
            return _byStorageId.TryGetValue(storageId, out var s) ? s : null;
        }

        // ====================================================================
        // Helpers
        // ====================================================================

        private static string TryGetPlate(Vehicle veh)
        {
            try { return (Function.Call<string>(Hash.GET_VEHICLE_NUMBER_PLATE_TEXT, veh) ?? string.Empty).Trim().ToUpperInvariant(); } catch { return string.Empty; }
        }

        private WeaponSnapshot CaptureWeaponLoadout(Ped player, WeaponHash hash, string weaponId)
        {
            try
            {
                int tint = -1;
                try { tint = Function.Call<int>(Hash.GET_PED_WEAPON_TINT_INDEX, player, (uint)hash); } catch { }
                var snap = new WeaponSnapshot { WeaponId = weaponId, TintIndex = tint };
                var weapon = player.Weapons[hash];
                if (tint < 0)
                {
                    try { snap.TintIndex = (int)weapon.Tint; } catch { }
                }
                var components = weapon.Components;
                for (int i = 0; i < components.Count; i++)
                {
                    var component = components[i];
                    if (component.Active)
                    {
                        uint componentHash = (uint)component.ComponentHash;
                        if (componentHash != 0 && !snap.Components.Contains(componentHash))
                            snap.Components.Add(componentHash);
                    }
                }
                return snap;
            }
            catch (Exception ex)
            {
                Logger.Warning("Could not capture attachments for {0}: {1}", weaponId, ex.Message);
                return null;
            }
        }

        private void ApplyWeaponLoadout(Ped player, WeaponHash hash, string weaponId, WeaponSnapshot snapshot)
        {
            if (snapshot == null) return;
            try
            {
                if (snapshot.TintIndex >= 0)
                {
                    try { Function.Call(Hash.SET_PED_WEAPON_TINT_INDEX, player, (uint)hash, snapshot.TintIndex); } catch { }
                }
                foreach (uint componentHash in snapshot.Components)
                {
                    if (componentHash == 0) continue;
                    try { Function.Call(Hash.GIVE_WEAPON_COMPONENT_TO_PED, player, (uint)hash, componentHash); } catch { }
                }
            }
            catch (Exception ex)
            {
                Logger.Warning("Could not restore attachments for {0}: {1}", weaponId, ex.Message);
            }
        }

        private void RestoreWeaponToPlayer(Ped player, SurvivalManager survival, string weaponId, WeaponSnapshot snapshot, int ammo, int equipSlotIndex)
        {
            if (!SurvivalManager.TryParseWeapon(weaponId, out var hash)) return;
            try
            {
                bool alreadyOwned = Function.Call<bool>(Hash.HAS_PED_GOT_WEAPON, player, (uint)hash, false);
                if (!alreadyOwned)
                    Function.Call(Hash.GIVE_WEAPON_TO_PED, player, (uint)hash, 0, false, true);
                Function.Call(Hash.SET_PED_AMMO, player, (uint)hash, ammo);
                ApplyWeaponLoadout(player, hash, weaponId, snapshot);
            }
            catch { }
            if (equipSlotIndex >= 0)
                survival.EquipmentSlotsInstance.EquipInSlot(equipSlotIndex, weaponId);
        }

        private void Notify(string message)
        {
            try { GTA.UI.Notification.Show(message); } catch { }
        }

    }
}
