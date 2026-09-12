namespace Extinction.World
{
    public sealed class SupplyDropConfig
    {
        public float RingMin = 80f;
        public float RingMax = 150f;
        public float SkyHeight = 60f;
        public long FallMs = 8000;
        public float SpotRadius = 4f;
        public long SpotLifeMs = 600000;
        public long FlareIntervalMs = 25000;
        public long WarnBeforeMs = 60000;
        public int GuardCount = 6;
        public int HostileMin = 2;
        public int HostileMax = 3;
        public double MedicalWeight = 0.15;
        public double BaseWeight = 0.25;
        public int DropRolls = 4;
        public int DropWeaponMin = 3;
        public int DropWeaponMax = 5;
        public string PlaneModel = "TITAN";
        public float FlybyDistance = 500f;
        public float FlybySpeed = 60f;
        public float FlybyAltitude = 150f;
        public float ReleaseRadius = 40f;
        public double ReleaseDamp = 0.15;
        public long FlybyTimeoutMs = 90000;
        public long StreamGraceMs = 5000;
        public float Gravity = 9.8f;
        public float TerminalVelocity = 8f;
        public long ChuteDelayMs = 1500;
        public float WindX;
        public float WindY;
        public bool Smoke = true;
        public string SmokeAsset = "core";
        public string SmokeEffect = "exp_grd_flare";
        public float HostileRadius = 145f;
        public float CrateBlipRadius = 50f;
        public bool SniperFirst = true;
        public bool EscapeVehicle = true;
    }
}
