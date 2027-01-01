using Xunit;

namespace Spotlight.Core.Tests;

public sealed class RowFadesTests
{
    [Theory]
    [InlineData("abc", "abc", "", "")]
    [InlineData("abc", "abd", "2", "2")]
    [InlineData("abc", "xabc", "012", "0123")]
    [InlineData("abc", "ac", "12", "1")]
    [InlineData("", "ab", "", "01")]
    [InlineData("ab", "", "01", "")]
    public void OnlyPlacesThatShowSomethingElseChange(string before, string after, string leaving, string arriving)
    {
        var from = Places(before);
        var to = Places(after);

        Assert.Equal(leaving, string.Concat(RowFades.Changed(from, to, (x, y) => x == y)));
        Assert.Equal(arriving, string.Concat(RowFades.Changed(to, from, (x, y) => x == y)));
    }

    [Theory]
    [InlineData(-1, 0)]
    [InlineData(0, 0)]
    [InlineData(0.125, 0.5)]
    [InlineData(1, 1)]
    [InlineData(2, 1)]
    public void AFadeInDecelerates(double share, double opacity) =>
        Assert.Equal(opacity, RowFades.OpacityAt(share), 6);

    private static Dictionary<int, char> Places(string rows) =>
        rows.Select((row, place) => (row, place)).ToDictionary(entry => entry.place, entry => entry.row);
}
