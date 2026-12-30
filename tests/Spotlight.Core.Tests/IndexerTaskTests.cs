using Xunit;

namespace Spotlight.Core.Tests;

public sealed class IndexerTaskTests
{
    private const string Programs = @"C:\Program Files";

    [Theory]
    [InlineData(@"C:\Program Files\WindowsApps\Spotlight_1\Spotlight.Indexer.exe", true)]
    [InlineData(@"c:\program files\Spotlight\Spotlight.Indexer.exe", true)]
    [InlineData(@"C:\Program Files (x86)\Spotlight\Spotlight.Indexer.exe", false)]
    [InlineData(@"C:\Program Files\..\Users\a\Spotlight.Indexer.exe", false)]
    [InlineData(@"C:\Users\a\Spotlight.Indexer.exe", false)]
    public void OnlyProgramFilesIsProtected(string path, bool expected) =>
        Assert.Equal(expected, IndexerTask.IsProtected(path, Programs));

    [Theory]
    [InlineData(@"C:\Program Files\Spotlight\Spotlight.Indexer.exe", true)]
    [InlineData(@"C:\Program Files\WindowsApps\Spotlight_1\Spotlight.Indexer.exe", false)]
    [InlineData(@"C:\Users\a\Spotlight.Indexer.exe", false)]
    public void TheSchedulerCannotStartAPackagedProgram(string path, bool expected) =>
        Assert.Equal(expected, IndexerTask.CanRun(path, Programs));

    [Fact]
    public void ADefinitionRunsItsCommand()
    {
        const string command = @"C:\Program Files\A & B\Spotlight.Indexer.exe";

        var definition = IndexerTask.Define("S-1-5-21-1", command, "--serve").ToString();

        Assert.Equal(command, IndexerTask.CommandOf(definition));
    }

    [Fact]
    public void AnUnreadableDefinitionRunsNothing() => Assert.Null(IndexerTask.CommandOf("ERROR: not found"));
}
