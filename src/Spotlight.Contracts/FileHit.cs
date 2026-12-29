using PolyType;
using Spotlight.Core.Models;

namespace Spotlight.Contracts;

/// <summary>One matching file or folder. The app adds launch history and re-sorts.</summary>
[GenerateShape]
public sealed partial record FileHit(string Path, string Name, Category Category, MatchKind Match, bool IsNoisy);
