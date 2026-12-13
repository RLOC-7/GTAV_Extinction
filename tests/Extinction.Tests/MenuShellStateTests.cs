using Extinction.UI;
using Xunit;

namespace Extinction.Tests
{
    public class MenuShellStateTests
    {
        [Fact]
        public void ToggleOpensAndCloses()
        {
            var shell = new MenuShellState();
            Assert.False(shell.IsOpen);
            shell.Toggle();
            Assert.True(shell.IsOpen);
            Assert.True(shell.MainVisible);
            shell.Toggle();
            Assert.False(shell.IsOpen);
            Assert.False(shell.MainVisible);
        }

        [Fact]
        public void SubmenuShownHidesMain()
        {
            var shell = new MenuShellState();
            shell.Toggle();
            shell.SubmenuShown("Zumbis");
            Assert.True(shell.IsOpen);
            Assert.False(shell.MainVisible);
            Assert.Contains("Zumbis", shell.OpenSubmenus);
        }

        [Fact]
        public void LastSubmenuClosedRestoresMain()
        {
            var shell = new MenuShellState();
            shell.Toggle();
            shell.SubmenuShown("Zumbis");
            Assert.True(shell.SubmenuClosed("Zumbis"));
            Assert.True(shell.MainVisible);
            Assert.True(shell.IsOpen);
        }

        [Fact]
        public void SiblingOpenKeepsMainHidden()
        {
            var shell = new MenuShellState();
            shell.Toggle();
            shell.SubmenuShown("A");
            shell.SubmenuShown("B");
            Assert.False(shell.SubmenuClosed("A"));
            Assert.False(shell.MainVisible);
            Assert.True(shell.IsOpen);
            Assert.True(shell.SubmenuClosed("B"));
            Assert.True(shell.MainVisible);
        }

        [Fact]
        public void ToggleWhileSubmenuOpenHidesAll()
        {
            var shell = new MenuShellState();
            shell.Toggle();
            shell.SubmenuShown("A");
            shell.Toggle();
            Assert.False(shell.IsOpen);
            Assert.Empty(shell.OpenSubmenus);
        }

        [Fact]
        public void CloseAndHideAllAreIdempotent()
        {
            var shell = new MenuShellState();
            shell.Close();
            shell.HideAll();
            Assert.False(shell.IsOpen);
            shell.Toggle();
            shell.Close();
            shell.Close();
            Assert.False(shell.IsOpen);
        }

        [Fact]
        public void NullOrEmptyIdsAreIgnored()
        {
            var shell = new MenuShellState();
            shell.Toggle();
            shell.SubmenuShown(null);
            shell.SubmenuShown(string.Empty);
            Assert.True(shell.MainVisible);
            Assert.Empty(shell.OpenSubmenus);
            Assert.True(shell.SubmenuClosed("never-opened"));
            Assert.True(shell.MainVisible);
        }

        [Fact]
        public void DuplicateShownIsStable()
        {
            var shell = new MenuShellState();
            shell.Toggle();
            shell.SubmenuShown("A");
            shell.SubmenuShown("A");
            Assert.Single(shell.OpenSubmenus);
            Assert.True(shell.SubmenuClosed("A"));
        }
    }
}
