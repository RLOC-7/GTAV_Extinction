namespace Extinction.Noise
{
    /// <summary>
    /// Kinds of world events the noise system can hear. Emergent interactions
    /// are built on top of these: a gunshot, a sprint, a running engine or a
    /// screamer's scream all become a <see cref="NoiseEvent"/> that zombies and
    /// hordes can react to.
    /// </summary>
    public enum NoiseType
    {
        /// <summary>A gun being fired.</summary>
        Gunshot = 0,

        /// <summary>Footsteps of someone running/sprinting.</summary>
        Footstep = 1,

        /// <summary>An engine running while the vehicle moves.</summary>
        Vehicle = 2,

        /// <summary>A screamer's scream.</summary>
        Scream = 3,

        /// <summary>A flare fired/thrown by the player (long-lived lure).</summary>
        Flare = 4
    }
}