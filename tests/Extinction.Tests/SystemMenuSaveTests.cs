using Extinction.Debug;
using Xunit;

namespace Extinction.Tests
{
    public class SystemMenuSaveTests
    {
        [Fact]
        public void RoundTripsBothToggles()
        {
            string text = "SaveVersion=1\r\n" + SystemMenuSave.Format(true, false);

            Assert.True(SystemMenuSave.TryParse(text, false, true, out var infection, out var blackout, out _, out _, out _));
            Assert.True(infection);
            Assert.False(blackout);
        }

        [Fact]
        public void RoundTripsBuildEditModeAndDefaultsFalse()
        {
            string text = "SaveVersion=1\r\n" + SystemMenuSave.Format(true, false, true);
            Assert.True(SystemMenuSave.TryParse(text, false, true, false, out var infection, out var blackout, out var editMode, out _, out _));
            Assert.True(infection);
            Assert.False(blackout);
            Assert.True(editMode);

            string legacy = "SaveVersion=1\r\n[System]\r\nInfection=true\r\nBlackout=false\r\n";
            Assert.True(SystemMenuSave.TryParse(legacy, false, true, false, out _, out _, out var legacyEdit, out _, out _));
            Assert.False(legacyEdit);
        }

        [Fact]
        public void MissingKeysKeepDefaults()
        {
            Assert.False(SystemMenuSave.TryParse("[System]\r\n", true, false, out var infection, out var blackout, out _, out _, out _));
            Assert.True(infection);
            Assert.False(blackout);

            Assert.True(SystemMenuSave.TryParse("[System]\r\nBlackout=on\r\n", false, false, out infection, out blackout, out _, out _, out _));
            Assert.False(infection);
            Assert.True(blackout);
        }

        [Fact]
        public void InvalidTextKeepsDefaults()
        {
            Assert.False(SystemMenuSave.TryParse(null, true, true, out var infection, out var blackout, out _, out _, out _));
            Assert.True(infection);
            Assert.True(blackout);

            Assert.False(SystemMenuSave.TryParse("[Other]\r\nInfection=false\r\n", true, false, out infection, out blackout, out _, out _, out _));
            Assert.True(infection);
            Assert.False(blackout);
        }

        [Theory]
        [InlineData("true", true)]
        [InlineData("1", true)]
        [InlineData("ON", true)]
        [InlineData("yes", true)]
        [InlineData("false", false)]
        [InlineData("0", false)]
        [InlineData("off", false)]
        [InlineData("no", false)]
        public void ParseBoolVariants(string raw, bool expected)
        {
            Assert.Equal(expected, SystemMenuSave.ParseBool(raw, !expected));
        }

        [Theory]
        [InlineData("maybe")]
        [InlineData("")]
        [InlineData(null)]
        public void ParseBoolUnknownKeepsFallback(string raw)
        {
            Assert.True(SystemMenuSave.ParseBool(raw, true));
            Assert.False(SystemMenuSave.ParseBool(raw, false));
        }
    }
}
