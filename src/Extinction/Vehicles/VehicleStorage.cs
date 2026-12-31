using System;
using System.Collections.Generic;
using System.Linq;

namespace Extinction.Vehicles
{
    /// <summary>
    /// Inventário de um veículo: 1000 slots totais, sem limite de peso,
    /// armas como instâncias únicas (tint + acessórios), itens e munições
    /// empilhados por tipo. Puro e unit-testable (sem GTA).
    ///
    /// Regras:
    ///  - 1000 slots no total (itens + armas compartilham o mesmo limite).
    ///  - Sem limite de peso.
    ///  - Armas e munições são grupos separados (arma = WEAPON_*, munição = AMMO:*).
    ///  - Cada instância de arma ocupa 1 slot e guarda tint + componentes.
    ///  - Itens comuns empilham até MaxItemStack por pilha; pilhas extras
    ///    consomem slots adicionais.
    /// </summary>
    public sealed class VehicleStorage
    {
        public const int MaxSlots = 1000;
        public const int MaxItemStack = 99;
        public const int MaxAmmoStack = 9999;

        public string StorageId { get; }
        public uint ModelHash { get; set; }
        public string ModelName { get; set; } = string.Empty;
        public string Plate { get; set; } = string.Empty;

        // Itens comuns e munição: pilhas por itemId.
        private readonly List<ItemStack> _items = new List<ItemStack>();
        // Armas: cada instância é única (mesmo WeaponId pode aparecer várias vezes com acessórios diferentes).
        private readonly List<WeaponSnapshot> _weapons = new List<WeaponSnapshot>();

        public int UsedSlots => _items.Count + _weapons.Count;
        public int FreeSlots => MaxSlots - UsedSlots;
        public bool IsFull => UsedSlots >= MaxSlots;
        public int Version { get; private set; }

        public VehicleStorage(string storageId = null)
        {
            StorageId = storageId ?? Guid.NewGuid().ToString("N");
        }

        public IReadOnlyList<ItemStack> Items => _items;
        public IReadOnlyList<WeaponSnapshot> Weapons => _weapons;

        // ====================================================================
        // Itens comuns / munição
        // ====================================================================

        /// <summary>
        /// Tenta adicionar itens (não-armas). Preenche pilhas existentes e,
        /// se houver sobra, cria novas pilhas (cada nova pilha consome 1 slot).
        /// Retorna a quantidade efetivamente adicionada.
        /// </summary>
        public bool TryAddItem(string itemId, int count, out int added)
        {
            added = 0;
            if (string.IsNullOrEmpty(itemId) || count <= 0) return false;
            if (itemId.StartsWith("WEAPON_", StringComparison.OrdinalIgnoreCase))
                return TryAddWeapon(new WeaponSnapshot { WeaponId = itemId.ToUpperInvariant() }, out added);

            int remaining = count;

            int maxStack = VehicleStoragePolicy.IsAmmoId(itemId)
                ? VehicleStorage.MaxAmmoStack
                : VehicleStorage.MaxItemStack;

            // 1) Preencher pilhas existentes deste item (até maxStack cada).
            foreach (var stack in _items.Where(s => string.Equals(s.ItemId, itemId, StringComparison.OrdinalIgnoreCase)).ToList())
            {
                if (remaining <= 0) break;
                int space = maxStack - stack.Count;
                if (space > 0)
                {
                    int add = Math.Min(space, remaining);
                    stack.Count += add;
                    remaining -= add;
                    added += add;
                    Version++;
                }
            }

            // 2) Criar novas pilhas para o restante (cada uma consome 1 slot).
            while (remaining > 0)
            {
                if (IsFull) break;
                int add = Math.Min(maxStack, remaining);
                _items.Add(new ItemStack { ItemId = itemId, Count = add });
                remaining -= add;
                added += add;
                Version++;
            }

            return added > 0;
        }

