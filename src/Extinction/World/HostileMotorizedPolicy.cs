using System;

namespace Extinction.World
{
    /// <summary>
    /// Pure rules shared by the motorized hostile events (Hunters, Raiders and
    /// Convoy): dynamic blip alpha, range-based ped cleanup, PedGroup sizing,
    /// the hostile relationship group name and combat attitude knobs. No GTA
    /// types; fully unit-testable.
    /// </summary>
    public static class HostileMotorizedPolicy
    {
        /// <summary>SET_PED_ALERTNESS FullyAlert (=3).</summary>
        public const int FullyAlert = 3;

        /// <summary>SET_PED_COMBAT_ATTRIBUTES AlwaysFight.</summary>
        public const int AlwaysFightAttribute = 5;

        /// <summary>SET_PED_COMBAT_ATTRIBUTES CanFightArmed (never flee).</summary>
        public const int CanFightArmedAttribute = 46;

        public const float DefaultHuntersDeleteRangeM = 600f;
        public const float DefaultRaidersDeleteRangeM = 600f;
        public const float DefaultConvoyDeleteRangeM = 800f;

        public const int DefaultPedGroupMax = 6;
        public const int MaxPedGroupMax = 12;

        public const string DefaultRelationshipGroup = "EXT_HOSTILES";
        public const string PedBlipName = "Inimigo";

        /// <summary>Vehicle blip is visible only while a driver exists.</summary>
        public static int VehicleBlipAlpha(bool hasDriver)
        {
            return hasDriver ? 255 : 0;
        }

        /// <summary>Ped blip is hidden inside a vehicle (or when dead).</summary>
        public static int PedBlipAlpha(bool inVehicle, bool dead = false)
        {
            return (inVehicle || dead) ? 0 : 255;
        }

        /// <summary>Non-positive range disables range-based cleanup.</summary>
        public static float ClampDeleteRangeM(float raw)
        {
            if (float.IsNaN(raw)) return 0f;
            if (raw <= 0f) return 0f;
            return raw;
        }

        /// <summary>0 disables PedGroup binding; values are capped at 12.</summary>
        public static int ClampPedGroupMax(int raw)
        {
            if (raw <= 0) return 0;
            if (raw > MaxPedGroupMax) return MaxPedGroupMax;
            return raw;
        }

        public static string RelationshipGroupName(string configured)
        {
            if (string.IsNullOrWhiteSpace(configured)) return DefaultRelationshipGroup;
            return configured.Trim();
        }

        public static bool ShouldDeleteByRange(float distanceToPlayer, float maxRangeM)
        {
            if (maxRangeM <= 0f) return false;
            if (float.IsNaN(distanceToPlayer)) return false;
            return distanceToPlayer > maxRangeM;
        }

        /// <summary>
        /// Whether another member fits in the group. <paramref name="currentMembers"/>
        /// counts the leader (1 when only the leader is bound).
        /// </summary>
        public static bool ShouldJoinGroup(int currentMembers, int maxMembers)
        {
            if (maxMembers <= 0) return false;
            return currentMembers < maxMembers;
        }

        /// <summary>Reference behavior: drive only while the driver is not fighting.</summary>
        public static bool ShouldDrive(bool driverAlive, bool driverInCombat)
        {
            return driverAlive && !driverInCombat;
        }
    }
}
