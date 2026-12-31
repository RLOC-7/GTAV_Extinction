using System;
using GTA;
using GTA.Math;

namespace Extinction.RotaVHud
{
    /// <summary>
    /// Snapshot de localização da entidade: cidade, zona, rua, bússola, heading,
    /// posição, waypoint e distância.
    /// </summary>
    public struct LocationSnapshot
    {
        public string City;
        public string Zone;
        public string Street;
        public string Compass;
        public int HeadingDeg;
        public Vector3 Position;
        public bool HasWaypoint;
        public string WaypointDistanceText;
    }

    /// <summary>
    /// Provedor de localização para o HUD RotaV. Sem dependência de estado
    /// mutável — recebe a entidade e retorna um snapshot imutável.
    /// </summary>
    public static class LocationProvider
    {
        private static readonly string[] Directions = { "N", "NE", "L", "SE", "S", "SO", "O", "NO" };

        public static LocationSnapshot Sample(Entity entity, bool useMph)
        {
            Vector3 pos = entity.Position;
            int headingDeg = (int)((360f - entity.Heading) % 360f);
            bool hasWp = Game.IsWaypointActive;
            string wpDist = "";

            if (hasWp)
            {
                float dist = pos.DistanceTo(GTA.World.WaypointPosition);
                wpDist = useMph
                    ? $"{dist / 1609.34f:0.0} mi"
                    : (dist >= 1000f ? $"{dist / 1000f:0.0} km" : $"{(int)dist} m");
            }

            return new LocationSnapshot
            {
                City = ResolveCity(pos),
                Zone = GTA.World.GetZoneLocalizedName(pos),
                Street = GTA.World.GetStreetName(pos),
                Compass = RotaVHudPolicy.Compass(headingDeg),
                HeadingDeg = headingDeg,
                Position = pos,
                HasWaypoint = hasWp,
                WaypointDistanceText = wpDist
            };
        }

        private static string ResolveCity(Vector3 pos)
        {
            return RotaVHudPolicy.ResolveCity(pos.X, pos.Y);
        }
    }
}
