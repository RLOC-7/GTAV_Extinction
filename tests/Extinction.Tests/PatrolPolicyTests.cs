using Extinction.Core;
using Extinction.Survivors;
using Xunit;

namespace Extinction.Tests
{
    public class PatrolPolicyTests
    {
        [Fact]
        public void NextWaypointStaysInRing()
        {
            var anchor = new WorldPosition(100f, 200f, 30f);
            var wp = PatrolPolicy.NextWaypoint(anchor, 40f, 0.0, 1.0);
            Assert.Equal(140f, wp.X, 3);
            Assert.Equal(200f, wp.Y, 3);
            Assert.Equal(30f, wp.Z, 3);
            var near = PatrolPolicy.NextWaypoint(anchor, 40f, 0.5, 0.0);
            Assert.Equal(100f - 12f, near.X, 3);
            Assert.InRange(anchor.DistanceTo(near), 0f, 40f);
        }

        [Fact]
        public void ArrivedRespectsRadius()
        {
            Assert.True(PatrolPolicy.Arrived(2f, 3f));
            Assert.False(PatrolPolicy.Arrived(5f, 3f));
            Assert.False(PatrolPolicy.Arrived(0f, 0f));
        }

        [Fact]
        public void ShouldSpawnPatrolGates()
        {
            Assert.True(PatrolPolicy.ShouldSpawnPatrol(0.1, 0.3, 0, 4));
            Assert.False(PatrolPolicy.ShouldSpawnPatrol(0.5, 0.3, 0, 4));
            Assert.False(PatrolPolicy.ShouldSpawnPatrol(0.1, 0.3, 4, 4));
            Assert.False(PatrolPolicy.ShouldSpawnPatrol(0.1, 0.0, 0, 4));
        }

        [Fact]
        public void GroupSizeStaysInRange()
        {
            Assert.Equal(2, PatrolPolicy.GroupSize(0.0, 2, 4));
            Assert.Equal(4, PatrolPolicy.GroupSize(0.99, 2, 4));
            Assert.Equal(2, PatrolPolicy.GroupSize(0.9, 2, 2));
        }
    }
}
