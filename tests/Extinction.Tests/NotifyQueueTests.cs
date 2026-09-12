using Extinction.UI;
using Xunit;

namespace Extinction.Tests
{
    public class NotifyQueueTests
    {
        [Fact]
        public void ShowsAndExpires()
        {
            var q = new NotifyQueue();
            q.Show("a", 1000, 4000);
            q.Show("b", 2000, 4000);
            Assert.Equal(2, q.Visible(3000).Count);
            Assert.Single(q.Visible(5000));
            Assert.Equal("b", q.Visible(5000)[0].Text);
            Assert.Empty(q.Visible(7000));
        }

        [Fact]
        public void CapsVisible()
        {
            var q = new NotifyQueue { MaxVisible = 2 };
            q.Show("a", 0, 99999);
            q.Show("b", 0, 99999);
            q.Show("c", 0, 99999);
            var visible = q.Visible(1);
            Assert.Equal(2, visible.Count);
            Assert.Equal("b", visible[0].Text);
            Assert.Equal("c", visible[1].Text);
        }

        [Fact]
        public void IgnoresEmpty()
        {
            var q = new NotifyQueue();
            q.Show(null, 0, 1000);
            q.Show(string.Empty, 0, 1000);
            Assert.Equal(0, q.Count);
        }
    }
}
