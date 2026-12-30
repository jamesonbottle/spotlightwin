using Spotlight.Core;
using Spotlight.Core.Models;
using Spotlight.Core.Options;
using Xunit;

namespace Spotlight.Core.Tests;

public sealed class ElevationTests
{
    [Theory]
    [InlineData(Category.App, "", true)]
    [InlineData(Category.LooseExecutable, @"C:\a\tool.EXE", true)]
    [InlineData(Category.LooseExecutable, @"C:\a\tool.lnk", true)]
    [InlineData(Category.LooseExecutable, @"C:\a\game.url", false)]
    [InlineData(Category.File, @"C:\a\notes.txt", false)]
    [InlineData(Category.Folder, @"C:\a", false)]
    public void OfferedForWhatWindowsCanElevate(Category category, string path, bool offered) =>
        Assert.Equal(offered, Elevation.Offers(new SearchItem("id", "name", category, path), new FileTypeOptions()));

    [Fact]
    public void OfferedForACommandAndNotForANotice()
    {
        var options = new FileTypeOptions();

        Assert.True(Elevation.Offers(new SearchItem("c", "cmd", Category.LooseExecutable) { IsCommand = true }, options));
        Assert.False(Elevation.Offers(new SearchItem("n", "notice", Category.App) { IsNotice = true }, options));
    }
}
