using Spotlight.Core.Models;

namespace Spotlight.Core.Abstractions;

/// <summary>Something the user can do with a result.</summary>
public interface IResultAction
{
    /// <summary>Whether the window closes once the action is done.</summary>
    bool DismissesWindow => true;

    bool CanExecute(SearchItem item);

    ValueTask ExecuteAsync(SearchItem item, CancellationToken cancellationToken);
}
