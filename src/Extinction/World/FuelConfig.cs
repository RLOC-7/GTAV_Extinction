namespace Extinction.World
{
    /// <summary>
    /// Fuel-needing vehicle buckets. Deliberately GTA-free: the game adapter
    /// maps <c>GTA.VehicleType</c> onto this enum, keeping the drain math
    /// unit-testable. <see cref="Unfueled"/> covers bicycles and anything
    /// else that runs without gasoline.
    /// </summary>
    public enum FuelVehicleClass
    {
        Car,
        Moto,
        Truck,
        Offroad,
        Heli,
        Plane,
        Boat,
        Unfueled
    }

    /// <summary>
    /// Pure tuning for the gasoline system (<c>[Fuel]</c> section).
    /// Fuel is measured in GTA fuel units (0..TankCapacity, default 100).
    /// No game API; unit-testable.
    /// </summary>
    public sealed class FuelConfig
    {
        public bool Enabled = true;
        public double TankCapacity = 100.0;
        public double DrainIdlePerSec = 0.03;
        public double DrainPerMps = 0.005;
        public double MultCar = 1.0;
        public double MultMoto = 0.6;
        public double MultTruck = 1.4;
        public double MultOffroad = 1.1;
        public double MultHeli = 2.5;
        public double MultPlane = 2.0;
        public double MultBoat = 1.5;
        public double LowWarnPct = 20.0;
        public double JerryCanLiters = 25.0;
        public double SiphonUnits = 10.0;
        public double UnlockChance = 0.6;
        public double AlarmNoiseRadius = 80.0;
    }
}
