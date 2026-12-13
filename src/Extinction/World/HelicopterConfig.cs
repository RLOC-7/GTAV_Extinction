namespace Extinction.World
{
    public sealed class HelicopterConfig
    {
        public float RingMin = 200f;
        public float RingMax = 300f;
        public float Altitude = 120f;
        public float Speed = 25f;
        public long LifeMs = 90000;
        public long NoiseIntervalMs = 5000;
        public float NoiseRadius = 120f;
        public float DespawnDistance = 2000f;
        public long WreckLifeMs = 600000;
        public float WreckSpotRadius = 4f;
        public string WreckLootTable = "Military";
        // Wreck defense + loot: guards make the crash worth fighting for,
        // rolls/bonus mirror the supply drop, modded chance gives bonus
        // weapons a suppressor (or tint fallback).
        public int GuardCount = 3;
        public float GuardLeashM = 25f;
        public int WreckRolls = 2;
        public int WreckBonusWeapons = 1;
        public double ModdedChance = 0.35;
        // Fase C sensorial ([Event.Helicopter]). Defaults reproduce legacy.
        public string Model = "BUZZARD";
        public string PilotModel = "S_M_M_PILOT_01";
        public float CrashNoiseRadius = 150f;
        public string CrashBlipSprite = "Dead";
        public string CrashBlipColor = "Red";
        public string CrashBlipName = "Queda de helicoptero";
        public string NotifyRecon = "Helicoptero de reconhecimento!";
        public string NotifyCrash = "Helicoptero caiu! Vasculhe os destrocos!";
    }
}
