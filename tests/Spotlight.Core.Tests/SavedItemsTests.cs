using Spotlight.Core.Models;
using Xunit;

namespace Spotlight.Core.Tests;

public sealed class SavedItemsTests
{
    private static readonly SearchItem Link = new("link:Editor", "Editor", Category.App, "/editor.msc")
    {
        Arguments = "/s",
    };

    [Fact]
    public void ASecondToggleRemovesTheItem()
    {
        var saved = new SavedItems();

        saved.Toggle(Link);
        Assert.True(saved.Contains(Link));

        saved.Toggle(Link with { Name = "Renamed" });
        Assert.Empty(saved.Items);
    }

    [Fact]
    public void WhatIsSavedIsLoaded()
    {
        var saved = new SavedItems();
        var app = new SearchItem("Vendor.App_x!App", "App", Category.App);
        saved.Toggle(Link);
        saved.Toggle(app);

        var loaded = new SavedItems();
        loaded.Load(saved.Serialize());

        Assert.Equal([Link, app], loaded.Items);
    }

    [Theory]
    [InlineData("not json")]
    [InlineData("null")]
    [InlineData("[null, {}]")]
    public void DamagedDataGivesNothing(string text)
    {
        var saved = new SavedItems();

        saved.Load(System.Text.Encoding.UTF8.GetBytes(text));

        Assert.Empty(saved.Items);
    }
}
