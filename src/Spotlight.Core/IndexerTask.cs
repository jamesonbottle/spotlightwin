using System.Xml;
using System.Xml.Linq;

namespace Spotlight.Core;

/// <summary>
/// The scheduled task that starts the indexer elevated without a prompt: no trigger,
/// one fixed command, readable and runnable by its user and changed only by administrators.
/// </summary>
public static class IndexerTask
{
    private static readonly XNamespace Schema = "http://schemas.microsoft.com/windows/2004/02/mit/task";

    /// <summary>Whether only administrators can replace the program, as below Program Files.</summary>
    public static bool IsProtected(string path, string programFiles) =>
        programFiles.Length > 0
        && path.StartsWith(programFiles.TrimEnd('\\') + '\\', StringComparison.OrdinalIgnoreCase)
        && !path.Contains(@"\..\", StringComparison.Ordinal);

    /// <summary>
    /// Whether the scheduler can run the program. It lacks the package identity that
    /// <c>WindowsApps</c> asks of whoever starts a program there, and is refused.
    /// </summary>
    public static bool CanRun(string path, string programFiles) =>
        IsProtected(path, programFiles)
        && !IsProtected(path, programFiles.TrimEnd('\\') + @"\WindowsApps");

    public static XDocument Define(string userSid, string command, string argument) => new(
        new XElement(
            Schema + "Task",
            new XAttribute("version", "1.4"),
            new XElement(
                Schema + "RegistrationInfo",
                new XElement(Schema + "SecurityDescriptor", $"D:(A;;FA;;;BA)(A;;FA;;;SY)(A;;GRGX;;;{userSid})")),
            new XElement(Schema + "Triggers"),
            new XElement(
                Schema + "Principals",
                new XElement(
                    Schema + "Principal",
                    new XAttribute("id", "Author"),
                    new XElement(Schema + "UserId", userSid),
                    new XElement(Schema + "LogonType", "InteractiveToken"),
                    new XElement(Schema + "RunLevel", "HighestAvailable"))),
            new XElement(
                Schema + "Settings",
                // An instance on its way out must not stop the next one from starting.
                new XElement(Schema + "MultipleInstancesPolicy", "Parallel"),
                new XElement(Schema + "DisallowStartIfOnBatteries", "false"),
                new XElement(Schema + "StopIfGoingOnBatteries", "false"),
                new XElement(Schema + "ExecutionTimeLimit", "PT0S"),
                new XElement(Schema + "Priority", "5")),
            new XElement(
                Schema + "Actions",
                new XAttribute("Context", "Author"),
                new XElement(
                    Schema + "Exec",
                    new XElement(Schema + "Command", command),
                    new XElement(Schema + "Arguments", argument)))));

    /// <returns>The program a task definition runs; null when it cannot be read.</returns>
    public static string? CommandOf(string definition)
    {
        try
        {
            return XDocument.Parse(definition.Trim())
                .Root?.Element(Schema + "Actions")?.Element(Schema + "Exec")?.Element(Schema + "Command")?.Value;
        }
        catch (XmlException)
        {
            return null;
        }
    }
}
