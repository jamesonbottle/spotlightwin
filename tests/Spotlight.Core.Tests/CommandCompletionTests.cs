using Spotlight.Core;
using Spotlight.Core.Options;
using Xunit;

namespace Spotlight.Core.Tests;

public sealed class CommandCompletionTests
{
    private static readonly string[] Names = ["cacls", "cmd", "cmdkey", "control", "services.msc"];

    [Theory]
    [InlineData("c", "cmd")]
    [InlineData("CM", "cmd")]
    [InlineData("ca", "cacls")]
    [InlineData("serv", "services.msc")]
    [InlineData("cmd", null)]
    [InlineData("", null)]
    [InlineData("zz", null)]
    [InlineData("cmd /", null)]
    public void FinishesTheProgramName(string typed, string? expected) =>
        Assert.Equal(expected, CommandCompletion.Find(typed, Names, new CommandOptions().Preferred));

    [Fact]
    public void WithoutAPreferenceTheShortestNameWins() =>
        Assert.Equal("cmd", CommandCompletion.Find("c", Names, []));

    [Theory]
    [InlineData("cmd.exe", "cmd")]
    [InlineData("build.CMD", "build")]
    [InlineData("services.msc", "services.msc")]
    [InlineData("readme.txt", null)]
    [InlineData("two words.exe", null)]
    public void NamesAreWhatIsTyped(string file, string? expected) =>
        Assert.Equal(expected, CommandCompletion.NameOf(file, new CommandOptions()));
}
