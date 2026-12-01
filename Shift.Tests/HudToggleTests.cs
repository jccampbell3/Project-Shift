using Shift.Core;

namespace Shift.Tests;

public class HudToggleTests
{
    [Fact]
    public void Details_AreHiddenByDefault()
    {
        Assert.False(new HudToggle().DetailsShown);
    }

    [Fact]
    public void CanStartShown()
    {
        Assert.True(new HudToggle(detailsShown: true).DetailsShown);
    }

    [Fact]
    public void Toggle_FlipsEachTime_AndReturnsTheNewValue()
    {
        var toggle = new HudToggle();

        Assert.True(toggle.Toggle());
        Assert.True(toggle.DetailsShown);
        Assert.False(toggle.Toggle());
        Assert.False(toggle.DetailsShown);
    }

    [Fact]
    public void Changed_FiresWithTheNewValue()
    {
        var toggle = new HudToggle();
        var seen = new List<bool>();
        toggle.Changed += seen.Add;

        toggle.Toggle();
        toggle.Toggle();

        Assert.Equal(new[] { true, false }, seen);
    }

    [Fact]
    public void Set_ToTheSameValue_FiresNothing()
    {
        var toggle = new HudToggle();
        int fired = 0;
        toggle.Changed += _ => fired++;

        toggle.Set(false);
        toggle.Set(true);
        toggle.Set(true);

        Assert.Equal(1, fired);
        Assert.True(toggle.DetailsShown);
    }
}
