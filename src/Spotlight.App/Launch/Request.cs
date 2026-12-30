namespace Spotlight.App.Launching;

/// <summary>What the shell is asked to start; an empty part is left to the shell.</summary>
internal sealed record Request(string File, string Arguments = "", string Directory = "", string Verb = "");
