using Extinction.Shelter;
using Xunit;

namespace Extinction.Tests
{
    public class ChestViewTests
    {
        [Fact]
        public void QtyCyclesOneFiveAll()
        {
            var view = new ChestView();
            Assert.Equal(1, view.Quantity);
            Assert.Equal("1", view.QuantityLabel);
            view.CycleQty();
            Assert.Equal(5, view.Quantity);
            view.CycleQty();
            Assert.Equal(int.MaxValue, view.Quantity);
            Assert.Equal("Tudo", view.QuantityLabel);
            view.CycleQty();
            Assert.Equal(1, view.Quantity);
        }

        [Fact]
        public void FocusSwitchesColumns()
        {
            var view = new ChestView();
            view.Move(2, 5, 3);
            Assert.Equal(2, view.LeftCursor);
            view.SwitchFocus();
            view.Move(5, 5, 3);
            Assert.Equal(2, view.RightCursor);
            view.Clamp(1, 0);
            Assert.Equal(0, view.LeftCursor);
        }
    }
}
