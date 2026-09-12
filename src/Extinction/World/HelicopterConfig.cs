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
    }
}
