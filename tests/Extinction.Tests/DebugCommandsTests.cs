using System.Collections.Generic;
using Extinction.Debug;
using Xunit;

namespace Extinction.Tests
{
    public class DebugCommandsTests
    {
        [Theory]
        [InlineData("/extinction debug", "extinction")]
        [InlineData("/extinction debug on", "extinction")]
        [InlineData("/EXTINCTION STATUS", "extinction")]
        [InlineData("/extinc", "extinc")]
        public void ParsesSlashCommands(string input, string expectedCommand)
        {
            Assert.True(DebugCommands.TryParse(input, out var command, out var args));
            Assert.Equal(expectedCommand, command);
        }

        [Theory]
        [InlineData("plain text")]
        [InlineData("")]
        [InlineData("   ")]
        [InlineData("/")]
        [InlineData("/   ")]
        public void RejectsNonCommands(string input)
        {
            Assert.False(DebugCommands.TryParse(input, out _, out _));
        }

        [Fact]
        public void CapturesArguments()
        {
            DebugCommands.TryParse("/extinction spawn walker 3", out var command, out var args);

            Assert.Equal("extinction", command);
            Assert.Equal(3, args.Count);
            Assert.Equal("spawn", args[0]);
            Assert.Equal("walker", args[1]);
            Assert.Equal("3", args[2]);
        }

        [Theory]
        [InlineData("on", true)]
        [InlineData("1", true)]
        [InlineData("true", true)]
        [InlineData("off", false)]
        [InlineData("0", false)]
        [InlineData("false", false)]
        public void ParseFlagParsesExplicitValues(string raw, bool expected)
        {
            Assert.Equal(expected, DebugCommands.ParseFlag(new List<string> { raw }, false));
        }

        [Fact]
        public void ParseFlagTogglesWhenNoArgument()
        {
            var result = DebugCommands.ParseFlag(new List<string>(), false);
            Assert.True(result);
        }

        [Fact]
        public void TryGetIntParsesValue()
        {
            Assert.True(DebugCommands.TryGetInt(new List<string> { "42" }, 0, out var value));
            Assert.Equal(42, value);
        }

        [Fact]
        public void TryGetIntReturnsFalseOutOfRange()
        {
            Assert.False(DebugCommands.TryGetInt(new List<string> { "42" }, 1, out _));
        }
    }
}