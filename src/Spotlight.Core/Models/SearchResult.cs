namespace Spotlight.Core.Models;

/// <summary>A matched item with the values it is ranked by, fixed for one query.</summary>
public readonly record struct SearchResult(SearchItem Item, MatchKind Match, bool IsNoisy, double Frecency);
