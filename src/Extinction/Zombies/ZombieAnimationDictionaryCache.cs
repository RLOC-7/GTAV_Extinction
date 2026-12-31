using System;
using System.Collections.Generic;
using Extinction.Core;
using GTA.Native;

namespace Extinction.Zombies
{
    /// <summary>
    /// Shares animation-dictionary requests between zombies and throttles
    /// repeated native checks while a dictionary is streaming in.
    /// </summary>
    internal static class ZombieAnimationDictionaryCache
    {
        private const long CheckIntervalMs = 250;
        private const long RequestIntervalMs = 1000;

        private sealed class Entry
        {
            public bool HasCheck;
            public bool IsLoaded;
            public long LastCheckMs;
            public bool HasRequest;
            public long LastRequestMs;
        }

        private static readonly Dictionary<string, Entry> Entries =
            new Dictionary<string, Entry>(StringComparer.OrdinalIgnoreCase);

        public static bool EnsureLoaded(string dictionary, long nowMs)
        {
            if (string.IsNullOrWhiteSpace(dictionary)) return false;

            Entry entry;
            if (!Entries.TryGetValue(dictionary, out entry))
            {
                entry = new Entry();
                Entries.Add(dictionary, entry);
            }

            if (entry.HasCheck && GameClock.ElapsedMs(nowMs, entry.LastCheckMs) < CheckIntervalMs)
            {
                return entry.IsLoaded;
            }

            try
            {
                entry.IsLoaded = Function.Call<bool>(Hash.HAS_ANIM_DICT_LOADED, dictionary);
                entry.LastCheckMs = nowMs;
                entry.HasCheck = true;
                if (entry.IsLoaded) return true;

                if (!entry.HasRequest || GameClock.ElapsedMs(nowMs, entry.LastRequestMs) >= RequestIntervalMs)
                {
                    Function.Call(Hash.REQUEST_ANIM_DICT, dictionary);
                    entry.LastRequestMs = nowMs;
                    entry.HasRequest = true;
                }

                return false;
            }
            catch
            {
                entry.HasCheck = false;
                return false;
            }
        }
    }
}
