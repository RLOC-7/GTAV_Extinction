using Extinction.Core;
using Xunit;

namespace Extinction.Tests
{
    /// <summary>
    /// Workstream A: version bump touches 3 places (csproj, ModInfo, ini).
    /// These tests fail the build-time suite when any of them drifts.
    /// </summary>
    public class VersionConsistencyTests
    {
        private static string FindRepoRoot()
        {
            var dir = new System.IO.DirectoryInfo(System.AppContext.BaseDirectory);
            for (var i = 0; i < 10 && dir != null; i++, dir = dir.Parent)
            {
                if (System.IO.File.Exists(System.IO.Path.Combine(dir.FullName, "Extinction.sln")))
                {
                    return dir.FullName;
                }
            }

            return null;
        }

        [Fact]
        public void ModInfoVersionIsSemantic()
        {
            var parts = ModInfo.Version.Split('.');
            Assert.Equal(3, parts.Length);
            foreach (var part in parts)
            {
                Assert.True(int.TryParse(part, out _), "Version part is not numeric: " + part);
            }
        }

        [Fact]
        public void IniVersionMatchesModInfo()
        {
            var root = FindRepoRoot();
            Assert.False(string.IsNullOrEmpty(root), "Repo root (Extinction.sln) not found from test directory.");

            var iniPath = System.IO.Path.Combine(root, "config", "extinction.ini");
            var configuration = new Configuration(iniPath);
            configuration.Load();

            Assert.True(configuration.FileExists, "config/extinction.ini not found at " + iniPath);
            Assert.Equal(ModInfo.Version, configuration.GetString("General", "Version", null));
            Assert.Contains(
                "# Version: " + ModInfo.Version,
                System.IO.File.ReadAllText(iniPath));
        }

        [Fact]
        public void CsprojVersionMatchesModInfo()
        {
            var root = FindRepoRoot();
            Assert.False(string.IsNullOrEmpty(root), "Repo root (Extinction.sln) not found from test directory.");

            var csprojPath = System.IO.Path.Combine(root, "src", "Extinction", "Extinction.csproj");
            Assert.True(System.IO.File.Exists(csprojPath), "Extinction.csproj not found at " + csprojPath);

            var doc = System.Xml.Linq.XDocument.Load(csprojPath);
            string version = null;
            foreach (var group in doc.Root.Elements("PropertyGroup"))
            {
                var element = group.Element("Version");
                if (element != null && !string.IsNullOrWhiteSpace(element.Value))
                {
                    version = element.Value.Trim();
                    break;
                }
            }

            Assert.Equal(ModInfo.Version, version);
        }
    }
}
