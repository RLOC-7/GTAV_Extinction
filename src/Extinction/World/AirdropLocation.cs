using Extinction.Core;

namespace Extinction.World
{
    /// <summary>
    /// Fixed drop point from [Airdrop.*]. Pure data, no game API.
    /// </summary>
    public struct AirdropLocation
    {
        public string Name;
        public WorldPosition Position;
        public float Heading;
        public float DropRadius;
        public float AircraftHeading;
    }
}
