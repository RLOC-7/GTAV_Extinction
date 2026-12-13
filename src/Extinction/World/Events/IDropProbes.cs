using Extinction.Core;

namespace Extinction.World.Events
{
    /// <summary>
    /// Ground/world probes behind the supply drop (and its landing math).
    /// The production implementation calls WorldGeometry; tests use fakes.
    /// </summary>
    public interface IDropProbes
    {
        /// <summary>Validated open landing (never null; falls back internally).</summary>
        WorldPosition OpenLanding(float x, float y, float z);

        /// <summary>Basic ground probe, or null when unprobed.</summary>
        WorldPosition? Ground(float x, float y, float z);

        /// <summary>Outdoor ground probe, or null when unprobed.</summary>
        WorldPosition? OutdoorGround(float x, float y, float z);

        /// <summary>Clamped ground (always returns something).</summary>
        WorldPosition GroundClamp(float x, float y, float z);

        /// <summary>True when the point is under water.</summary>
        bool IsWaterAt(WorldPosition pos);
    }
}
