using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using Spotlight.App.Options;
using Spotlight.Core.Input;
using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.UI.Input.KeyboardAndMouse;

namespace Spotlight.App.Hotkeys;

/// <summary>A system-wide hotkey delivered through the window's message loop.</summary>
internal sealed class GlobalHotkey : IDisposable
{
    private const int Id = 1;

    private readonly HWND _window;

    // Lets the static window procedure find this instance.
    private GCHandle _self;

    public unsafe GlobalHotkey(HWND window, HotkeyOptions options, HotkeyChord? chosen)
    {
        _window = window;
        _self = GCHandle.Alloc(this);
        PInvoke.SetWindowSubclass(window, &Procedure, Id, (nuint)GCHandle.ToIntPtr(_self));

        // The user's choice first; the defaults stand in while another program holds it.
        HotkeyChord[] candidates = [Chord(options.Primary), Chord(options.Fallback)];
        foreach (var chord in chosen is { } own ? [own, .. candidates] : candidates)
        {
            if (TryRegister(chord))
            {
                Current = chord;
                break;
            }
        }
    }

    public event EventHandler? Pressed;

    /// <summary>The registered chord; none when every candidate is taken.</summary>
    public HotkeyChord? Current { get; private set; }

    /// <summary>Releases the chord, so that pressing it can be recorded.</summary>
    public void Suspend() => PInvoke.UnregisterHotKey(_window, Id);

    public void Resume()
    {
        Suspend();
        if (Current is { } chord)
        {
            TryRegister(chord);
        }
    }

    /// <returns>False when the chord is taken; the previous one then stays.</returns>
    public bool TryChange(HotkeyChord chord)
    {
        Suspend();
        if (TryRegister(chord))
        {
            Current = chord;
            return true;
        }

        Resume();
        return false;
    }

    public unsafe void Dispose()
    {
        if (_self.IsAllocated)
        {
            Suspend();
            PInvoke.RemoveWindowSubclass(_window, &Procedure, Id);
            _self.Free();
        }
    }

    private static HotkeyChord Chord(HotkeyBinding binding) => new(
        (binding.Control ? KeyModifiers.Control : default)
            | (binding.Alt ? KeyModifiers.Alt : default)
            | (binding.Shift ? KeyModifiers.Shift : default)
            | (binding.Win ? KeyModifiers.Win : default),
        (int)binding.Key);

    private bool TryRegister(HotkeyChord chord)
    {
        var modifiers = HOT_KEY_MODIFIERS.MOD_NOREPEAT
            | ((chord.Modifiers & KeyModifiers.Alt) != 0 ? HOT_KEY_MODIFIERS.MOD_ALT : default)
            | ((chord.Modifiers & KeyModifiers.Control) != 0 ? HOT_KEY_MODIFIERS.MOD_CONTROL : default)
            | ((chord.Modifiers & KeyModifiers.Shift) != 0 ? HOT_KEY_MODIFIERS.MOD_SHIFT : default)
            | ((chord.Modifiers & KeyModifiers.Win) != 0 ? HOT_KEY_MODIFIERS.MOD_WIN : default);
        return PInvoke.RegisterHotKey(_window, Id, modifiers, (uint)chord.Key);
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvStdcall)])]
    private static LRESULT Procedure(HWND window, uint message, WPARAM wParam, LPARAM lParam, nuint subclass, nuint data)
    {
        if (message == PInvoke.WM_HOTKEY && GCHandle.FromIntPtr((nint)data).Target is GlobalHotkey hotkey)
        {
            hotkey.Pressed?.Invoke(hotkey, EventArgs.Empty);
            return default;
        }

        return PInvoke.DefSubclassProc(window, message, wParam, lParam);
    }
}
