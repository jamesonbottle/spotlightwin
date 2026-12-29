using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using Microsoft.Windows.ApplicationModel.Resources;
using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.UI.Shell;
using Windows.Win32.UI.WindowsAndMessaging;

namespace Spotlight.App.Tray;

/// <summary>The notification area icon: a click opens, the menu quits.</summary>
internal sealed class TrayIcon : IDisposable
{
    private const uint IconId = 1;
    private const int SubclassId = 3;
    private const uint CallbackMessage = PInvoke.WM_APP + 1;
    private const int QuitCommand = 1;

    private readonly HWND _window;
    private AppIcon _icon;
    private readonly uint _taskbarCreated;
    private readonly ResourceLoader _text = new();

    // Lets the static window procedure find this instance.
    private GCHandle _self;

    public unsafe TrayIcon(HWND window)
    {
        _window = window;
        _icon = LoadIcon();
        // Sent when Explorer restarts and has forgotten every icon.
        _taskbarCreated = PInvoke.RegisterWindowMessage("TaskbarCreated");
        _self = GCHandle.Alloc(this);
        PInvoke.SetWindowSubclass(window, &Procedure, SubclassId, (nuint)GCHandle.ToIntPtr(_self));
        Add();
    }

    public event EventHandler? OpenRequested;

    public event EventHandler? QuitRequested;

    public unsafe void Dispose()
    {
        if (_self.IsAllocated)
        {
            var data = Describe();
            PInvoke.Shell_NotifyIcon(NOTIFY_ICON_MESSAGE.NIM_DELETE, &data);
            PInvoke.RemoveWindowSubclass(_window, &Procedure, SubclassId);
            _self.Free();
            _icon.Dispose();
        }
    }

    private unsafe NOTIFYICONDATAW Describe() => new()
    {
        cbSize = (uint)sizeof(NOTIFYICONDATAW),
        hWnd = _window,
        uID = IconId,
    };

    private unsafe void Add()
    {
        var data = Describe();
        data.uFlags = NOTIFY_ICON_DATA_FLAGS.NIF_MESSAGE | NOTIFY_ICON_DATA_FLAGS.NIF_ICON
            | NOTIFY_ICON_DATA_FLAGS.NIF_TIP | NOTIFY_ICON_DATA_FLAGS.NIF_SHOWTIP;
        data.uCallbackMessage = CallbackMessage;
        data.hIcon = new HICON(_icon.DangerousGetHandle());
        data.szTip = _text.GetString("WindowTitle");
        data.Anonymous.uVersion = PInvoke.NOTIFYICON_VERSION_4;

        // Fails while no taskbar exists; its creation brings another try.
        if (PInvoke.Shell_NotifyIcon(NOTIFY_ICON_MESSAGE.NIM_ADD, &data))
        {
            PInvoke.Shell_NotifyIcon(NOTIFY_ICON_MESSAGE.NIM_SETVERSION, &data);
        }
    }

    private unsafe void ShowMenu(int x, int y)
    {
        using var menu = PInvoke.CreatePopupMenu_SafeHandle();
        PInvoke.AppendMenu(menu, MENU_ITEM_FLAGS.MF_STRING, QuitCommand, _text.GetString("TrayQuit"));

        // Without the foreground the menu would not close on a click elsewhere.
        PInvoke.SetForegroundWindow(_window);
        var chosen = PInvoke.TrackPopupMenuEx(
            new HMENU(menu.DangerousGetHandle()),
            (uint)TRACK_POPUP_MENU_FLAGS.TPM_RETURNCMD,
            x,
            y,
            _window,
            (TPMPARAMS*)null);
        PInvoke.PostMessage(_window, PInvoke.WM_NULL, default, default);
        if (chosen.Value == QuitCommand)
        {
            QuitRequested?.Invoke(this, EventArgs.Empty);
        }
    }

    private AppIcon LoadIcon() => AppIcon.Load(PInvoke.GetSystemMetricsForDpi(
        SYSTEM_METRICS_INDEX.SM_CXSMICON, PInvoke.GetDpiForWindow(_window)));

    /// <summary>Takes the icon that suits the taskbar as it is now.</summary>
    private unsafe void Refresh()
    {
        var previous = _icon;
        _icon = LoadIcon();
        var data = Describe();
        data.uFlags = NOTIFY_ICON_DATA_FLAGS.NIF_ICON;
        data.hIcon = new HICON(_icon.DangerousGetHandle());
        PInvoke.Shell_NotifyIcon(NOTIFY_ICON_MESSAGE.NIM_MODIFY, &data);
        previous.Dispose();
    }

    private void OnCallback(WPARAM position, LPARAM notification)
    {
        var code = (uint)(notification.Value & 0xFFFF);
        if (code == PInvoke.NIN_SELECT || code == (PInvoke.NIN_SELECT | PInvoke.NINF_KEY))
        {
            OpenRequested?.Invoke(this, EventArgs.Empty);
        }
        else if (code == PInvoke.WM_CONTEXTMENU)
        {
            // Signed: monitors left of or above the primary one have negative coordinates.
            ShowMenu((short)(position.Value & 0xFFFF), (short)((position.Value >> 16) & 0xFFFF));
        }
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvStdcall)])]
    private static LRESULT Procedure(HWND window, uint message, WPARAM wParam, LPARAM lParam, nuint subclass, nuint data)
    {
        if (GCHandle.FromIntPtr((nint)data).Target is TrayIcon tray)
        {
            if (message == CallbackMessage)
            {
                tray.OnCallback(wParam, lParam);
                return default;
            }

            // Sent, among other things, when the theme changes.
            if (message == PInvoke.WM_SETTINGCHANGE)
            {
                tray.Refresh();
            }

            if (message == tray._taskbarCreated)
            {
                tray.Add();
            }
        }

        return PInvoke.DefSubclassProc(window, message, wParam, lParam);
    }
}
