using System.Runtime.InteropServices;
using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.Graphics.Gdi;
using Windows.Win32.UI.Shell;

namespace Spotlight.App.Icons;

/// <summary>Pixels of the icon Windows shows for an item: premultiplied BGRA, top row first.</summary>
internal sealed record ShellImage(int Width, int Height, byte[] Pixels)
{
    private const int BytesPerPixel = 4;

    public static unsafe ShellImage? Read(string parsingName, int size)
    {
        PInvoke.SHCreateItemFromParsingName<IShellItemImageFactory>(parsingName, null, out var factory)
            .ThrowOnFailure();
        factory.GetImage(new SIZE(size, size), SIIGBF.SIIGBF_ICONONLY, out var handle);
        using (handle)
        {
            var bitmap = new HBITMAP(handle.DangerousGetHandle());
            BITMAP info = default;
            if (PInvoke.GetObject(new HGDIOBJ(handle.DangerousGetHandle()), sizeof(BITMAP), &info) == 0)
            {
                return null;
            }

            var width = info.bmWidth;
            var height = Math.Abs(info.bmHeight);
            var request = default(BITMAPINFO);
            request.bmiHeader.biSize = (uint)sizeof(BITMAPINFOHEADER);
            request.bmiHeader.biWidth = width;
            // A negative height asks for the top row first.
            request.bmiHeader.biHeight = -height;
            request.bmiHeader.biPlanes = 1;
            request.bmiHeader.biBitCount = BytesPerPixel * 8;

            var pixels = new byte[width * height * BytesPerPixel];
            var screen = PInvoke.GetDC(HWND.Null);
            try
            {
                fixed (byte* target = pixels)
                {
                    var lines = PInvoke.GetDIBits(
                        screen, bitmap, 0, (uint)height, target, &request, DIB_USAGE.DIB_RGB_COLORS);
                    return lines == height ? new ShellImage(width, height, pixels) : null;
                }
            }
            finally
            {
                _ = PInvoke.ReleaseDC(HWND.Null, screen);
            }
        }
    }
}
