using Extinction.Zombies;
using Xunit;

namespace Extinction.Tests
{
    public class ChaseRetaskPolicyTests
    {
        [Fact]
        public void FreshChaseAlwaysRetasks()
        {
            Assert.True(ChaseRetaskPolicy.ShouldRetask(
                nowMs: 100,
                lastTaskMs: 0,
                movedDistance: 0f,
                retaskDistance: 3f,
                retaskIntervalMs: 1500));
        }

        [Fact]
        public void DoesNotRetaskWithinIntervalAndDistance()
        {
            Assert.False(ChaseRetaskPolicy.ShouldRetask(
                nowMs: 1000,
                lastTaskMs: 500,
                movedDistance: 1f,
                retaskDistance: 3f,
                retaskIntervalMs: 1500));
        }

        [Fact]
        public void RetasksAfterIntervalEvenWhenClose()
        {
            Assert.True(ChaseRetaskPolicy.ShouldRetask(
                nowMs: 2100,
                lastTaskMs: 500,
                movedDistance: 0f,
                retaskDistance: 3f,
                retaskIntervalMs: 1500));
        }

        [Fact]
        public void RetasksWhenTargetDriftedFar()
        {
            Assert.True(ChaseRetaskPolicy.ShouldRetask(
                nowMs: 900,
                lastTaskMs: 500,
                movedDistance: 3.2f,
                retaskDistance: 3f,
                retaskIntervalMs: 1500));
        }

        [Fact]
        public void RetasksExactlyAtBoundaries()
        {
            Assert.True(ChaseRetaskPolicy.ShouldRetask(
                nowMs: 2000,
                lastTaskMs: 500,
                movedDistance: 3f,
                retaskDistance: 3f,
                retaskIntervalMs: 1500));
        }

        [Fact]
        public void ZeroIntervalAlwaysRetasks()
        {
            Assert.True(ChaseRetaskPolicy.ShouldRetask(
                nowMs: 600,
                lastTaskMs: 500,
                movedDistance: 0f,
                retaskDistance: 3f,
                retaskIntervalMs: 0));
        }

        [Fact]
        public void NegativeClockValuesKeepTheRetaskInterval()
        {
            Assert.False(ChaseRetaskPolicy.ShouldRetask(
                nowMs: -900,
                lastTaskMs: -1000,
                hasPreviousTask: true,
                movedDistance: 0f,
                retaskDistance: 3f,
                retaskIntervalMs: 200));
            Assert.True(ChaseRetaskPolicy.ShouldRetask(
                nowMs: -800,
                lastTaskMs: -1000,
                hasPreviousTask: true,
                movedDistance: 0f,
                retaskDistance: 3f,
                retaskIntervalMs: 200));
        }
    }
}