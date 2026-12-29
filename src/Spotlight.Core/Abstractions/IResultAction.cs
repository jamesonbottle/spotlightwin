using Spotlight.Core.Models;

namespace Spotlight.Core.Abstractions;

/// <summary>Something the user can do with a result.</summary>
public interface IResultAction
{
    bool CanExecute(SearchItem item);

    ValueTask ExecuteAsync(SearchItem item, CancellationToken cancellationToken);
}
