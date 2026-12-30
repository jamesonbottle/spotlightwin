using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using Microsoft.Extensions.Logging;
using Spotlight.Core;
using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.UI.Input.KeyboardAndMouse;
using Windows.Win32.UI.WindowsAndMessaging;

namespace Spotlight.App.Hotkeys;

/// <summary>
/// Takes a tap of either Windows key from the Start menu; combinations such as Win+E stay the
/// system's. The hooks run on their own thread: a low-level hook answered late by a busy thread
/// delays all typing, and Windows then removes it.
/// </summary>
internal sealed partial class WinKeyHook : IDisposable
{
    // Unassigned key: seen between Win down and up, it keeps the Start menu closed.
    private const VIRTUAL_KEY MaskKey = (VIRTUAL_KEY)0xE8;

    // Marks the input sent from here, which the hook lets through.
    private const nuint OwnInput = 0x53504F54;

    private static readonly VIRTUAL_KEY[] Modifiers =
    [
        VIRTUAL_KEY.VK_SHIFT, VIRTUAL_KEY.VK_CONTROL, VIRTUAL_KEY.VK_MENU,
        VIRTUAL_KEY.VK_LWIN, VIRTUAL_KEY.VK_RWIN,
    ];

    // Lets the static hook procedures find the instance of their thread.
    [ThreadStatic]
    private static WinKeyHook? _current;

    private readonly ILogger _logger;
    private readonly KeyTap _tap = new();
    private Thread? _thread;
    private uint _threadId;
    private bool _installed;

    // Installed only while a Windows key is held, to see Win+click and Win+wheel.
    private SafeHandle? _mouse;

    public WinKeyHook(ILogger logger) => _logger = logger;

    /// <summary>Raised on the hook's thread.</summary>
    public event EventHandler? Tapped;

    /// <summary>Installs or removes the hook.</summary>
    /// <returns>True when the Windows key now reaches this program.</returns>
    public bool Enable(bool enabled)
    {
        if (!enabled)
        {
            Stop();
            return false;
        }

        if (_thread is not null)
        {
            return _installed;
        }

        using var ready = new ManualResetEventSlim();
        _thread = new Thread(() => Run(ready)) { IsBackground = true, Name = nameof(WinKeyHook) };
        _thread.Start();
        ready.Wait();
        return _installed;
    }

    public void Dispose() => Stop();

    private void Stop()
    {
        if (_thread is null)
        {
            return;
        }

        PInvoke.PostThreadMessage(_threadId, PInvoke.WM_QUIT, default, default);
        _thread.Join();
        _thread = null;
        _installed = false;
    }

    private unsafe void Run(ManualResetEventSlim ready)
    {
        _current = this;
        _threadId = PInvoke.GetCurrentThreadId();
        // Creates the message queue, so that a quit posted from now on arrives.
        PInvoke.PeekMessage(out _, HWND.Null, 0, 0, PEEK_MESSAGE_REMOVE_TYPE.PM_NOREMOVE);
        using var module = PInvoke.GetModuleHandle((string?)null);
        using var keyboard = PInvoke.SetWindowsHookEx(WINDOWS_HOOK_ID.WH_KEYBOARD_LL, &OnKeyboard, module, 0);
        _installed = !keyboard.IsInvalid;
        if (keyboard.IsInvalid)
        {
            HookFailed(_logger, Marshal.GetLastPInvokeError());
        }

        ready.Set();
        // The hooks are called from inside this loop.
        while (PInvoke.GetMessage(out _, HWND.Null, 0, 0).Value > 0)
        {
        }

        ReleaseMouse();
        _tap.Cancel();
        _current = null;
    }

    private static bool IsHeld(VIRTUAL_KEY key) => PInvoke.GetAsyncKeyState((int)key) < 0;

    /// <returns>True when the key must not reach anything else.</returns>
    private bool Handle(uint message, in KBDLLHOOKSTRUCT key)
    {
        if (key.dwExtraInfo == OwnInput)
        {
            return false;
        }

        var code = (VIRTUAL_KEY)key.vkCode;
        var down = message is PInvoke.WM_KEYDOWN or PInvoke.WM_SYSKEYDOWN;
        if (code is not (VIRTUAL_KEY.VK_LWIN or VIRTUAL_KEY.VK_RWIN))
        {
            if (down)
            {
                _tap.Cancel();
            }

            return false;
        }

        if (down)
        {
            // The state does not yet include this event, so a key already down is repeating.
            if (!IsHeld(code))
            {
                _tap.Press((int)code, Modifiers.Any(IsHeld));
                WatchMouse();
            }

            return false;
        }

        ReleaseMouse();
        if (!_tap.Release((int)code))
        {
            return false;
        }

        // The release is sent again behind the mask key. Sending input also lets this process
        // take the foreground. If it cannot be sent, the real release goes on.
        if (!SendMaskedRelease(code, key.scanCode))
        {
            return false;
        }

        Tapped?.Invoke(this, EventArgs.Empty);
        return true;
    }

    private static bool SendMaskedRelease(VIRTUAL_KEY win, uint scanCode)
    {
        ReadOnlySpan<INPUT> inputs =
        [
            Input(MaskKey, 0, default),
            Input(MaskKey, 0, KEYBD_EVENT_FLAGS.KEYEVENTF_KEYUP),
            Input(win, (ushort)scanCode, KEYBD_EVENT_FLAGS.KEYEVENTF_KEYUP | KEYBD_EVENT_FLAGS.KEYEVENTF_EXTENDEDKEY),
        ];
        return PInvoke.SendInput(inputs, Unsafe.SizeOf<INPUT>()) == inputs.Length;
    }

    private static INPUT Input(VIRTUAL_KEY key, ushort scanCode, KEYBD_EVENT_FLAGS flags) => new()
    {
        type = INPUT_TYPE.INPUT_KEYBOARD,
        Anonymous = new()
        {
            ki = new KEYBDINPUT { wVk = key, wScan = scanCode, dwFlags = flags, dwExtraInfo = OwnInput },
        },
    };

    private unsafe void WatchMouse()
    {
        if (_mouse is null)
        {
            using var module = PInvoke.GetModuleHandle((string?)null);
            _mouse = PInvoke.SetWindowsHookEx(WINDOWS_HOOK_ID.WH_MOUSE_LL, &OnMouse, module, 0);
        }
    }

    private void ReleaseMouse()
    {
        _mouse?.Dispose();
        _mouse = null;
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvStdcall)])]
    private static unsafe LRESULT OnKeyboard(int code, WPARAM wParam, LPARAM lParam)
    {
        if (code >= 0 && _current is { } hook
            && hook.Handle((uint)wParam.Value, in *(KBDLLHOOKSTRUCT*)lParam.Value))
        {
            return new LRESULT(1);
        }

        return PInvoke.CallNextHookEx(HHOOK.Null, code, wParam, lParam);
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvStdcall)])]
    private static LRESULT OnMouse(int code, WPARAM wParam, LPARAM lParam)
    {
        if (code >= 0 && (uint)wParam.Value != PInvoke.WM_MOUSEMOVE)
        {
            _current?._tap.Cancel();
        }

        return PInvoke.CallNextHookEx(HHOOK.Null, code, wParam, lParam);
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Windows key hook not installed, error {Error}")]
    private static partial void HookFailed(ILogger logger, int error);
}
