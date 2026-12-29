using System;
using Extinction.Core;

namespace Extinction.World
{
    /// <summary>
    /// Fase B2: tunable knobs for the military convoy event ([Event.Convoy]).
    /// Detection/blip/waypoint/escape/life knobs stay as flat Convoy* keys in
    /// [Events]; only the new immersive knobs live here. Loadout holds weapon
    /// names (WEAPON_*); empty keeps the legacy Carbine/CombatMG/Assault set.
    /// Routes whitelists route indexes from Routes(); empty means all.
    /// Defaults reproduce the legacy hardcoded behavior.
    /// </summary>
    public sealed class ConvoyConfig
    {
        public string[] Models = new[] { "CRUSADER", "BARRACKS", "CRUSADER", "CRUSADER" };
        public string CrewModel = "S_M_M_MARINE_01";
        public int CrewPerVehicle = 2;
        public float Speed = 20f;
        public float FormationSpacing = 18f;
        public string[] Loadout = new string[0];
        public int Ammo = 300;
        public int[] Routes = new int[0];
        public long CombatRetaskMs = 5000;
        public float CargoBlastNoiseRadius = 150f;
        // Fase C sensorial. NotifySighted formats {0} with the region name.
        public string BlipColor = "Red";
        public string BlipName = "Comboio militar";
        public string NotifySighted = "Comboio militar avistado na região: {0}";
        public string NotifyAlert = "Comboio em alerta!";
        public string NotifyCargo = "Caminhão destruído! Carga exposta.";
        public string NotifyEscaped = "O comboio escapou da região.";
        // Logica hostil compartilhada (lida no init pelo adapter).
        public bool HostileBlipEnabled = true;
        public float HostileDeleteRangeM = HostileMotorizedPolicy.DefaultConvoyDeleteRangeM;
        public int HostilePedGroupMax = HostileMotorizedPolicy.DefaultPedGroupMax;
    }

    /// <summary>
    /// Pure rules and pre-configured routes for the military convoy event:
    /// waypoint advance, arrival, escape and formation slots. Routes use
    /// known-good coordinates (same anchors as zones/hunt spots) and the
    /// drivers path them via navmesh. No game API; unit-testable.
    /// </summary>
    public static class ConvoyRoutePolicy
    {
        /// <summary>Formation slot behind the leader along the route direction.</summary>
        public static WorldPosition FormationSlot(WorldPosition start, float dirX, float dirY, int index, float spacingM)
        {
            float len = (float)Math.Sqrt(dirX * dirX + dirY * dirY);
            if (len <= 0f) return start;
            float nx = dirX / len;
            float ny = dirY / len;
            return new WorldPosition(start.X - nx * spacingM * index, start.Y - ny * spacingM * index, start.Z);
        }

        /// <summary>Whether a position reached the waypoint (2D distance).</summary>
        public static bool HasArrived(float dx, float dy, float radiusM)
        {
            if (radiusM <= 0) return false;
            return dx * dx + dy * dy <= radiusM * radiusM;
        }

        /// <summary>Next waypoint index, or -1 when the route is finished.</summary>
        public static int Advance(int index, int count)
        {
            if (count <= 0) return -1;
            int next = index + 1;
            return next >= count ? -1 : next;
        }

        /// <summary>Pre-configured, road-tested routes (start + waypoints).</summary>
        public static WorldPosition[][] Routes()
        {
            return new[]
            {
                new[]
                {
                    new WorldPosition(1960f, 3740f, 32f),
                    new WorldPosition(2200f, 4800f, 40f),
                    new WorldPosition(1400f, 5400f, 45f),
                    new WorldPosition(-450f, 6000f, 31f)
                },
                new[]
                {
                    new WorldPosition(-2000f, 3250f, 32f),
                    new WorldPosition(-900f, 2800f, 45f),
                    new WorldPosition(500f, 3100f, 35f),
                    new WorldPosition(1960f, 3740f, 32f)
                },
                new[]
                {
                    new WorldPosition(-450f, 6000f, 31f),
                    new WorldPosition(600f, 6550f, 120f),
                    new WorldPosition(1500f, 5200f, 60f),
                    new WorldPosition(1960f, 3740f, 32f)
                }
            };
        }

        /// <summary>Picks a route index from a 0..1 roll.</summary>
        public static int PickRoute(double roll, int count)
        {
            if (count <= 0) return -1;
            if (roll < 0) roll = 0;
            if (roll >= 1) roll = 0.999999;
            return (int)Math.Floor(roll * count);
        }

        /// <summary>Parses a route whitelist ("0,2"); invalid/out-of-range ids drop out.</summary>
        public static int[] ParseRouteIds(string raw, int routeCount)
        {
            var list = new System.Collections.Generic.List<int>();
            if (string.IsNullOrWhiteSpace(raw) || routeCount <= 0) return list.ToArray();
            foreach (var part in raw.Split(new[] { ',', ';' }, StringSplitOptions.RemoveEmptyEntries))
            {
                if (!int.TryParse(part.Trim(), out int id)) continue;
                if (id < 0 || id >= routeCount) continue;
                if (!list.Contains(id)) list.Add(id);
            }
            return list.ToArray();
        }

        /// <summary>Picks a route from the whitelist (empty whitelist means all).</summary>
        public static int PickRouteFrom(double roll, int[] ids, int routeCount)
        {
            if (routeCount <= 0) return -1;
            if (ids == null || ids.Length == 0) return PickRoute(roll, routeCount);
            var valid = new System.Collections.Generic.List<int>();
            foreach (int id in ids)
            {
                if (id >= 0 && id < routeCount && !valid.Contains(id)) valid.Add(id);
            }
            if (valid.Count == 0) return PickRoute(roll, routeCount);
            if (roll < 0) roll = 0;
            if (roll >= 1) roll = 0.999999;
            return valid[(int)Math.Floor(roll * valid.Count)];
        }
    }
}
