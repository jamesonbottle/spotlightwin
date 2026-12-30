using Spotlight.Core.Models;

namespace Spotlight.Core.Abstractions;

/// <summary>How the user asked for a result.</summary>
public enum ActionKind
{
    Open,
    RunAsAdmin,
    OpenLocation,
}

/// <summary>Something the user can do with a result.</summary>
public interface IResultAction
{
    /// <summary>Whether the window closes once the action is done.</summary>
    bool DismissesWindow => true;

    ActionKind Kind => ActionKind.Open;

    bool CanExecute(SearchItem item);

    ValueTask ExecuteAsync(SearchItem item, CancellationToken cancellationToken);
}
