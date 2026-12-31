using System;
using System.Globalization;

namespace Extinction.Vehicles
{
    /// <summary>
    /// Uma pilha de um item não-arma no inventário do veículo.
    /// Cada pilha ocupa 1 slot dos 1000 disponíveis.
    /// </summary>
    public sealed class ItemStack
    {
        public string ItemId = string.Empty;
        public int Count;

        public override string ToString() => $"{ItemId} x{Count}";
    }
}
