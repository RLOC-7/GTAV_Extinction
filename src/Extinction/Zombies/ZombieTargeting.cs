namespace Extinction.Zombies
{
    /// <summary>
    /// Pure rules deciding whether a scanned ped is an acceptable zombie
    /// target. The player is always prey while alive (never gated on the
    /// relationship setup, which may have run before the player existed);
    /// dead civilians are kept so the zombie feeds; mission-critical peds are
    /// never hunted and living civilians need mutual hate.
    /// </summary>
    public static class ZombieTargeting
    {
        /// <summary>Whether the scanned ped may be hunted.</summary>
        public static bool ShouldAcceptTarget(
            bool isPlayer,
            bool isDead,
            bool isMissionEntity,
            bool relationshipIsHate)
        {
            if (isPlayer)
            {
                return !isDead;
            }

            if (isDead)
            {
                return true;
            }

            if (isMissionEntity)
            {
                return false;
            }

            return relationshipIsHate;
        }
    }
}
