using Spotlight.Core.Models;
using Xunit;

namespace Spotlight.Core.Tests;

public sealed class PinnedListTests
{
    private static SearchItem Item(string name, Category category = Category.App) => new(name, name, category);

    private static string[] Names(IReadOnlyList<SearchItem> items) => items.Select(item => item.Name).ToArray();

    [Fact]
    public void Saved_items_of_any_kind_come_first_and_stay_in_the_full_list()
    {
        SearchItem[] apps = [Item("Paint"), Item("Calculator")];
        SearchItem[] saved = [Item("Paint"), Item("notes.txt", Category.File)];

        var list = PinnedList.Arrange(saved, apps, "Pinned", "All");

        Assert.Equal(["Pinned", "notes.txt", "Paint", "All", "Calculator", "Paint"], Names(list));
        Assert.Equal(["Pinned", "All"], Names(list.Where(item => item.IsHeader).ToArray()));
    }

    [Fact]
    public void Nothing_saved_leaves_the_apps_without_headings()
    {
        var list = PinnedList.Arrange([], [Item("Paint"), Item("Calculator")], "Pinned", "All");

        Assert.Equal(["Calculator", "Paint"], Names(list));
    }
}
