using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using GTA.UI;

namespace Extinction.UI
{
    /// <summary>
    /// Caches item icon sprites per file and size so grid cells don't reload
    /// PNGs every frame. Position/color are set per draw; size is part of the
    /// cache key so the same icon drawn at different sizes in one frame never
    /// conflicts. A missing file falls back to text (never throws).
    /// </summary>
    public sealed class ItemIconCache
    {
        private readonly Dictionary<string, CustomSprite> _sprites =
            new Dictionary<string, CustomSprite>(StringComparer.OrdinalIgnoreCase);
        private readonly HashSet<string> _missing = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        private string _dir;

        public event Action<string> InvalidFile;

        public void SetDirectory(string dir)
        {
            if (string.Equals(_dir, dir, StringComparison.OrdinalIgnoreCase)) return;
            _dir = dir;
            _sprites.Clear();
            _missing.Clear();
        }

        public bool Draw(string file, float x, float y, float size, Color color)
        {
            return DrawCore(file, x, y, size, color, false);
        }

        public bool DrawScaled(string file, float x, float y, float size, Color color)
        {
            return DrawCore(file, x, y, size, color, true);
        }

        private bool DrawCore(string file, float x, float y, float size, Color color, bool scaled)
        {
            if (string.IsNullOrEmpty(file) || string.IsNullOrEmpty(_dir) || size <= 0) return false;
            if (_missing.Contains(file)) return false;

            // Size is part of the cache key (rounded to int) so the same icon
            // drawn at different sizes in one frame never conflicts.
            var key = file + "|" + (int)Math.Round(size);
            try
            {
                if (!_sprites.TryGetValue(key, out var spr))
                {
                    var path = Path.Combine(_dir, file);
                    if (!IsValidPng(path))
                    {
                        _missing.Add(file);
                        return false;
                    }

                    spr = new CustomSprite(path, new SizeF(size, size), new PointF(x, y), color);
                    _sprites[key] = spr;
                }

                spr.Position = new PointF(x, y);
                spr.Color = color;
                spr.Size = new SizeF(size, size);
                if (scaled) spr.ScaledDraw();
                else spr.Draw();
                return true;
            }
            catch { return false; }
        }

        public static bool HasPngSignature(byte[] header)
        {
            if (header == null || header.Length < 8) return false;
            return header[0] == 0x89 && header[1] == 0x50 && header[2] == 0x4E && header[3] == 0x47
                && header[4] == 0x0D && header[5] == 0x0A && header[6] == 0x1A && header[7] == 0x0A;
        }

        public static bool HasPngTrailer(byte[] trailer)
        {
            if (trailer == null || trailer.Length < 12) return false;
            int n = trailer.Length;
            return trailer[n - 12] == 0x00 && trailer[n - 11] == 0x00
                && trailer[n - 10] == 0x00 && trailer[n - 9] == 0x00
                && trailer[n - 8] == 0x49 && trailer[n - 7] == 0x45
                && trailer[n - 6] == 0x4E && trailer[n - 5] == 0x44;
        }

        private bool IsValidPng(string path)
        {
            try
            {
                var info = new FileInfo(path);
                if (!info.Exists || info.Length < 100) return false;
                byte[] header = new byte[8];
                using (var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read))
                {
                    if (stream.Read(header, 0, 8) < 8) return false;
                }
                bool valid = HasPngSignature(header);
                if (!valid)
                {
                    try { InvalidFile?.Invoke(Path.GetFileName(path)); } catch { }
                }
                return valid;
            }
            catch { return false; }
        }
    }
}
