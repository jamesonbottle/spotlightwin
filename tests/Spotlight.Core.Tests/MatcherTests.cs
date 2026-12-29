using Spotlight.Core.Matching;
using Spotlight.Core.Models;
using Xunit;

namespace Spotlight.Core.Tests;

public sealed class MatcherTests
{
    [Theory]
    [InlineData("Notepad", "notepad", MatchKind.Exact)]
    [InlineData("Notepad", "NOTE", MatchKind.Prefix)]
    [InlineData("Visual Studio Code", "stud", MatchKind.WordStart)]
    [InlineData("PowerShell", "shell", MatchKind.WordStart)]
    [InlineData("my_report.docx", "report", MatchKind.WordStart)]
    [InlineData("Visual Studio Code", "vsc", MatchKind.WordStart)]
    [InlineData("Visual Studio Code", "sc", MatchKind.WordStart)]
    [InlineData("Notepad", "tepa", MatchKind.Substring)]
    [InlineData("catalog cat", "cat", MatchKind.Prefix)]
    [InlineData("bobcat cat", "cat", MatchKind.WordStart)]
    [InlineData("Отчёт за год", "ГОД", MatchKind.WordStart)]
    [InlineData("Notepad", "xyz", MatchKind.None)]
    [InlineData("Notepad", "", MatchKind.None)]
    [InlineData("ab", "abc", MatchKind.None)]
    public void ClassifiesMatch(string text, string query, MatchKind expected) =>
        Assert.Equal(expected, Matcher.Match(text, query, allowSubsequence: false));

    [Theory]
    [InlineData("Notepad", "ntpd", MatchKind.Subsequence)]
    [InlineData("Notepad", "dpn", MatchKind.None)]
    [InlineData("Notepad", "note", MatchKind.Prefix)]
    public void SubsequenceIsTheLastResort(string text, string query, MatchKind expected) =>
        Assert.Equal(expected, Matcher.Match(text, query, allowSubsequence: true));

    [Fact]
    public void SubsequenceIsOffUnlessAllowed() =>
        Assert.Equal(MatchKind.None, Matcher.Match("Notepad", "ntpd", allowSubsequence: false));

    [Theory]
    [InlineData("docs", MatchKind.None)]
    [InlineData(@"docs\pl", MatchKind.WordStart)]
    [InlineData(@"C:\work\docs\plan.txt", MatchKind.Exact)]
    public void PathIsSearchedOnlyWhenQueryHasSeparator(string query, MatchKind expected)
    {
        var item = new SearchItem("1", "plan.txt", Category.File, @"C:\work\docs\plan.txt");

        Assert.Equal(expected, Matcher.Match(item.Name, item.Path, query, allowSubsequence: false));
    }
}
