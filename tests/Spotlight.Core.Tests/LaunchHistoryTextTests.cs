using Spotlight.Core.Models;
using Spotlight.Core.Ranking;
using Xunit;

namespace Spotlight.Core.Tests;

public sealed class LaunchHistoryTextTests
{
    [Fact]
    public void RecordsSurviveTheRoundTrip()
    {
        LaunchRecord[] records =
        [
            new(@"C:\Tools\naïve 😀.exe", 1.5, new DateTimeOffset(2026, 12, 30, 1, 2, 3, TimeSpan.Zero)),
            new("Microsoft.WindowsNotepad!App", 3, DateTimeOffset.UnixEpoch),
        ];

        Assert.Equal(records, LaunchHistoryText.Parse(LaunchHistoryText.Format(records)));
    }

    [Fact]
    public void WindowsLineEndsAreAccepted() =>
        Assert.Single(LaunchHistoryText.Parse("app\t1\t0\r\n"));

    [Theory]
    [InlineData("")]
    [InlineData("app\t1")]
    [InlineData("app\tmany\t0")]
    [InlineData("app\t1\t-1")]
    public void OtherLinesAreSkipped(string text) => Assert.Empty(LaunchHistoryText.Parse(text));
}
