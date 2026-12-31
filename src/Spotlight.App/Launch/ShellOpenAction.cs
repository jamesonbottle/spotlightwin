using System.ComponentModel;
using System.Runtime.InteropServices;
using Spotlight.App.Apps;
using Spotlight.Core;
using Spotlight.Core.Abstractions;
using Spotlight.Core.Models;
using Spotlight.Core.Options;
using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.UI.Shell;
using Windows.Win32.UI.WindowsAndMessaging;

namespace Spotlight.App.Launching;

/// <summary>
/// Opens a result, or runs it as administrator, through Explorer, or directly when no Explorer shell runs.
/// </summary>
internal sealed class ShellOpenAction(ActionKind kind, FileTypeOptions fileTypes) : IResultAction
{
    private const string AdminVerb = "runas";

    public ActionKind Kind => kind;

    public bool CanExecute(SearchItem item) =>
        kind == ActionKind.RunAsAdmin ? Elevation.Offers(item, fileTypes) : !item.IsNotice;

    public async ValueTask ExecuteAsync(SearchItem item, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (item.ShellName.Length > 0)
        {
            // A task is no file for Explorer to be handed, so it is started from here.
            PInvoke.AllowSetForegroundWindow(PInvoke.ASFW_ANY);
            await StaTask.Run(() => ControlPanelTasks.Open(item.ShellName));
            return;
        }

        var request = item.IsCommand ? CommandRequest(item.Name) : new Request(AppsFolder.ParsingName(item), item.Arguments);
        if (kind == ActionKind.RunAsAdmin)
        {
            request = request with { Verb = AdminVerb };
        }

        // Explorer reports nothing back, so a path that is gone is caught here.
        if (item.Path.Length > 0 && !File.Exists(item.Path) && !Directory.Exists(item.Path))
        {
            throw new Win32Exception((int)WIN32_ERROR.ERROR_FILE_NOT_FOUND);
        }

        await StaTask.Run(() => ExplorerShell.TryOpen(request) || Open(request));
    }

    // As in the Run dialog: variables are expanded and the command starts in the user's folder.
    private static Request CommandRequest(string command) =>
        CommandLine.TrySplit(command, out var program, out var arguments)
            ? new Request(
                Environment.ExpandEnvironmentVariables(program),
                Environment.ExpandEnvironmentVariables(arguments),
                Environment.GetFolderPath(Environment.SpecialFolder.UserProfile))
            : throw new Win32Exception((int)WIN32_ERROR.ERROR_FILE_NOT_FOUND);

    private static unsafe bool Open(Request request)
    {
        fixed (char* file = request.File)
        fixed (char* arguments = request.Arguments)
        fixed (char* directory = request.Directory)
        fixed (char* verb = request.Verb)
        {
            var info = new SHELLEXECUTEINFOW
            {
                cbSize = (uint)sizeof(SHELLEXECUTEINFOW),
                fMask = PInvoke.SEE_MASK_FLAG_NO_UI,
                lpFile = new PCWSTR(file),
                lpParameters = new PCWSTR(arguments),
                // Empty means none: the default verb, and this process's folder.
                lpDirectory = request.Directory.Length > 0 ? new PCWSTR(directory) : default,
                lpVerb = request.Verb.Length > 0 ? new PCWSTR(verb) : default,
                nShow = (int)SHOW_WINDOW_CMD.SW_SHOWNORMAL,
            };
            return PInvoke.ShellExecuteEx(ref info)
                ? true
                : throw new Win32Exception(Marshal.GetLastPInvokeError());
        }
    }
}
