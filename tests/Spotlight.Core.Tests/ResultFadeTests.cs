using Spotlight.Core.Models;
using Xunit;

namespace Spotlight.Core.Tests;

public sealed class ResultFadeTests
{
    private static readonly SearchItem Paint = new("paint", "Paint", Category.App);
    private static readonly SearchItem Clock = new("clock", "Clock", Category.App);
    private static readonly SearchItem Notes = new("notes", "notes.txt", Category.File);

    [Fact]
    public void AFileFadesInAndWhatItReplacesFadesOut()
    {
        var (coming, going) = ResultFade.Plan([Paint, Clock], [Paint, Notes]);

        Assert.Equal([1], coming);
        Assert.Equal([1], going);
    }

    [Fact]
    public void AppsChangeWithoutFading()
    {
        var (coming, going) = ResultFade.Plan([Paint, Clock], [Clock]);

        Assert.Empty(coming);
        Assert.Empty(going);
    }

    [Fact]
    public void AFileLeavingAnEmptyPlaceFadesOut() =>
        Assert.Equal([1], ResultFade.Plan([Paint, Notes], [Paint]).Out);

    [Fact]
    public void AFileThatStaysDoesNotFade()
    {
        var (coming, going) = ResultFade.Plan([Paint, Notes], [Paint, Notes]);

        Assert.Empty(coming);
        Assert.Empty(going);
    }
}
