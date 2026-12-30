using System.Diagnostics;
using Xunit;

namespace Spotlight.Indexer.Tests;

public sealed class SafeDeleteTests : IDisposable
{
    // The output folder, as the temporary folder may be given in its short 8.3 form.
    private readonly string _root = Path.Combine(AppContext.BaseDirectory, $"delete-{Guid.NewGuid():N}");

    public SafeDeleteTests() => Directory.CreateDirectory(Path.Combine(_root, "real"));

    public void Dispose()
    {
        var link = Path.Combine(_root, "link");
        if (Directory.Exists(link))
        {
            Directory.Delete(link);
        }

        Directory.Delete(_root, recursive: true);
    }

    [Fact]
    public void AFileAndThenItsEmptyFolderGo()
    {
        var folder = Path.Combine(_root, "real");
        var file = Path.Combine(folder, "data");
        File.WriteAllText(file, "x");

        Assert.False(SafeDelete.TryDelete(folder));
        Assert.True(SafeDelete.TryDelete(file));
        Assert.True(SafeDelete.TryDelete(folder));
        Assert.False(Directory.Exists(folder));
    }

    [Fact]
    public void AFileReachedThroughAJunctionStays()
    {
        var target = Path.Combine(_root, "real", "data");
        File.WriteAllText(target, "x");
        var link = Path.Combine(_root, "link");
        using (var mklink = Process.Start("cmd.exe", $"/c mklink /J \"{link}\" \"{Path.Combine(_root, "real")}\""))
        {
            mklink.WaitForExit();
            Assert.Equal(0, mklink.ExitCode);
        }

        Assert.False(SafeDelete.TryDelete(Path.Combine(link, "data")));
        Assert.True(File.Exists(target));
    }
}