        /// <summary>
        /// Tenta remover itens (não-armas). Remove de pilhas existentes.
        /// Retorna a quantidade efetivamente removida.
        /// </summary>
        public bool TryRemoveItem(string itemId, int count, out int removed)
        {
            removed = 0;
            if (string.IsNullOrEmpty(itemId) || count <= 0) return false;
            if (!_items.Any(s => string.Equals(s.ItemId, itemId, StringComparison.OrdinalIgnoreCase) && s.Count > 0))
                return false;

            int remaining = count;
            for (int i = _items.Count - 1; i >= 0 && remaining > 0; i--)
            {
                var stack = _items[i];
                if (!string.Equals(stack.ItemId, itemId, StringComparison.OrdinalIgnoreCase) || stack.Count <= 0)
                    continue;
                int take = Math.Min(remaining, stack.Count);
                stack.Count -= take;
                remaining -= take;
                removed += take;
                Version++;
                if (stack.Count <= 0)
                    _items.RemoveAt(i);
            }

            return removed > 0;
        }

        public int GetItemCount(string itemId)
        {
            if (string.IsNullOrEmpty(itemId)) return 0;
            int total = 0;
            foreach (var stack in _items)
                if (string.Equals(stack.ItemId, itemId, StringComparison.OrdinalIgnoreCase))
                    total += stack.Count;
            return total;
        }

        public bool HasItem(string itemId)
        {
            return GetItemCount(itemId) > 0;
        }

        // ====================================================================
        // Armas (instâncias únicas)
        // ====================================================================

        /// <summary>
        /// Adiciona uma instância de arma (1 slot). Retorna true se coube.
        /// </summary>
        public bool TryAddWeapon(WeaponSnapshot weapon, out int slotIndex)
        {
            slotIndex = -1;
            if (weapon == null || string.IsNullOrEmpty(weapon.WeaponId)) return false;
            if (IsFull) return false;

            var clone = weapon.Clone();
            if (string.IsNullOrEmpty(clone.WeaponId)) clone.WeaponId = "WEAPON_UNKNOWN";
            slotIndex = _weapons.Count;
            _weapons.Add(clone);
            Version++;
            return true;
        }

        /// <summary>
        /// Remove a arma pelo índice. Retorna a snapshot removida.
        /// </summary>
        public bool TryRemoveWeapon(int weaponIndex, out WeaponSnapshot removed)
        {
            removed = null;
            if (weaponIndex < 0 || weaponIndex >= _weapons.Count) return false;
            removed = _weapons[weaponIndex];
            _weapons.RemoveAt(weaponIndex);
            Version++;
            return true;
        }

        /// <summary>
        /// Remove a primeira arma com o ID informado. Retorna a snapshot removida.
        /// </summary>
        public bool TryRemoveWeaponById(string weaponId, out WeaponSnapshot removed)
        {
            removed = null;
            if (string.IsNullOrEmpty(weaponId)) return false;
            for (int i = 0; i < _weapons.Count; i++)
            {
                if (string.Equals(_weapons[i].WeaponId, weaponId, StringComparison.OrdinalIgnoreCase))
                {
                    removed = _weapons[i];
                    _weapons.RemoveAt(i);
                    Version++;
                    return true;
                }
            }
            return false;
        }

        public bool HasWeapon(string weaponId)
        {
            return _weapons.Any(w => string.Equals(w.WeaponId, weaponId, StringComparison.OrdinalIgnoreCase));
        }

        public int WeaponCount(string weaponId)
        {
            if (string.IsNullOrEmpty(weaponId)) return 0;
            int n = 0;
            foreach (var w in _weapons)
                if (string.Equals(w.WeaponId, weaponId, StringComparison.OrdinalIgnoreCase)) n++;
            return n;
        }

        // ====================================================================
        // Utilitários
        // ====================================================================

        public void Clear()
        {
            _items.Clear();
            _weapons.Clear();
            Version++;
        }

        public bool IsEmpty => UsedSlots == 0;

        public string SnapshotSummary()
        {
            return $"Items={_items.Count} pilhas, Weapons={_weapons.Count}, Usado={UsedSlots}/{MaxSlots}";
        }
    }
}
