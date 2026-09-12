using System.Reflection;

namespace Extinction.Core
{
    /// <summary>
    /// Static version metadata for the mod. Central source of truth for
    /// the mod name and version, reflected in logs and configuration.
    /// </summary>
    public static class ModInfo
    {
        /// <summary>Display name of the mod.</summary>
        public const string Name = "GTA V: Extinction";

        /// <summary>Semantic version of the mod.</summary>
        public const string Version = "0.12.4";

        /// <summary>Author / maintainer.</summary>
        public const string Author = "Extinction Team";

        /// <summary>
        /// Reads the full informational version from the assembly, falling
        /// back to <see cref="Version"/> when not available.
        /// </summary>
        public static string AssemblyVersion
        {
            get
            {
                var asm = Assembly.GetExecutingAssembly()
                    .GetCustomAttribute<AssemblyInformationalVersionAttribute>();
                return asm?.InformationalVersion ?? Version;
            }
        }
    }
}
