using Shift.Core;

namespace Shift.Tests;

public class HealthMathTests
{
    [Theory]
    [InlineData(50, 100, 50)]   // within range: unchanged
    [InlineData(0, 100, 0)]     // exactly zero
    [InlineData(100, 100, 100)] // exactly max
    [InlineData(-25, 100, 0)]   // below zero: clamped up to 0
    [InlineData(150, 100, 100)] // above max: clamped down to max
    [InlineData(10, 0, 0)]      // max of zero always gives zero
    public void Clamp_KeepsHealthBetweenZeroAndMax(int health, int maxHealth, int expected)
    {
        Assert.Equal(expected, HealthMath.Clamp(health, maxHealth));
    }

    [Fact]
    public void Clamp_NegativeMaxHealth_Throws()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => HealthMath.Clamp(10, -1));
    }
}
