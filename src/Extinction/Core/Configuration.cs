using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;

namespace Extinction.Core
{
    /// <summary>
    /// Loads and stores configuration values from a simple INI-format file.
    /// Values are stored per-section and can be read back with typed accessors.
    /// Missing keys fall back to supplied defaults, so the mod works even if
    /// the config file is absent or incomplete.
    /// </summary>
    public sealed class Configuration
    {
        private readonly Dictionary<string, Dictionary<string, string>> _values =
            new Dictionary<string, Dictionary<string, string>>(StringComparer.OrdinalIgnoreCase);

        private readonly string _filePath;

        /// <summary>Initializes an empty configuration.</summary>
        public Configuration()
        {
            _filePath = null;
        }

        /// <summary>
        /// Initializes a configuration backed by the given file path, but does
        /// not load it. Call <see cref="Load"/> explicitly.
        /// </summary>
        public Configuration(string filePath)
        {
            _filePath = filePath;
        }

        /// <summary>Absolute path of the backing file, if any.</summary>
        public string FilePath => _filePath;

        /// <summary>Whether the backing file was found during the last load.</summary>
        public bool FileExists { get; private set; }

        /// <summary>
        /// Loads the INI file from <see cref="FilePath"/>. Keys without a
        /// section are placed into an empty-section bucket.
        /// </summary>
        public void Load()
        {
            _values.Clear();

            if (string.IsNullOrEmpty(_filePath) || !File.Exists(_filePath))
            {
                FileExists = false;
                return;
            }

            FileExists = true;
            var currentSection = string.Empty;

            foreach (var rawLine in File.ReadAllLines(_filePath, Encoding.UTF8))
            {
                var line = rawLine.Trim();

                if (line.Length == 0 || line.StartsWith("#") || line.StartsWith(";"))
                {
                    continue;
                }

                if (line.StartsWith("[") && line.EndsWith("]"))
                {
                    currentSection = line.Substring(1, line.Length - 2).Trim();
                    continue;
                }

                var equalsIndex = line.IndexOf('=');
                if (equalsIndex <= 0)
                {
                    continue;
                }

                var key = line.Substring(0, equalsIndex).Trim();
                var value = line.Substring(equalsIndex + 1).Trim();

                if (!_values.TryGetValue(currentSection, out var section))
                {
                    section = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                    _values[currentSection] = section;
                }

                section[key] = value;
            }
        }

        /// <summary>
        /// Reloads the configuration from disk, preserving existing in-memory
        /// values when the file is missing.
        /// </summary>
        public void Reload()
        {
            Load();
        }

        /// <summary>Returns true if a key exists in the given section.</summary>
        public bool Has(string section, string key)
        {
            return _values.TryGetValue(section, out var sec) && sec.ContainsKey(key);
        }

        /// <summary>Reads a string value, returning <paramref name="defaultValue"/> when absent.</summary>
        public string GetString(string section, string key, string defaultValue = null)
        {
            return _values.TryGetValue(section, out var sec) && sec.TryGetValue(key, out var value)
                ? value
                : defaultValue;
        }

        /// <summary>Reads an int value, returning <paramref name="defaultValue"/> when absent or invalid.</summary>
        public int GetInt(string section, string key, int defaultValue)
        {
            var value = GetString(section, key, null);
            return int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out var result)
                ? result
                : defaultValue;
        }

        /// <summary>Reads a double value, returning <paramref name="defaultValue"/> when absent or invalid.</summary>
        public double GetDouble(string section, string key, double defaultValue)
        {
            var value = GetString(section, key, null);
            return double.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out var result)
                ? result
                : defaultValue;
        }

        /// <summary>Reads a bool value, returning <paramref name="defaultValue"/> when absent or invalid.</summary>
        public bool GetBool(string section, string key, bool defaultValue)
        {
            var value = GetString(section, key, null);
            if (string.IsNullOrEmpty(value))
            {
                return defaultValue;
            }

            return bool.TryParse(value, out var result) ? result : defaultValue;
        }

        /// <summary>Reads an enum value, returning <paramref name="defaultValue"/> when absent or invalid.</summary>
        public TEnum GetEnum<TEnum>(string section, string key, TEnum defaultValue) where TEnum : struct
        {
            var value = GetString(section, key, null);
            return Enum.TryParse<TEnum>(value, true, out var result) ? result : defaultValue;
        }

        /// <summary>Returns all section names currently loaded.</summary>
        public IEnumerable<string> GetSectionNames()
        {
            return _values.Keys;
        }

        /// <summary>Returns all key names in the given section (empty when absent).</summary>
        public IEnumerable<string> GetKeys(string section)
        {
            if (_values.TryGetValue(section, out var sec)) return sec.Keys;
            return Array.Empty<string>();
        }
    }
}
