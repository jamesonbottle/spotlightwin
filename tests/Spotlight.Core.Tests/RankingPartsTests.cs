using Spotlight.Core.Models;
using Spotlight.Core.Options;
using Spotlight.Core.Ranking;
using Xunit;

namespace Spotlight.Core.Tests;

public sealed class RankingPartsTests
{
    private static readonly DateTimeOffset Now = new(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);

    [Theory]
    [InlineData(@"C:\Windows\WinSxS\a.dll", Category.File, true)]
    [InlineData(@"C:\Users\u\AppData\Local\temp\a.txt", Category.File, true)]
    [InlineData(@"D:\$Recycle.Bin\a.txt", Category.File, true)]
    [InlineData(@"C:\src\node_modules", Category.Folder, true)]
    [InlineData(@"C:\Temperature\a.txt", Category.File, false)]
    [InlineData(@"C:\attempt\a.txt", Category.File, false)]
    [InlineData(@"C:\Windows\notepad.exe", Category.LooseExecutable, false)]
    [InlineData(@"C:\Tool\unins000.exe", Category.LooseExecutable, true)]
    [InlineData(@"C:\Desk\Uninstall Tool.lnk", Category.LooseExecutable, true)]
    [InlineData(@"C:\Users\u\AppData\Roaming\Microsoft\Windows\Recent\notes.txt.lnk", Category.LooseExecutable, true)]
    [InlineData(@"C:\Docs\uninstall guide.txt", Category.File, false)]
    public void FlagsNoise(string path, Category category, bool expected)
    {
        var filter = new NoiseFilter(new NoiseOptions());
        var name = path[(path.LastIndexOf('\\', StringComparison.Ordinal) + 1)..];

        Assert.Equal(expected, filter.IsNoisy(new SearchItem(path, name, category, path)));
    }

    [Fact]
    public void UninstallerAppIsNoisy()
    {
        var filter = new NoiseFilter(new NoiseOptions());

        Assert.True(filter.IsNoisy(new SearchItem("a", "Uninstall Tool", Category.App)));
    }

    [Fact]
    public void FrecencyHalvesEveryHalfLife()
    {
        var options = new RankingOptions { FrecencyHalfLife = TimeSpan.FromDays(10) };
        var frecency = new Frecency(options);
        frecency.RecordLaunch("a", Now);

        Assert.Equal(1.0, frecency.Score("a", Now), 6);
        Assert.Equal(0.5, frecency.Score("a", Now.AddDays(10)), 6);

        frecency.RecordLaunch("a", Now.AddDays(10));

        Assert.Equal(1.5, frecency.Score("a", Now.AddDays(10)), 6);
        Assert.Equal(1.5, frecency.Score("a", Now), 6);
        Assert.Equal(0.0, frecency.Score("unknown", Now), 6);
    }

    [Fact]
    public void TopNKeepsTheBestInOrder()
    {
        var top = new TopN<int>(3, Comparer<int>.Default);
        foreach (var value in new[] { 5, 1, 9, 3, 7, 2 })
        {
            top.Add(value);
        }

        Assert.Equal([1, 2, 3], top.ToSortedList());
    }

    [Fact]
    public void TopNWithoutRoomStaysEmpty()
    {
        var top = new TopN<int>(0, Comparer<int>.Default);
        top.Add(1);

        Assert.Empty(top.ToSortedList());
    }
}
