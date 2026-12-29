using System.ComponentModel;
using System.Runtime.InteropServices;
using Microsoft.Win32;
using Microsoft.Win32.SafeHandles;
using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.UI.WindowsAndMessaging;

namespace Spotlight.App.Tray;

/// <summary>The magnifier shipped beside the program, white or black to suit the taskbar.</summary>
internal sealed class AppIcon : SafeHandleZeroOrMinusOneIsInvalid
{
    private const string ThemeKey = @"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize";

    public static string FilePath => Path.Combine(
        AppContext.BaseDirectory, "Assets", IsTaskbarLight ? "SpotlightBlack.ico" : "SpotlightWhite.ico");

    private static bool IsTaskbarLight
    {
        get
        {
            using var key = Registry.CurrentUser.OpenSubKey(ThemeKey);
            return key?.GetValue("SystemUsesLightTheme") is 1;
        }
    }

    private AppIcon(nint handle)
        : base(ownsHandle: true) => SetHandle(handle);

    /// <param name="size">Edge length in pixels; the closest image in the file is used.</param>
    public static unsafe AppIcon Load(int size)
    {
        fixed (char* path = FilePath)
        {
            var image = PInvoke.LoadImage(
                default, new PCWSTR(path), GDI_IMAGE_TYPE.IMAGE_ICON, size, size, IMAGE_FLAGS.LR_LOADFROMFILE);
            var handle = (nint)image.Value;
            return handle != 0 ? new AppIcon(handle) : throw new Win32Exception(Marshal.GetLastPInvokeError());
        }
    }

    protected override bool ReleaseHandle() => PInvoke.DestroyIcon(new HICON(handle));
}
