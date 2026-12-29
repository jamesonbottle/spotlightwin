namespace Spotlight.Core.Models;

/// <summary>Result category. A lower value always ranks above a higher one.</summary>
public enum Category
{
    App = 0,
    LooseExecutable = 1,
    Folder = 2,
    File = 3,
}
