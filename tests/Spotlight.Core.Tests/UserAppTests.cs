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
        var app = App("Paint.lnk");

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

    private static SearchItem App(string name) =>
        ProgramShortcuts.AsApp(Folder + name, Path.GetFileNameWithoutExtension(name));

    [Theory]
    [InlineData("tool.exe")]
    [InlineData("tool.lnk")]
    public void TheSameFileFromTheFileSearchIsHidden(string name)
    {
        var apps = new AppRepresentation([App(name)], new FileTypeOptions());

        Assert.True(apps.Covers(new SearchItem("hit", name, Category.LooseExecutable, Folder + name)));
    }

    [Theory]
    [InlineData("explorer.exe", "Windows Explorer", "Windows Explorer")]
    [InlineData("explorer.exe", " ", null)]
    [InlineData("tool.exe", "tool.exe", null)]
    [InlineData("Editor.lnk", null, "Editor")]
    public void AProgramNeedsATitleOfItsOwn(string name, string? description, string? expected) =>
        Assert.Equal(expected, ProgramShortcuts.TitleOf(Folder + name, () => description));

    [Fact]
    public void EveryTitledAppAndShellLinkIsListed()
    {
        var paint = new SearchItem("paint-id", "Paint", Category.App, TargetPath: Folder + "mspaint.exe");
        var bare = new SearchItem("bare-id", "helper.exe", Category.App);
        SearchItem[] shortcuts = [App("Paint.lnk"), App("mspaint.exe"), App("Portable Tool.lnk")];
        SearchItem[] links = [App("Group Policy Editor.msc"), App("Portable Tool.msc")];

        var all = AppList.All([paint, bare], shortcuts, links);

        Assert.Equal(["Paint", "Portable Tool", "Group Policy Editor"], all.Select(app => app.Name));
    }

    [Theory]
    [InlineData("game.url", false)]
    [InlineData("tool.lnk", true)]
    public void RunAsAdministratorGoesByTheFile(string name, bool offered) =>
        Assert.Equal(offered, Elevation.Offers(App(name), new FileTypeOptions()));
}
