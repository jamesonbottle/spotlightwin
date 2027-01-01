namespace Spotlight.App.Search;

/// <summary>What the view needs to know about the file index.</summary>
public interface IIndexStatus
{
    /// <summary>A running indexer answers searches; none has to be started first.</summary>
    bool IsConnected { get; }

    bool IsIndexing { get; }

    /// <summary>Raised on the UI thread when file results may have changed.</summary>
    event EventHandler? Changed;
}
