using Shift.Core;

namespace Shift.Tests;

public class HubTeleportTests
{
    [Fact]
    public void Defaults_AreAFiveMinuteCooldown_AndAOneAndAHalfSecondChannel()
    {
        var teleport = new HubTeleport();
        Assert.Equal(300f, teleport.Cooldown);
        Assert.Equal(1.5f, teleport.ChannelTime);
        Assert.True(teleport.IsReady);
    }

    [Fact]
    public void Channel_Finishes_AfterTheChannelTime_ThenTheCooldownStarts()
    {
        var teleport = new HubTeleport();
        int completed = 0;
        teleport.Completed += () => completed++;

        Assert.Equal(HubTeleportStart.Started, teleport.TryStart(inRift: false, inHub: false));
        Assert.False(teleport.Update(1.0f));
        Assert.Equal(1.0f / 1.5f, teleport.ChannelProgress, 3);
        Assert.True(teleport.Update(0.5f));

        Assert.Equal(1, completed);
        Assert.False(teleport.IsChanneling);
        Assert.Equal(300f, teleport.CooldownLeft);
    }

    [Fact]
    public void NotAllowed_InRifts_OrInTheHub()
    {
        var teleport = new HubTeleport();
        Assert.Equal(HubTeleportStart.InRift, teleport.TryStart(inRift: true, inHub: false));
        Assert.Equal(HubTeleportStart.AlreadyInHub, teleport.TryStart(inRift: false, inHub: true));
        Assert.False(teleport.IsChanneling);
    }

    [Fact]
    public void OnCooldown_CantStart_UntilFiveMinutesPass()
    {
        var teleport = new HubTeleport();
        teleport.TryStart(false, false);
        teleport.Update(1.5f);

        Assert.Equal(HubTeleportStart.OnCooldown, teleport.TryStart(false, false));
        teleport.Update(299f);
        Assert.Equal(HubTeleportStart.OnCooldown, teleport.TryStart(false, false));
        teleport.Update(1f);
        Assert.Equal(HubTeleportStart.Started, teleport.TryStart(false, false));
    }

    [Fact]
    public void Cancel_StopsTheChannel_WithNoCooldown()
    {
        var teleport = new HubTeleport();
        int cancelled = 0;
        teleport.Cancelled += () => cancelled++;
        teleport.TryStart(false, false);
        teleport.Update(1f);

        Assert.True(teleport.Cancel());
        Assert.False(teleport.IsChanneling);
        Assert.True(teleport.IsReady);
        Assert.Equal(1, cancelled);
        Assert.False(teleport.Cancel());
        Assert.False(teleport.Update(5f));
    }

    [Fact]
    public void StartingTwice_SaysAlreadyChanneling()
    {
        var teleport = new HubTeleport();
        teleport.TryStart(false, false);
        Assert.Equal(HubTeleportStart.AlreadyChanneling, teleport.TryStart(false, false));
    }

    [Fact]
    public void Cooldown_KeepsCountingWithNoChannel()
    {
        var teleport = new HubTeleport(cooldown: 10f, channelTime: 0f);
        teleport.TryStart(false, false);
        teleport.Update(0f);
        teleport.Update(4f);
        Assert.Equal(6f, teleport.CooldownLeft);
    }

    [Theory]
    [InlineData(120f, 120f, true)]
    [InlineData(-5f, 0f, false)]
    [InlineData(9999f, 300f, false)]
    [InlineData(float.NaN, 0f, false)]
    public void RestoreCooldown_ClampsBadValues(float saved, float expected, bool unchanged)
    {
        var teleport = new HubTeleport();
        Assert.Equal(unchanged, teleport.RestoreCooldown(saved));
        Assert.Equal(expected, teleport.CooldownLeft);
    }

    [Theory]
    [InlineData(0f, "Ready")]
    [InlineData(-1f, "Ready")]
    [InlineData(300f, "5:00")]
    [InlineData(299.2f, "5:00")]
    [InlineData(65f, "1:05")]
    [InlineData(0.3f, "0:01")]
    public void FormatCooldown_ShowsMinutesAndSeconds(float seconds, string expected)
    {
        Assert.Equal(expected, HubTeleport.FormatCooldown(seconds));
    }

    [Fact]
    public void Constructor_RejectsNegativeTimes()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new HubTeleport(cooldown: -1));
        Assert.Throws<ArgumentOutOfRangeException>(() => new HubTeleport(channelTime: -1));
    }
}
