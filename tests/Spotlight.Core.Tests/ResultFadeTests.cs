using Spotlight.Core.Models;
using Xunit;

namespace Spotlight.Core.Tests;

public sealed class ResultFadeTests
{
    private static readonly SearchItem Paint = new("paint", "Paint", Category.App);
    private static readonly SearchItem Clock = new("clock", "Clock", Category.App);
    private static readonly SearchItem Notes = new("notes", "notes.txt", Category.File);
    private static readonly HashSet<SearchItem> None = [];

    [Fact]
    public void AFileFadesInAndWhatItReplacesFadesOut()
    {
        var (coming, going) = ResultFade.Plan([Paint, Clock], [Paint, Notes], None, filesPending: false);

        Assert.Equal([1], coming);
        Assert.Equal([1], going);
    }

    [Fact]
    public void AppsChangeWithoutFading()
    {
        var (coming, going) = ResultFade.Plan([Paint], [Clock], None, filesPending: false);

        Assert.Empty(coming);
        Assert.Empty(going);
    }

    [Fact]
    public void AnEmptiedPlaceFadesOutOnlyWhileFilesArePending()
    {
        Assert.Equal([1], ResultFade.Plan([Paint, Clock], [Paint], None, filesPending: true).Out);
        Assert.Empty(ResultFade.Plan([Paint, Clock], [Paint], None, filesPending: false).Out);
    }

    [Fact]
    public void AFileOfTheLastResultsDoesNotFadeInAgain()
    {
        var (coming, _) = ResultFade.Plan([Paint], [Paint, Notes], new HashSet<SearchItem> { Notes }, filesPending: false);

        Assert.Empty(coming);
    }
}
