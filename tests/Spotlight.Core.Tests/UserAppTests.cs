using Spotlight.Core;
using Spotlight.Core.Models;
using Spotlight.Core.Options;
using Spotlight.Core.Ranking;
using Xunit;

namespace Spotlight.Core.Tests;

public sealed class UserAppTests
{
    private const string Folder = "/menu/";

    [Fact]
    public void AShortcutIsListedAsAnAppUnderItsName()
    {
        var app = ProgramShortcuts.AsApp(Folder + "Paint.lnk");

        Assert.Equal("Paint", app.Name);
        Assert.Equal(Category.App, app.Category);
    }

    [Theory]
    [InlineData(true, "System Tools", "Task Manager.lnk")]
    [InlineData(true, "accessories", "Deeper", "Paint.lnk")]
    [InlineData(false, "Games", "Chess.lnk")]
    [InlineData(false, "Maintenance.lnk")]
    public void SomeStartMenuFoldersAreLeftOut(bool excluded, params string[] parts)
    {
        var path = Path.Combine([Folder, .. parts]);

        Assert.Equal(
            excluded, ProgramShortcuts.IsInFolder(path, Folder, new ShortcutOptions().ExcludedUserAppFolders));
    }

    [Theory]
    [InlineData("tool.exe")]
    [InlineData("tool.lnk")]
    public void TheSameFileFromTheFileSearchIsHidden(string name)
    {
        var apps = new AppRepresentation([ProgramShortcuts.AsApp(Folder + name)], new FileTypeOptions());

        Assert.True(apps.Covers(new SearchItem("hit", name, Category.LooseExecutable, Folder + name)));
    }

    [Theory]
    [InlineData("game.url", false)]
    [InlineData("tool.lnk", true)]
    public void RunAsAdministratorGoesByTheFile(string name, bool offered) =>
        Assert.Equal(offered, Elevation.Offers(ProgramShortcuts.AsApp(Folder + name), new FileTypeOptions()));
}
