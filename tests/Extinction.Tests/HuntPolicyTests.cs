using Extinction.World;
using Xunit;

namespace Extinction.Tests
{
    public class HuntPolicyTests
    {
        [Theory]
        [InlineData("a_c_deer", true)]
        [InlineData("A_C_BOAR", true)]
        [InlineData("a_c_coyote", true)]
        [InlineData("a_m_y_runner_01", false)]
        [InlineData("", false)]
        public void IsAnimalModel(string model, bool expected)
        {
            Assert.Equal(expected, HuntPolicy.IsAnimalModel(model));
        }

        [Theory]
        [InlineData("a_c_deer", 3)]
        [InlineData("a_c_boar", 2)]
        [InlineData("a_c_coyote", 1)]
        [InlineData("a_c_rabbit", 1)]
        [InlineData("a_m_y_runner_01", 0)]
        public void SkinYield(string model, int expected)
        {
            Assert.Equal(expected, HuntPolicy.SkinYield(model));
        }
    }
}
