using System;
using System.Collections.Generic;
using System.Globalization;

namespace Extinction.Vehicles
{
    /// <summary>
    /// Captura pura de uma instância de arma: ID da arma, acabamento (tint)
    /// e componentes (acessórios) ativos. Sem dependência de GTA; usado para
    /// guardar armas no inventário do veículo preservando acessórios.
    /// </summary>
    public sealed class WeaponSnapshot
    {
        public string WeaponId = string.Empty;
        public int TintIndex = -1;
        public List<uint> Components = new List<uint>();

        public WeaponSnapshot Clone()
        {
            return new WeaponSnapshot
            {
                WeaponId = WeaponId,
                TintIndex = TintIndex,
                Components = new List<uint>(Components)
            };
        }

        public override string ToString()
        {
            return $"{WeaponId} (tint={TintIndex}, components={Components.Count})";
        }

        /// <summary>Serializa para uma linha de INI: WeaponId|Tint|c1,c2,...</summary>
        public string Serialize()
        {
            var sb = new System.Text.StringBuilder();
            sb.Append(WeaponId).Append('|').Append(TintIndex.ToString(CultureInfo.InvariantCulture));
            if (Components.Count > 0)
            {
                sb.Append('|');
                bool first = true;
                foreach (var c in Components)
                {
                    if (!first) sb.Append(',');
                    sb.Append(c.ToString(CultureInfo.InvariantCulture));
                    first = false;
                }
            }
            return sb.ToString();
        }

        /// <summary>Deserializa uma linha de INI. Retorna null se inválida.</summary>
        public static bool TryDeserialize(string line, out WeaponSnapshot snapshot)
        {
            snapshot = null;
            if (string.IsNullOrWhiteSpace(line)) return false;
            var parts = line.Split('|');
            if (parts.Length < 2) return false;
            if (string.IsNullOrEmpty(parts[0])) return false;
            if (!int.TryParse(parts[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out var tint)) return false;

            var snap = new WeaponSnapshot { WeaponId = parts[0], TintIndex = tint };
            if (parts.Length >= 3 && !string.IsNullOrEmpty(parts[2]))
            {
                foreach (var raw in parts[2].Split(','))
                {
                    if (uint.TryParse(raw, NumberStyles.Integer, CultureInfo.InvariantCulture, out var comp) && comp != 0)
                        snap.Components.Add(comp);
                }
            }
            snapshot = snap;
            return true;
        }
    }
}
