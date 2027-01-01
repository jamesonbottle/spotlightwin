using Spotlight.Core.Models;
using Xunit;

namespace Spotlight.Core.Tests;

public sealed class PinnedListTests
{
    private static SearchItem Item(string name, Category category = Category.App) => new(name, name, category);

    private static string[] Names(IReadOnlyList<SearchItem> items) => items.Select(item => item.Name).ToArray();

    [Fact]
    public void SavedItemsOfAnyKindComeFirstAndStayInTheFullList()
    {
        SearchItem[] apps = [Item("Paint"), Item("Calculator")];
        SearchItem[] saved = [Item("Paint"), Item("notes.txt", Category.File)];

        var list = PinnedList.Arrange(saved, [], apps, new ListTitles("Pinned", "Most used", "All"));

        Assert.Equal(["Pinned", "notes.txt", "Paint", "All", "Calculator", "Paint"], Names(list));
        Assert.Equal(["Pinned", "All"], Names(list.Where(item => item.IsHeader).ToArray()));
    }

    [Fact]
    public void NothingSavedLeavesTheAppsWithoutHeadings()
    {
        var titles = new ListTitles("Pinned", "Most used", "All");

        var list = PinnedList.Arrange([], [], [Item("Paint"), Item("Calculator")], titles);

        Assert.Equal(["Calculator", "Paint"], Names(list));
    }

    [Fact]
    public void TheMostUsedAppsStandAboveTheWholeListAndBelowTheSaved()
    {
        SearchItem[] apps = [Item("Calculator"), Item("Paint"), Item("Notepad"), Item("Clock")];
        var scores = new Dictionary<string, double> { ["Paint"] = 1, ["Notepad"] = 3, ["Clock"] = 5 };
        SearchItem[] saved = [apps[3]];

        var frequent = PinnedList.MostUsed(apps, saved, app => scores.GetValueOrDefault(app.Name), 5);
        var list = PinnedList.Arrange(saved, frequent, apps, new ListTitles("Pinned", "Most used", "All"));

        Assert.Equal(
            ["Pinned", "Clock", "Most used", "Notepad", "Paint", "All", "Calculator", "Clock", "Notepad", "Paint"],
            Names(list));
    }

    [Fact]
    public void OnlyTheAskedCountIsMostUsedAndNeverAnUnopenedApp()
    {
        SearchItem[] apps = [Item("Calculator"), Item("Paint"), Item("Notepad")];
        var scores = new Dictionary<string, double> { ["Paint"] = 1, ["Notepad"] = 3 };

        Assert.Equal(
            ["Notepad"],
            Names(PinnedList.MostUsed(apps, [], app => scores.GetValueOrDefault(app.Name), 1)));
        Assert.Empty(PinnedList.MostUsed(apps, [], _ => 0, 5));
    }
}
