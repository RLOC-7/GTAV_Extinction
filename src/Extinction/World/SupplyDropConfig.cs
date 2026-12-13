namespace Extinction.World
{
    public sealed class SupplyDropConfig
    {
        public float RingMin = 250f;
        public float RingMax = 600f;
        public float SkyHeight = 60f;
        public long FallMs = 8000;
        public float SpotRadius = 4f;
        public long SpotLifeMs = 1800000;
        public long FlareIntervalMs = 25000;
        public long WarnBeforeMs = 60000;
        public int GuardCount = 6;
        public int HostileMin = 2;
        public int HostileMax = 3;
        public double MedicalWeight = 0.15;
        public double BaseWeight = 0.25;
        public int DropRolls = 4;
        public double ModdedChance = 0.35;
        public int DropWeaponMin = 3;
        public int DropWeaponMax = 5;
        public string PlaneModel = "TITAN";
        public float FlybyDistance = 2500f;
        public float FlybySpeed = 60f;
        public float FlybyAltitude = 150f;
        // Terrain following: floor above ground kept under the flight path.
        public float FlyClearanceM = 80f;
        public float ReleaseRadius = 40f;
        public double ReleaseDamp = 0.15;
        public long FlybyTimeoutMs = 150000;
        public long StreamGraceMs = 5000;
        public float Gravity = 9.8f;
        public float TerminalVelocity = 8f;
        public long ChuteDelayMs = 1500;
        // Anti-tunnel: max vertical meters per physics step when close to
        // the ground (hillsides rise between probes otherwise).
        public float MaxFallStepM = 4f;
        public float WindX;
        public float WindY;
        public bool Smoke = true;
        public string SmokeAsset = "core";
        public string SmokeEffect = "exp_grd_flare";
        public float HostileRadius = 145f;
        public float CrateBlipRadius = 50f;
        public bool SniperFirst = true;
        public bool EscapeVehicle = true;
        // Airdrop militar (Fase 1): gates de distância, Jeep único,
        // flyby chaveável e anúncio em 2 fases. Defaults reproduzem o
        // comportamento legado até a Fase 2 ativar o flyby por local fixo.
        public bool FlybyEnabled = true;
        public float AircraftTriggerDistance = 500f;
        public float ZoneRadius = 200f;
        public string JeepModel = "MESA3";
        // Release robustness: streaming often succeeds seconds later, so a
        // failed crate spawn retries (spaced) inside a window before abort.
        public int ReleaseRetryMax = 4;
        public long ReleaseRetryEveryMs = 15000;
        public long ReleaseRetryWindowMs = 60000;
        // Kinematic flyby safety: release ignores a plane farther than this
        // from the target (lost/stalled outside streaming) and drops over
        // the announced point instead.
        public float ReleaseClampM = 300f;
        // Fixed-location band around the requester: keeps plane/crate/guards
        // near the streaming bubble. Empty band falls back to the legacy ring.
        public float LocateMinM = 400f;
        public float LocateMaxM = 2500f;
        // Landing flatness: max height spread over 8m samples.
        public float MaxSlopeDz = 3f;
        // Drop guards give up chasing beyond this from their post (0 = off).
        public float GuardLeashM = 40f;
        // Staged evacuation on expiry: surviving guards drive the Jeep away
        // instead of being deleted in front of the player.
        public float EvacDriveM = 400f;
        public float EvacFinishM = 350f;
        public long EvacTimeoutMs = 60000;
        // Fase C sensorial ([Event.SupplyDrop]). NotifyPlaced formats {0}
        // with the tier label. Defaults reproduce the legacy texts.
        public string BlipColorName = "Yellow";
        public string CrateBlipSprite = "CrateDrop";
        public string NotifyPlaced = "Suprimentos {0} pousaram! Ver fumaça amarela!";
        public string NotifyNoSite = "Drop falhou: sem local!";
        public string NotifyFailed = "Drop falhou: sem caixa!";
        public string NotifyLaunched = "Caixa lancada! Observe a fumaca!";
        public string NotifyLanded = "Caixa no solo! Corra!";
        public string NotifyEmptied = "Caixa esvaziada!";
        public string NotifyExpiring = "Sinal do drop se apagando!";
        public string NotifyHostileZone = "Zona hostil! Os guardas atiram!";
        public string NotifyHostiles = "Hostis vindo roubar o drop!";
        public string NotifyAnnounced = "Aviao militar rumo a {0}! Prepare-se!";
        public string NotifyExpired = "Os militares evacuaram os suprimentos.";
    }
}
