using Spotlight.Core.Models;
using Spotlight.Core.Options;
using Xunit;

namespace Spotlight.Core.Tests;

public sealed class CategoryCatalogTests
{
    private readonly CategoryCatalog _catalog = new(new FileTypeOptions());

    [Theory]
    [InlineData("setup.exe", false, Category.LooseExecutable)]
    [InlineData("Setup.MSI", false, Category.LooseExecutable)]
    [InlineData("run.bat", false, Category.LooseExecutable)]
    [InlineData("run.cmd", false, Category.LooseExecutable)]
    [InlineData("notes.txt", false, Category.File)]
    [InlineData("shortcut.lnk", false, Category.LooseExecutable)]
    [InlineData("Site.URL", false, Category.LooseExecutable)]
    [InlineData("tool.appref-ms", false, Category.LooseExecutable)]
    [InlineData("exe", false, Category.File)]
    [InlineData("tools.exe", true, Category.Folder)]
    public void ClassifiesFileSystemEntries(string name, bool isDirectory, Category expected) =>
        Assert.Equal(expected, _catalog.Classify(name, isDirectory));

    [Fact]
    public void CategoriesAreOrderedAppsFirst() =>
        Assert.Equal(
            [Category.App, Category.LooseExecutable, Category.Folder, Category.File],
            _catalog.All.Select(info => info.Category));

    [Fact]
    public void OnlyAppsAllowSubsequenceMatches() =>
        Assert.Equal([Category.App], _catalog.All.Where(info => info.AllowsSubsequence).Select(info => info.Category));
}
