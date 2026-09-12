using Extinction.Core;
using Xunit;

namespace Extinction.Tests
{
    public class SaveMigrationTests
    {
        [Fact]
        public void CurrentVersionIsIdentity()
        {
            string text = "SaveVersion=1\n[Survival]\nHunger=80\n";
            Assert.Same(text, SaveMigration.Migrate(text));
        }

        [Fact]
        public void LegacyWithoutVersionGetsHeader()
        {
            string migrated = SaveMigration.Migrate("[Survival]\nHunger=80\n");
            Assert.Equal(1, SaveFiles.ReadVersion(migrated));
            Assert.Contains("[Survival]", migrated);
        }

        [Fact]
        public void EmptyPassesThrough()
        {
            Assert.Null(SaveMigration.Migrate(null));
            Assert.Equal(string.Empty, SaveMigration.Migrate(string.Empty));
        }

        [Fact]
        public void CorruptMainFallsBackToVersionCheck()
        {
            Assert.False(SaveFiles.IsSupportedVersion("SaveVersion=99\n[Garbage]\n"));
            Assert.True(SaveFiles.IsSupportedVersion("SaveVersion=1\n[Garbage]\n"));
        }
    }
}
