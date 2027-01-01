using Spotlight.Core.Models;
using Spotlight.Core.Options;
using Spotlight.Core.Settings;
using Spotlight.Core.Ranking;
using Xunit;

namespace Spotlight.Core.Tests;

public sealed class ShellLinksTests
{
    private const string Folder = "/system";

    private static readonly ShellLinkOptions Options = new()
    {
        Links =
        [
            new ShellLink { Name = "Services", File = "services.msc" },
            new ShellLink { Name = "Credential Manager", File = "control.exe", Arguments = "/name x" },
            new ShellLink { Name = "Group Policy Editor", File = "gpedit.msc" },
        ],
    };

    private static IReadOnlyList<SearchItem> Find(params string[] missing) =>
        ShellLinks.Find(Options, [Folder], path => !missing.Contains(Path.GetFileName(path)));

    [Fact]
    public void ALinkWhoseFileIsMissingIsNotListed() =>
        Assert.Equal(["Services", "Credential Manager"], Find("gpedit.msc").Select(link => link.Name));

    [Fact]
    public void ALinkIsAnAppThatKeepsItsArguments()
    {
        var link = Find()[1];

        Assert.Equal(Category.App, link.Category);
        Assert.Equal(Path.Combine(Folder, "control.exe"), link.Path);
        Assert.Equal("/name x", link.Arguments);
        Assert.Null(link.TargetPath);
    }

    [Theory]
    [InlineData("services", null)]
    [InlineData("Local Services", "services.msc")]
    public void AnAppStandsForItsLink(string name, string? target)
    {
        var app = new SearchItem(
            "app", name, Category.App, TargetPath: target is null ? null : Path.Combine(Folder, target));

        Assert.DoesNotContain(ShellLinks.NotAmong(Find(), [app]), link => link.Name == "Services");
    }

    [Fact]
    public void AnAppThatStartsTheHostLeavesLinksWithArguments()
    {
        var app = new SearchItem("app", "Panel", Category.App, TargetPath: Path.Combine(Folder, "control.exe"));
        var link = Find()[1];

        Assert.Contains(link, ShellLinks.NotAmong(Find(), [app]));
        Assert.False(new AppRepresentation([app], new FileTypeOptions()).Covers(link));
    }

    [Fact]
    public void ATaskIsAnAppThatCannotRunAsAdministrator()
    {
        var task = Assert.Single(ShellLinks.Tasks([("Create partitions", "::{a}")]));

        Assert.Equal(Category.App, task.Category);
        Assert.Equal("::{a}", task.ShellName);
        Assert.False(Elevation.Offers(task, new FileTypeOptions()));
    }

    [Fact]
    public void TasksWithoutANameOrWithARepeatedOneAreLeftOut() =>
        Assert.Equal(
            ["::{a}"],
            ShellLinks.Tasks([("Mouse", "::{a}"), ("mouse", "::{b}"), (" ", "::{c}"), ("Keys", "")])
                .Select(task => task.ShellName));

    [Fact]
    public void ASavedTaskKeepsItsShellName()
    {
        var saved = new SavedItems();
        saved.Toggle(ShellLinks.Tasks([("Mouse", "::{a}")])[0]);

        var loaded = new SavedItems();
        loaded.Load(saved.Serialize());

        Assert.Equal("::{a}", Assert.Single(loaded.Items).ShellName);
    }

    [Theory]
    [InlineData(ToolList.Standard, "App,Services,Credential Manager,Group Policy Editor")]
    [InlineData(ToolList.All, "App,Services,Credential Manager,Group Policy Editor,Mouse")]
    [InlineData(ToolList.MostUsed, "App,Services,Mouse")]
    public void TheListHoldsTheToolsThatWereChosen(ToolList choice, string expected)
    {
        var app = new SearchItem("app", "App", Category.App);
        var tasks = ShellLinks.Tasks([("Mouse", "::{a}")]);

        var listed = ShellLinks.Listed(
            [app, .. Find()], tasks, choice, tool => tool.Name is "Services" or "Mouse");

        Assert.Equal(expected.Split(','), listed.Select(item => item.Name));
    }

    [Fact]
    public void MostUsedDropsAListedLinkThatWasNeverOpened() =>
        Assert.Empty(ShellLinks.Listed(Find(), [], ToolList.MostUsed, _ => false));

    [Fact]
    public void EveryDefaultLinkHasItsOwnName()
    {
        var names = new ShellLinkOptions().Links.Select(link => link.Name).ToList();

        Assert.Equal(names.Count, names.Distinct(StringComparer.OrdinalIgnoreCase).Count());
    }
}
