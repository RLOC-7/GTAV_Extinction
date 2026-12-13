using Extinction.Core;
using Xunit;

namespace Extinction.Tests
{
    public class IniFileTests
    {
        [Fact]
        public void ReplacesExistingKeyPreservingRest()
        {
            string content = "# Tijolo\n[General]\nDebug=false\nLogLevel=Info\n\n[Hud]\nOffsetX=0.0\n";
            string result = IniFile.SetValue(content, "Hud", "OffsetX", "10.0");
            Assert.Contains("OffsetX=10.0", result);
            Assert.Contains("# Tijolo", result);
            Assert.Contains("[General]", result);
            Assert.Contains("Debug=false", result);
            Assert.DoesNotContain("OffsetX=0.0", result);
        }

        [Fact]
        public void MatchingIsCaseInsensitive()
        {
            string content = "[hud]\noffsetx=0.0\n";
            string result = IniFile.SetValue(content, "HUD", "OffsetX", "5.0");
            Assert.Contains("OffsetX=5.0", result);
        }

        [Fact]
        public void AppendsKeyInsideSection()
        {
            string content = "[Hud]\nScale=1.0\n\n[General]\nDebug=false\n";
            string result = IniFile.SetValue(content, "Hud", "OffsetX", "10.0");
            int header = result.IndexOf("[Hud]");
            int key = result.IndexOf("OffsetX=10.0");
            int next = result.IndexOf("[General]");
            Assert.True(header >= 0 && key > header && next > key);
        }

        [Fact]
        public void AppendsMissingSectionAtEnd()
        {
            string content = "[General]\nDebug=false\n";
            string result = IniFile.SetValue(content, "Hud", "OffsetX", "10.0");
            Assert.Contains("[Hud]", result);
            Assert.Contains("OffsetX=10.0", result);
            Assert.Contains("[General]", result);
        }

        [Fact]
        public void PreservesCrlf()
        {
            string content = "[Hud]\r\nOffsetX=0.0\r\n";
            string result = IniFile.SetValue(content, "Hud", "OffsetX", "10.0");
            Assert.Contains("OffsetX=10.0\r\n", result);
        }

        [Fact]
        public void OnlyFirstOccurrenceReplaced()
        {
            string content = "[Hud]\nOffsetX=0.0\nOffsetX=5.0\n";
            string result = IniFile.SetValue(content, "Hud", "OffsetX", "10.0");
            Assert.Contains("OffsetX=10.0", result);
            Assert.Contains("OffsetX=5.0", result);
        }

        [Fact]
        public void HandlesNullContent()
        {
            string result = IniFile.SetValue(null, "Hud", "OffsetX", "10.0");
            Assert.Contains("[Hud]", result);
            Assert.Contains("OffsetX=10.0", result);
        }
    }
}
