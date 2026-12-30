using Spotlight.Core;
using Spotlight.Core.Models;
using Xunit;

namespace Spotlight.Core.Tests;

public sealed class AppListTests
{
    private static SearchItem App(string name) => new(name, name, Category.App);

    [Theory]
    [InlineData("zoom", 'Z')]
    [InlineData("\u00C9diteur", 'E')]
    [InlineData("7-Zip", '#')]
    [InlineData("\u0411\u043B\u043E\u043A\u043D\u043E\u0442", '#')]
    [InlineData("\U0001F600", '#')]
    [InlineData("", '#')]
    public void NameIsListedUnderItsLetter(string name, char letter) => Assert.Equal(letter, AppList.LetterOf(name));

    [Fact]
    public void OtherNamesLeadAndOnlyUsedLettersAreHeaded()
    {
        var groups = AppList.Group([App("Zoom"), App("calc"), App("7-Zip"), App("Edge"), App("Camera")]);

        Assert.Equal("#CEZ", string.Concat(groups.Select(group => group.Letter)));
        Assert.Equal(["calc", "Camera"], groups[1].Items.Select(item => item.Name));
    }

    [Fact]
    public void NoAppsNoHeaders() => Assert.Empty(AppList.Group([]));
}
