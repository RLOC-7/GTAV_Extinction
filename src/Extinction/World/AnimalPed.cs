using System.Collections.Generic;
using GTA;
using GTA.Native;

namespace Extinction.World
{
    internal static class AnimalPed
    {
        private static HashSet<int> _hashes;
        private static Dictionary<int, string> _names;

        private static void Ensure()
        {
            if (_hashes != null) return;
            _hashes = new HashSet<int>();
            _names = new Dictionary<int, string>();
            foreach (var name in HuntPolicy.AnimalModelNames)
            {
                try
                {
                    int hash = Function.Call<int>(Hash.GET_HASH_KEY, name);
                    _hashes.Add(hash);
                    _names[hash] = name;
                }
                catch { }
            }
        }

        public static bool IsAnimal(Ped ped)
        {
            try
            {
                Ensure();
                return ped != null && ped.Exists() && _hashes.Contains(ped.Model.Hash);
            }
            catch { return false; }
        }

        public static string ModelName(Ped ped)
        {
            try
            {
                Ensure();
                if (ped == null || !ped.Exists()) return string.Empty;
                return _names.TryGetValue(ped.Model.Hash, out var name) ? name : string.Empty;
            }
            catch { return string.Empty; }
        }
    }
}
