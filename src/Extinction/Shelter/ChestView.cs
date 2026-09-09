namespace Extinction.Shelter
{
    public sealed class ChestView
    {
        public bool RightFocus { get; private set; }

        public int LeftCursor { get; private set; }

        public int RightCursor { get; private set; }

        public int QtyIndex { get; private set; }

        public int Quantity => QtyIndex == 0 ? 1 : QtyIndex == 1 ? 5 : int.MaxValue;

        public string QuantityLabel => QtyIndex == 0 ? "1" : QtyIndex == 1 ? "5" : "Tudo";

        public void Reset()
        {
            RightFocus = false;
            LeftCursor = 0;
            RightCursor = 0;
            QtyIndex = 0;
        }

        public void CycleQty()
        {
            QtyIndex = (QtyIndex + 1) % 3;
        }

        public void SwitchFocus()
        {
            RightFocus = !RightFocus;
        }

        public void Clamp(int leftCount, int rightCount)
        {
            if (LeftCursor >= leftCount) LeftCursor = System.Math.Max(0, leftCount - 1);
            if (RightCursor >= rightCount) RightCursor = System.Math.Max(0, rightCount - 1);
            if (LeftCursor < 0) LeftCursor = 0;
            if (RightCursor < 0) RightCursor = 0;
        }

        public void Move(int delta, int leftCount, int rightCount)
        {
            Clamp(leftCount, rightCount);
            if (RightFocus)
            {
                RightCursor = System.Math.Max(0, System.Math.Min(System.Math.Max(0, rightCount - 1), RightCursor + delta));
            }
            else
            {
                LeftCursor = System.Math.Max(0, System.Math.Min(System.Math.Max(0, leftCount - 1), LeftCursor + delta));
            }
        }
    }
}
