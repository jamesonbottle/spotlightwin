using Spotlight.Core.Matching;
using Spotlight.Core.Models;
using Xunit;

namespace Spotlight.Core.Tests;

public sealed class CharacterMaskTests
{
    [Theory]
    [InlineData("Visual Studio Code", "vsc")]
    [InlineData("README.md", "readme")]
    [InlineData("Ångström.txt", "ång")]
    [InlineData("photo 😀.png", "😀")]
    public void NeverRejectsAMatch(string name, string query)
    {
        Assert.NotEqual(MatchKind.None, Matcher.Match(name, query, allowSubsequence: true));
        Assert.True(CharacterMask.Covers(CharacterMask.Of(name), CharacterMask.Of(query)));
    }

    [Fact]
    public void RejectsANameLackingACharacter() =>
        Assert.False(CharacterMask.Covers(CharacterMask.Of("readme"), CharacterMask.Of("z")));
}
