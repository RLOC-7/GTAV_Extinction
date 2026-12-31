namespace Extinction.World
{
    /// <summary>
    /// Pure gasoline rules: drain math, empty/low thresholds, initial-tank
    /// rolls, refuel/siphon transfers and lockpick rolls. No game API;
    /// unit-testable. The <see cref="VehicleFuelManager"/> adapter applies
    /// these to live GTA vehicles.
    /// </summary>
    public static class FuelPolicy
    {
        public static bool NeedsFuel(FuelVehicleClass vc)
        {
            return vc != FuelVehicleClass.Unfueled;
        }

        public static double ClassMultiplier(FuelVehicleClass vc, FuelConfig cfg)
        {
            if (cfg == null) return 1.0;
            switch (vc)
            {
                case FuelVehicleClass.Moto: return cfg.MultMoto;
                case FuelVehicleClass.Truck: return cfg.MultTruck;
                case FuelVehicleClass.Offroad: return cfg.MultOffroad;
                case FuelVehicleClass.Heli: return cfg.MultHeli;
                case FuelVehicleClass.Plane: return cfg.MultPlane;
                case FuelVehicleClass.Boat: return cfg.MultBoat;
                case FuelVehicleClass.Unfueled: return 0.0;
                default: return cfg.MultCar;
            }
        }

        /// <summary>Fuel units drained per second at the given speed.</summary>
        public static double DrainPerSec(double speedMps, FuelVehicleClass vc, FuelConfig cfg)
        {
            if (cfg == null || !NeedsFuel(vc)) return 0.0;
            if (speedMps < 0) speedMps = 0;
            return (cfg.DrainIdlePerSec + speedMps * cfg.DrainPerMps) * ClassMultiplier(vc, cfg);
        }

        public static double Clamp(double fuel, FuelConfig cfg)
        {
            double cap = cfg != null ? cfg.TankCapacity : 100.0;
            if (fuel < 0) return 0;
            if (fuel > cap) return cap;
            return fuel;
        }

        public static bool IsEmpty(double fuel)
        {
            return fuel <= 0.0;
        }

        public static bool IsLow(double fuel, FuelConfig cfg)
        {
            if (cfg == null) return false;
            return fuel > 0.0 && fuel <= cfg.TankCapacity * cfg.LowWarnPct / 100.0;
        }

        /// <summary>Initial tank for a fresh wreck (roll 0..1 from the spawner RNG).</summary>
        public static double RollInitialFuel(double roll, double min, double max)
        {
            if (max < min) { double t = min; min = max; max = t; }
            if (roll < 0) roll = 0;
            if (roll > 1) roll = 1;
            return min + roll * (max - min);
        }

        /// <summary>How much fuel actually enters the tank from one jerrycan.</summary>
        public static double RefuelAmount(double current, FuelConfig cfg)
        {
            if (cfg == null) return 0.0;
            double room = cfg.TankCapacity - current;
            if (room <= 0) return 0.0;
            return room < cfg.JerryCanLiters ? room : cfg.JerryCanLiters;
        }

        /// <summary>How much fuel a siphon takes from the donor.</summary>
        public static double SiphonAmount(double donorFuel, FuelConfig cfg)
        {
            if (cfg == null || donorFuel <= 0) return 0.0;
            return donorFuel < cfg.SiphonUnits ? donorFuel : cfg.SiphonUnits;
        }

        public static bool UnlockSuccess(double roll, double chance)
        {
            if (chance <= 0) return false;
            if (chance >= 1) return true;
            return roll < chance;
        }

        /// <summary>
        /// True when a GTA VehicleLockStatus raw value represents a locked vehicle.
        /// Both None (0) and Unlocked (1) are treated as accessible/unlocked so
        /// normal spawned and trainer vehicles can always be refueled.
        /// </summary>
        public static bool IsVehicleLocked(int lockStatus)
        {
            return lockStatus != 0 && lockStatus != 1;
        }

        public const int PetrolCanUnitsPerLiter = 45;
        public const int MaxPetrolCanUnits = 4500;

        /// <summary>
        /// Calculates how much vehicle fuel (liters) can be transferred from a
        /// GTA PetrolCan (WEAPON_PETROLCAN, 0..4500 units) and how many units
        /// are consumed from it, capped by tank room and cfg.JerryCanLiters.
        /// </summary>
        public static double PetrolCanTransfer(
            double currentFuel,
            int availableUnits,
            FuelConfig cfg,
            out int unitsConsumed)
        {
            unitsConsumed = 0;
            if (cfg == null || availableUnits <= 0) return 0.0;
            double maxFuelStep = RefuelAmount(currentFuel, cfg);
            if (maxFuelStep <= 0.0) return 0.0;

            double maxFromUnits = availableUnits / (double)PetrolCanUnitsPerLiter;
            double added = maxFuelStep < maxFromUnits ? maxFuelStep : maxFromUnits;
            if (added <= 0.0) return 0.0;

            unitsConsumed = (int)System.Math.Ceiling(added * PetrolCanUnitsPerLiter);
            if (unitsConsumed > availableUnits) unitsConsumed = availableUnits;
            if (unitsConsumed <= 0) return 0.0;
            return added;
        }

        /// <summary>
        /// Interaction radius (center-to-player) for refueling/siphoning/unlocking.
        /// Larger vehicles (trucks, helis, planes, boats) need a wider radius
        /// because their center point sits farther from where the player stands.
        /// </summary>
        public static float InteractRadiusFor(FuelVehicleClass vc)
        {
            switch (vc)
            {
                case FuelVehicleClass.Heli:
                case FuelVehicleClass.Plane:
                case FuelVehicleClass.Boat:
                case FuelVehicleClass.Truck:
                    return 7.5f;
                default:
                    return 4.5f;
            }
        }
    }
}
