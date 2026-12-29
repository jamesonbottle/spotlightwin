using Spotlight.Core.Abstractions;
using Spotlight.Core.Models;

namespace Spotlight.App.Search;

/// <summary>Asks for elevation again from the notice row.</summary>
internal sealed class RetryElevationAction(IndexerConnection connection) : IResultAction
{
    public bool DismissesWindow => false;

    public bool CanExecute(SearchItem item) => item.Id == FileSearchSource.RetryId;

    public async ValueTask ExecuteAsync(SearchItem item, CancellationToken cancellationToken) =>
        await connection.ConnectAsync().WaitAsync(cancellationToken);
}
