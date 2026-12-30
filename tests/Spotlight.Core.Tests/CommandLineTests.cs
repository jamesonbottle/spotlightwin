using Spotlight.Core;
using Xunit;

namespace Spotlight.Core.Tests;

public sealed class CommandLineTests
{
    [Theory]
    [InlineData(">cmd", "cmd")]
    [InlineData("  > cmd /k  dir ", "cmd /k  dir")]
    [InlineData(">", "")]
    [InlineData("cmd", "")]
    [InlineData("a>b", "")]
    public void TextFollowsThePrefix(string query, string text) => Assert.Equal(text, CommandLine.TextOf(query));

    [Theory]
    [InlineData("cmd", "cmd", "")]
    [InlineData("ping  -n 1 localhost", "ping", "-n 1 localhost")]
    [InlineData(@"""C:\Program Files\a.exe"" /x ""b  c""", @"C:\Program Files\a.exe", @"/x ""b  c""")]
    [InlineData(@"""C:\a b\c.exe", @"C:\a b\c.exe", "")]
    public void SplitsProgramFromArguments(string command, string program, string arguments)
    {
        Assert.True(CommandLine.TrySplit(command, out var actualProgram, out var actualArguments));
        Assert.Equal(program, actualProgram);
        Assert.Equal(arguments, actualArguments);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData(@"""""")]
    public void NothingToRun(string command) => Assert.False(CommandLine.TrySplit(command, out _, out _));
}
