using System.Text.Json.Serialization;

namespace Spotlight.Core.Settings;

/// <summary>Which Windows tools are in the list shown before anything is typed.</summary>
[JsonConverter(typeof(JsonStringEnumConverter<ToolList>))]
public enum ToolList
{
    /// <summary>The configured links while only apps are searched, else none.</summary>
    Standard,

    /// <summary>Every link and task.</summary>
    All,

    /// <summary>The links and tasks that have been opened.</summary>
    MostUsed,
}
