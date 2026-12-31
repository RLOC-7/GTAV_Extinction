using System;
using System.Collections.Generic;

namespace Extinction.Vehicles
{
    /// <summary>
    /// Regras puras de transferência entre o inventário do jogador e o
    /// inventário do veículo. Sem GTA; totalmente unit-testable.
    /// </summary>
    public static class VehicleStoragePolicy
    {
        /// <summary>Chave usada para munição de uma arma.</summary>
        public static string AmmoId(string weaponId) => "AMMO:" + weaponId;

        /// <summary>Verifica se o ID é uma arma.</summary>
        public static bool IsWeaponId(string id) =>
            !string.IsNullOrEmpty(id) && id.StartsWith("WEAPON_", StringComparison.OrdinalIgnoreCase);

        /// <summary>Verifica se o ID é munição.</summary>
        public static bool IsAmmoId(string id) =>
            !string.IsNullOrEmpty(id) && id.StartsWith("AMMO:", StringComparison.OrdinalIgnoreCase);

        /// <summary>Extrai o ID da arma a partir de uma chave de munição.</summary>
        public static string WeaponIdFromAmmo(string ammoId)
        {
            if (!IsAmmoId(ammoId)) return null;
            return ammoId.Substring(5);
        }

        /// <summary>
        /// Calcula quantos slots um item ocuparia no veículo.
        /// Armas: 1 slot por instância. Itens: ceil(qty / MaxItemStack) pilhas.
        /// Munição: ceil(qty / MaxAmmoStack) pilhas.
        /// </summary>
        public static int SlotsNeededForItem(string itemId, int count, int currentItemStacks, int currentWeapons)
        {
            if (IsWeaponId(itemId)) return 1; // cada arma = 1 slot
            if (count <= 0) return 0;
            int maxStack = IsAmmoId(itemId)
                ? VehicleStorage.MaxAmmoStack
                : VehicleStorage.MaxItemStack;
            int stacks = (int)Math.Ceiling((double)count / maxStack);
            // Pilhas existentes deste item já contam nos slots; só as novas adicionam.
            // currentItemStacks = número de pilhas distintas já no veículo para este itemId.
            int additionalStacks = Math.Max(0, stacks - currentItemStacks);
            return additionalStacks;
        }

        /// <summary>
        /// Verifica se há espaço livre no veículo para adicionar os itens/armas informados.
        /// </summary>
        public static bool HasSpace(VehicleStorage storage, string itemId, int count)
        {
            if (storage == null) return false;
            int maxStack = IsAmmoId(itemId)
                ? VehicleStorage.MaxAmmoStack
                : VehicleStorage.MaxItemStack;
            int needed = IsWeaponId(itemId)
                ? 1
                : (int)Math.Ceiling((double)Math.Max(0, count) / maxStack);
            // Para itens já existentes, parte pode caber nas pilhas atuais sem novo slot.
            if (!IsWeaponId(itemId) && count > 0)
            {
                int currentStacksForItem = 0;
                int currentQtyForItem = 0;
                foreach (var s in storage.Items)
                {
                    if (string.Equals(s.ItemId, itemId, StringComparison.OrdinalIgnoreCase))
                    {
                        currentStacksForItem++;
                        currentQtyForItem += s.Count;
                    }
                }
                int totalQty = currentQtyForItem + count;
                int totalStacksNeeded = (int)Math.Ceiling((double)totalQty / maxStack);
                needed = Math.Max(0, totalStacksNeeded - currentStacksForItem);
            }
            return storage.UsedSlots + needed <= VehicleStorage.MaxSlots;
        }

        /// <summary>
        /// Resolve a quantidade final de uma transferencia a partir do texto digitado,
        /// garantindo 1..available nunca excede o disponivel nem deleta itens a mais.
        /// Texto vazio significa 1 (padrao). Valores acima do disponivel sao limitados.
        /// </summary>
        public static int ResolveTransferQuantity(string input, int available)
        {
            if (available <= 0) return 0;
            if (string.IsNullOrEmpty(input)) return 1;
            if (!int.TryParse(input, out int parsed) || parsed <= 0) return 1;
            return Math.Min(parsed, available);
        }

        /// <summary>
        /// Verifica se um veículo está destruído e não pode ter o inventário
        /// acessado. Bloqueia veículos inexistentes, mortos (explodidos), com
        /// motor totalmente destruído (&lt;= -1000) ou carcaças zeradas.
        /// </summary>
        public static bool IsVehicleDestroyed(bool exists, bool isDead, float engineHealth, float bodyHealth)
        {
            if (!exists || isDead) return true;
            if (engineHealth <= -1000f) return true;
            if (bodyHealth <= 0f && engineHealth <= 0f) return true;
            return false;
        }

        /// <summary>
        /// Verifica se o jogador já carrega a mesma arma (equipada ou no inventário).
        /// Usado para aplicar a regra de bloqueio ao retirar armas do veículo.
        /// </summary>
        public static bool PlayerHasWeapon(string weaponId, IReadOnlyDictionary<string, int> playerInventory, IEnumerable<string> equippedWeaponIds)
        {
            if (string.IsNullOrEmpty(weaponId)) return false;
            if (playerInventory != null && playerInventory.ContainsKey(weaponId)) return true;
            if (equippedWeaponIds != null)
                foreach (var id in equippedWeaponIds)
                    if (string.Equals(id, weaponId, StringComparison.OrdinalIgnoreCase)) return true;
            return false;
        }
    }
}
