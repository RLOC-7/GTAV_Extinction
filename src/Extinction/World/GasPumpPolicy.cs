using System;
using System.Collections.Generic;
using System.Globalization;
using Extinction.Core;

namespace Extinction.World
{
    /// <summary>
    /// Pure rules for siphoning and refilling jerrycans/bottles from gas
    /// station pumps in the world. Tracks remaining liters per pump position
    /// deterministically with no GTA runtime calls.
    /// </summary>
    public static class GasPumpPolicy
    {
        public const float PumpInteractRadius = 3.2f;
        public const double DefaultPumpReserveLiters = 105.0;

        public static readonly string[] PumpModelNames =
        {
            "prop_gas_pump_1a",
            "prop_gas_pump_1b",
            "prop_gas_pump_1c",
            "prop_gas_pump_1d",
            "prop_gas_pump_old2",
            "prop_gas_pump_old3",
            "prop_vintage_pump",
            "prop_gas_pump_01"
        };

        public static string PumpKey(WorldPosition pos)
        {
            int rx = (int)Math.Round(pos.X);
            int ry = (int)Math.Round(pos.Y);
            return rx.ToString(CultureInfo.InvariantCulture) + "," + ry.ToString(CultureInfo.InvariantCulture);
        }

        public static double GetReserve(IDictionary<string, double> reserves, string key, double defaultReserve = DefaultPumpReserveLiters)
        {
            if (reserves == null || string.IsNullOrEmpty(key)) return Math.Max(0.0, defaultReserve);
            return reserves.TryGetValue(key, out var val) ? Math.Max(0.0, val) : Math.Max(0.0, defaultReserve);
        }

        public static bool TryDraw(
            IDictionary<string, double> reserves,
            string key,
            double requestedLiters,
            out double drawnLiters,
            out double remainingAfter,
            double defaultReserve = DefaultPumpReserveLiters)
        {
            drawnLiters = 0.0;
            remainingAfter = 0.0;
            if (reserves == null || string.IsNullOrEmpty(key) || requestedLiters <= 0.0) return false;

            double current = GetReserve(reserves, key, defaultReserve);
            if (current <= 0.0)
            {
                reserves[key] = 0.0;
                return false;
            }

            drawnLiters = current < requestedLiters ? current : requestedLiters;
            remainingAfter = Math.Max(0.0, current - drawnLiters);
            reserves[key] = remainingAfter;
            return drawnLiters > 0.0;
        }
    }
}
