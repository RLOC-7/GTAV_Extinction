using System;
using System.IO;
using System.Text;

namespace Extinction.Core
{
    public static class SaveFiles
    {
        public const int SaveVersion = 1;

        public static void WriteAtomic(string path, string content)
        {
            if (string.IsNullOrEmpty(path)) return;
            string tmp = path + ".tmp";
            File.WriteAllText(tmp, content ?? string.Empty, Encoding.UTF8);
            File.Copy(tmp, path, true);
            try { File.Delete(tmp); } catch { }
        }
    }
}
