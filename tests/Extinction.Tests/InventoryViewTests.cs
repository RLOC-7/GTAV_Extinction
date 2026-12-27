using Extinction.Loot;
using Xunit;

namespace Extinction.Tests
{
    public class InventoryViewTests
    {
        [Fact]
        public void PagesSplitBySize()
        {
            var view = new InventoryView { PageSize = 6 };
            Assert.Equal(1, view.PageCount(0));
            Assert.Equal(1, view.PageCount(6));
            Assert.Equal(2, view.PageCount(7));
            view.NextPage(7);
            Assert.Equal(1, view.Page);
            view.NextPage(7);
            Assert.Equal(1, view.Page);
            view.PrevPage(7);
            Assert.Equal(0, view.Page);
            view.PrevPage(7);
            Assert.Equal(0, view.Page);
        }

        [Fact]
        public void CursorClampsToVisible()
        {
            var view = new InventoryView { PageSize = 6 };
            view.MoveCursor(10, 3);
            Assert.Equal(2, view.SelectedIndex(3));
            view.MoveCursor(-10, 3);
            Assert.Equal(0, view.SelectedIndex(3));
            view.MoveCursor(1, 3);
            view.MoveCursor(1, 3);
            Assert.Equal(2, view.SelectedIndex(3));
            view.MoveCursor(1, 3);
            Assert.Equal(2, view.SelectedIndex(3));
        }

        [Fact]
        public void CraftListPagesRevealLateItems()
        {
            var view = new InventoryView { PageSize = 6 };
            Assert.Equal(2, view.PageCount(10));
            view.NextPage(10);
            Assert.Equal(6, view.SelectedIndex(10));
        }

        [Fact]
        public void SetPageClampsToRange()
        {
            var view = new InventoryView { PageSize = 15 };
            view.SetPage(5, 30);
            Assert.Equal(1, view.Page);
            view.SetPage(-3, 30);
            Assert.Equal(0, view.Page);
            view.SetPage(0, 0);
            Assert.Equal(0, view.Page);
        }

        [Fact]
        public void LabelsAreFriendly()
        {
            Assert.Equal("Bandagem", InventoryLabels.DisplayName("Bandage"));
            Assert.Equal("Comida enlatada", InventoryLabels.DisplayName("CannedFood"));
            Assert.Equal("Balas 9mm", InventoryLabels.DisplayName("AMMO:WEAPON_PISTOL"));
            Assert.Equal("Balas 9mm", InventoryLabels.DisplayName("AMMO:9MM"));
            Assert.Equal("Morfina", InventoryLabels.DisplayName("Morphine"));
            Assert.Equal("Bancada portatil", InventoryLabels.DisplayName("Workbench"));
            Assert.Equal("Colete", InventoryLabels.DisplayName("Vest"));
            Assert.Equal("Soro fisiologico", InventoryLabels.DisplayName("SalineBag"));
            Assert.Equal("Sulfato ferroso", InventoryLabels.DisplayName("IronTablets"));
            Assert.Equal("Corda", InventoryLabels.DisplayName("Rope"));
            Assert.Equal("Lona", InventoryLabels.DisplayName("Canvas"));
            Assert.Equal("Fibra de carbono", InventoryLabels.DisplayName("CarbonFiber"));
            Assert.Equal("Fita adesiva", InventoryLabels.DisplayName("DuctTape"));
            Assert.Equal("Garrafa vazia", InventoryLabels.DisplayName("EmptyBottle"));
            Assert.Equal("Tabua", InventoryLabels.DisplayName("Plank"));
            Assert.Equal("Alcool", InventoryLabels.DisplayName("Alcohol"));
            Assert.Equal("Carne crua", InventoryLabels.DisplayName("RawMeat"));
            Assert.Equal("Carne cozida", InventoryLabels.DisplayName("CookedMeat"));
            Assert.Equal("Bomba caseira", InventoryLabels.DisplayName("PipeBomb"));
            Assert.Equal("Bolsa de soro IV", InventoryLabels.DisplayName("IVSalineBag"));
            Assert.True(InventoryLabels.IsUsable("CookedMeat"));
            Assert.True(InventoryLabels.IsUsable("PipeBomb"));
            Assert.False(InventoryLabels.IsUsable("Wood"));
            Assert.Equal("Areia", InventoryLabels.DisplayName("Sand"));
            Assert.Equal("Cement", InventoryLabels.DisplayName("Cement"));
            Assert.Equal("Pedra", InventoryLabels.DisplayName("Stone"));
            Assert.Equal("Bloco de areia 5", InventoryLabels.DisplayName("BUILD_SANDBLOCK_5"));
            Assert.Equal("Barricada de madeira", InventoryLabels.DisplayName("BUILD_WOODENBARRICADE"));
            Assert.Equal("Balas 9mm", InventoryLabels.DisplayName("AMMO:WEAPON_PISTOL"));
            Assert.Equal("Balas 9mm", InventoryLabels.DisplayName("AMMO:9MM"));
            Assert.Equal("Carabina", InventoryLabels.DisplayName("WEAPON_CARBINERIFLE"));
            Assert.True(InventoryLabels.IsUsable("SalineBag"));
            Assert.True(InventoryLabels.IsUsable("IronTablets"));
            Assert.True(InventoryLabels.IsUsable("Vest"));
            Assert.True(InventoryLabels.IsUsable("Morphine"));
            Assert.True(InventoryLabels.IsUsable("Bandage"));
            Assert.False(InventoryLabels.IsUsable("WEAPON_PISTOL"));
            Assert.False(InventoryLabels.IsUsable("AMMO:WEAPON_PISTOL"));
        }

        [Fact]
        public void ShortTruncatesForGridCells()
        {
            Assert.Equal("Agua", InventoryLabels.Short("Agua"));
            Assert.Equal("Sulfato ferro...", InventoryLabels.Short("Sulfato ferroso"));
            Assert.Equal("?", InventoryLabels.Short(null));
            Assert.Equal("?", InventoryLabels.Short(""));
        }
    }
}
