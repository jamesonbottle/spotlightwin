using Spotlight.Core.Settings;
using Xunit;

namespace Spotlight.Core.Tests;

public sealed class SettingsStoreTests : IDisposable
{
    private readonly string _folder = Path.Combine(Path.GetTempPath(), Path.GetRandomFileName());

    private string Stored => Path.Combine(_folder, UserData.SettingsFile);

    public void Dispose()
    {
        if (Directory.Exists(_folder))
        {
            Directory.Delete(_folder, recursive: true);
        }
    }

    [Fact]
    public void OnlyAppsAreSearchedBeforeAnythingIsStored()
    {
        var settings = new SettingsStore(_folder).Load(out var invalid);

        Assert.True(settings.AppsOnly);
        Assert.False(invalid);
    }

    [Fact]
    public async Task UserAppsOnlyIsOffUntilChosenAndIsKept()
    {
        var store = new SettingsStore(_folder);
        Assert.False(store.Load(out _).UserAppsOnly);

        await store.SaveAsync(new AppSettings { UserAppsOnly = true }, TestContext.Current.CancellationToken);

        Assert.True(store.Load(out _).UserAppsOnly);
    }

    [Fact]
    public async Task TheWindowsKeyIsLeftToTheSystemUntilChosenAndIsKept()
    {
        var store = new SettingsStore(_folder);
        Assert.False(store.Load(out _).OpensWithWinKey);

        await store.SaveAsync(new AppSettings { OpensWithWinKey = true }, TestContext.Current.CancellationToken);

        Assert.True(store.Load(out _).OpensWithWinKey);
    }

    [Theory]
    [InlineData(true, true, true)]
    [InlineData(false, true, false)]
    [InlineData(true, false, false)]
    public void UserAppsOnlyNarrowsAppsOnly(bool appsOnly, bool userAppsOnly, bool expected) =>
        Assert.Equal(expected, new AppSettings { AppsOnly = appsOnly, UserAppsOnly = userAppsOnly }.NarrowsToUserApps);

    [Fact]
    public async Task TheListedToolsAreStandardUntilChosenAndAreKept()
    {
        var store = new SettingsStore(_folder);
        Assert.Equal(ToolList.Standard, store.Load(out _).Tools);

        await store.SaveAsync(new AppSettings { Tools = ToolList.MostUsed }, TestContext.Current.CancellationToken);

        Assert.Equal(ToolList.MostUsed, store.Load(out _).Tools);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task WhatIsSavedIsLoaded(bool appsOnly)
    {
        var store = new SettingsStore(_folder);

        // Twice: the second save replaces a file that is there.
        await store.SaveAsync(new AppSettings { AppsOnly = !appsOnly }, TestContext.Current.CancellationToken);
        await store.SaveAsync(new AppSettings { AppsOnly = appsOnly }, TestContext.Current.CancellationToken);

        Assert.Equal(appsOnly, new SettingsStore(_folder).Load(out var invalid).AppsOnly);
        Assert.False(invalid);
        Assert.False(File.Exists(Path.Combine(_folder, UserData.SettingsTemporaryFile)));
    }

    [Theory]
    [InlineData("{}", false)]
    [InlineData("{\"unknown\": 1}", false)]
    [InlineData("", true)]
    [InlineData("null", true)]
    [InlineData("{\"appsOnly\": \"no\"}", true)]
    public void WhatCannotBeReadGivesTheDefaults(string text, bool expected)
    {
        Directory.CreateDirectory(_folder);
        File.WriteAllText(Stored, text);

        var settings = new SettingsStore(_folder).Load(out var invalid);

        Assert.True(settings.AppsOnly);
        Assert.Equal(expected, invalid);
    }
}
