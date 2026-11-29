using Shift.Core;

namespace Shift.Tests;

public class AreaLoaderTests
{
    [Fact]
    public void CreateDefault_StartsInHub()
    {
        var loader = AreaLoader.CreateDefault();

        Assert.Equal(AreaLoader.HubId, loader.StartAreaId);
        Assert.Equal(AreaLoader.HubId, loader.CurrentArea.Id);
        Assert.Equal(AreaLoader.HubScenePath, loader.CurrentArea.ScenePath);
    }

    [Fact]
    public void CreateDefault_RegistersOnlyHub()
    {
        var loader = AreaLoader.CreateDefault();

        var area = Assert.Single(loader.Areas);
        Assert.Equal(AreaLoader.HubId, area.Id);
    }

    [Fact]
    public void Register_NewArea_CanBeFound()
    {
        var loader = AreaLoader.CreateDefault();
        var forest = new AreaDefinition("forest", "res://Forest.tscn");

        loader.Register(forest);

        Assert.True(loader.Contains("forest"));
        Assert.Equal(forest, loader.Get("forest"));
        Assert.Equal(2, loader.Areas.Count);
    }

    [Fact]
    public void Register_DoesNotChangeCurrentArea()
    {
        var loader = AreaLoader.CreateDefault();

        loader.Register(new AreaDefinition("forest", "res://Forest.tscn"));

        Assert.Equal(AreaLoader.HubId, loader.CurrentArea.Id);
    }

    [Fact]
    public void Register_DuplicateId_Throws()
    {
        var loader = AreaLoader.CreateDefault();

        Assert.Throws<InvalidOperationException>(
            () => loader.Register(new AreaDefinition("hub", "res://Other.tscn")));
    }

    [Fact]
    public void Register_DuplicateIdWithDifferentCase_Throws()
    {
        var loader = AreaLoader.CreateDefault();

        Assert.Throws<InvalidOperationException>(
            () => loader.Register(new AreaDefinition("HUB", "res://Other.tscn")));
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void Register_BlankId_Throws(string id)
    {
        var loader = AreaLoader.CreateDefault();

        Assert.Throws<ArgumentException>(
            () => loader.Register(new AreaDefinition(id, "res://Forest.tscn")));
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void Register_BlankScenePath_Throws(string path)
    {
        var loader = AreaLoader.CreateDefault();

        Assert.Throws<ArgumentException>(
            () => loader.Register(new AreaDefinition("forest", path)));
    }

    [Fact]
    public void Register_Null_Throws()
    {
        var loader = AreaLoader.CreateDefault();

        Assert.Throws<ArgumentNullException>(() => loader.Register(null!));
    }

    [Fact]
    public void Get_UnknownId_Throws()
    {
        var loader = AreaLoader.CreateDefault();

        Assert.Throws<KeyNotFoundException>(() => loader.Get("nowhere"));
    }

    [Fact]
    public void Contains_UnknownOrBlankId_IsFalse()
    {
        var loader = AreaLoader.CreateDefault();

        Assert.False(loader.Contains("nowhere"));
        Assert.False(loader.Contains(""));
    }

    [Fact]
    public void ChangeArea_ToRegisteredArea_UpdatesCurrentArea()
    {
        var loader = AreaLoader.CreateDefault();
        loader.Register(new AreaDefinition("forest", "res://Forest.tscn"));

        var result = loader.ChangeArea("forest");

        Assert.Equal("forest", result.Id);
        Assert.Equal("forest", loader.CurrentArea.Id);
        Assert.Equal(AreaLoader.HubId, loader.StartAreaId);
    }

    [Fact]
    public void ChangeArea_ToUnknownArea_ThrowsAndKeepsCurrentArea()
    {
        var loader = AreaLoader.CreateDefault();

        Assert.Throws<KeyNotFoundException>(() => loader.ChangeArea("nowhere"));
        Assert.Equal(AreaLoader.HubId, loader.CurrentArea.Id);
    }
}
