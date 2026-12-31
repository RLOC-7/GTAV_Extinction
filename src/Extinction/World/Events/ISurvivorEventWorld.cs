using System;
using System.Collections.Generic;
using Extinction.Core;
using Extinction.Survivors;
using GTA;

namespace Extinction.World.Events
{
    /// <summary>
    /// World seam for survivor events: spawning survivors, missions,
    /// notifications, ring points and ped release. Production lives in
    /// <see cref="SurvivorEventWorldAdapter"/>; tests use fakes.
    /// </summary>
    public interface ISurvivorEventWorld
    {
        /// <summary>Ring point around the player, or null when no ground found.</summary>
        WorldPosition? RingPoint(WorldPosition center, float minD, float maxD);

        /// <summary>Spawns a friendly survivor ped; null on failure.</summary>
        Ped SpawnSurvivor(WorldPosition pos);

        /// <summary>Spawns a merryweather soldier ped; null on failure.</summary>
        Ped SpawnMerryweather(WorldPosition pos);

        /// <summary>Protects a ped as a mission entity.</summary>
        void MakeMission(Ped ped);

        /// <summary>Releases a ped (deletes + unregisters from survivor system).</summary>
        void ReleasePed(Ped ped);

        /// <summary>Director-gated notification.</summary>
        void Notify(string text);
    }
}
