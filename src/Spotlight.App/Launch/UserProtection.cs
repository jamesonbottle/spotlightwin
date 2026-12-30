using System.Runtime.InteropServices;
using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.Security.Cryptography;

namespace Spotlight.App.Launching;

/// <summary>Windows data protection (DPAPI): only the same Windows user can read the result.</summary>
internal static class UserProtection
{
    /// <returns>Null when Windows cannot encrypt the data.</returns>
    public static byte[]? Protect(byte[] data) => Transform(data, protect: true);

    /// <returns>Null for data that is damaged or was protected by someone else.</returns>
    public static byte[]? Unprotect(byte[] data) => Transform(data, protect: false);

    private static unsafe byte[]? Transform(byte[] data, bool protect)
    {
        fixed (byte* bytes = data)
        {
            var input = new CRYPT_INTEGER_BLOB { cbData = (uint)data.Length, pbData = bytes };
            var output = default(CRYPT_INTEGER_BLOB);
            bool done = protect
                ? PInvoke.CryptProtectData(
                    &input, default(PCWSTR), (CRYPT_INTEGER_BLOB*)null, null,
                    (CRYPTPROTECT_PROMPTSTRUCT*)null, PInvoke.CRYPTPROTECT_UI_FORBIDDEN, &output)
                : PInvoke.CryptUnprotectData(
                    &input, (PWSTR*)null, (CRYPT_INTEGER_BLOB*)null, null,
                    (CRYPTPROTECT_PROMPTSTRUCT*)null, PInvoke.CRYPTPROTECT_UI_FORBIDDEN, &output);
            if (!done)
            {
                return null;
            }

            try
            {
                return new ReadOnlySpan<byte>(output.pbData, (int)output.cbData).ToArray();
            }
            finally
            {
                // Windows allocated it with LocalAlloc, which this frees.
                Marshal.FreeHGlobal((nint)output.pbData);
            }
        }
    }
}
