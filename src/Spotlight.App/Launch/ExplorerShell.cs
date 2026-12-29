using System.Runtime.InteropServices;
using System.Runtime.InteropServices.Marshalling;
using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.System.Com;
using Windows.Win32.UI.Shell;
using Windows.Win32.UI.WindowsAndMessaging;
using IServiceProvider = Windows.Win32.System.Com.IServiceProvider;

namespace Spotlight.App.Launching;

/// <summary>
/// Asks the running Explorer shell to open something, so that the program is Explorer's child:
/// it outlives this process and never inherits anything from it.
/// </summary>
internal static class ExplorerShell
{
    /// <returns>False when there is no Explorer shell to ask.</returns>
    public static bool TryOpen(string target)
    {
        if (PInvoke.GetShellWindow().IsNull)
        {
            return false;
        }

        try
        {
            if (FindDesktop() is not { } shell)
            {
                return false;
            }

            Execute(shell, target);
            return true;
        }
        catch (Exception exception) when (exception is COMException or InvalidCastException)
        {
            return false;
        }
    }

    /// <summary>The automation object of the desktop view, which lives in Explorer.</summary>
    private static unsafe IShellDispatch2? FindDesktop()
    {
        PInvoke.CoCreateInstance<IShellWindows>(
            typeof(ShellWindows).GUID, null, CLSCTX.CLSCTX_LOCAL_SERVER, out var windows).ThrowOnFailure();

        // Neither variant owns anything, so there is nothing to release.
        var desktop = ComVariant.Create((int)PInvoke.CSIDL_DESKTOP);
        var none = default(ComVariant);
        var found = windows.FindWindowSW(
            &desktop,
            &none,
            ShellWindowTypeConstants.SWC_DESKTOP,
            out _,
            ShellWindowFindWindowOptions.SWFO_NEEDDISPATCH);
        if (found is not IServiceProvider provider)
        {
            return null;
        }

        var service = PInvoke.SID_STopLevelBrowser;
        var browserId = typeof(IShellBrowser).GUID;
        provider.QueryService(&service, &browserId, out var browser);
        Take<IShellBrowser>(browser).QueryActiveShellView(out var view);

        var dispatchId = typeof(IDispatch).GUID;
        view.GetItemObject((uint)_SVGIO.SVGIO_BACKGROUND, &dispatchId, out var background);
        return (IShellDispatch2)Take<IShellFolderViewDual>(background).get_Application();
    }

    /// <summary>Wraps a returned interface pointer and gives up the reference that came with it.</summary>
    private static unsafe T Take<T>(void* pointer)
        where T : class
    {
        try
        {
            return ComInterfaceMarshaller<T>.ConvertToManaged(pointer)
                ?? throw new InvalidCastException();
        }
        finally
        {
            ComInterfaceMarshaller<T>.Free(pointer);
        }
    }

    private static unsafe void Execute(IShellDispatch2 shell, string target)
    {
        var file = Marshal.StringToBSTR(target);
        try
        {
            using var empty = ComVariant.Create(new BStrWrapper(string.Empty));
            using var show = ComVariant.Create((int)SHOW_WINDOW_CMD.SW_SHOWNORMAL);

            // Lets what Explorer starts come to the front; only the foreground process can.
            PInvoke.AllowSetForegroundWindow(PInvoke.ASFW_ANY);
            shell.ShellExecute(new BSTR((char*)file), empty, empty, empty, show);
        }
        finally
        {
            Marshal.FreeBSTR(file);
        }
    }
}
