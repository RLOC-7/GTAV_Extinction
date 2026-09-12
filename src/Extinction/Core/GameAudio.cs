using GTA.Native;

namespace Extinction.Core
{
    /// <summary>
    /// Vanilla-native UI/action feedback sounds. Unknown sound names are
    /// silent no-ops, so a typo never breaks gameplay; the whole channel is
    /// gated by <c>[Audio] Enabled</c>. Custom banks (if ever added under
    /// <c>assets/audio</c>) plug in here.
    /// </summary>
    public static class GameAudio
    {
        public const string FrontendSet = "HUD_FRONTEND_DEFAULT_SOUNDSET";
        public const string AwardsSet = "HUD_AWARDS";

        public static bool Enabled(Configuration configuration)
        {
            try { return configuration == null || configuration.GetBool("Audio", "Enabled", true); }
            catch { return true; }
        }

        public static void Play(Configuration configuration, string sound, string soundSet)
        {
            try
            {
                if (!Enabled(configuration)) return;
                if (string.IsNullOrEmpty(sound)) return;
                Function.Call(Hash.PLAY_SOUND_FRONTEND, -1, sound, soundSet ?? FrontendSet, true);
            }
            catch { }
        }

        public static void Move(Configuration configuration)
        {
            Play(configuration, "NAV_UP_DOWN", FrontendSet);
        }

        public static void Select(Configuration configuration)
        {
            Play(configuration, "SELECT", FrontendSet);
        }

        public static void Back(Configuration configuration)
        {
            Play(configuration, "BACK", FrontendSet);
        }

        public static void Error(Configuration configuration)
        {
            Play(configuration, "ERROR", FrontendSet);
        }

        public static void RankUp(Configuration configuration)
        {
            Play(configuration, "RANK_UP", AwardsSet);
        }
    }
}
