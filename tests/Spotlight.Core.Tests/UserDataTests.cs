using Xunit;

namespace Spotlight.Core.Tests;

public sealed class UserDataTests
{
    private const string Program = @"C:\Program Files\Spotlight\Spotlight.App.exe";

    [Theory]
    [InlineData("\"C:\\Program Files\\Spotlight\\Spotlight.App.exe\" --background", true)]
    [InlineData("\"c:\\program files\\spotlight\\spotlight.app.exe\"", true)]
    [InlineData("\"C:\\Dev\\Spotlight.App.exe\" --background", false)]
    [InlineData("C:\\Other.exe", false)]
    public void OnlyTheInstalledProgramCounts(string command, bool expected) =>
        Assert.Equal(expected, UserData.Starts(command, Program));

    [Fact]
    public void EveryFileWrittenIsListedForRemoval()
    {
        string[] written =
        [
            UserData.HistoryFile, UserData.HistoryTemporaryFile, UserData.SettingsFile, UserData.SettingsTemporaryFile,
            UserData.SavedFile, UserData.SavedTemporaryFile, UserData.RetiredAppsOnlyFile, UserData.RetiredFileSearchFile,
        ];

        Assert.Equal(written, UserData.Files);
    }
}
