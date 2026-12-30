using System.ComponentModel;
using System.Runtime.InteropServices;
using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.Security.Cryptography;

namespace Spotlight.App.Launching;

/// <summary>DPAPI: what it encrypts, only the same Windows user can read back.</summary>
internal static class UserDataProtection
{
    /// <exception cref="Win32Exception">Windows could not encrypt.</exception>
    public static unsafe byte[] Protect(ReadOnlySpan<byte> data)
    {
        fixed (byte* bytes = data)
        {
            var input = new CRYPT_INTEGER_BLOB { cbData = (uint)data.Length, pbData = bytes };
            CRYPT_INTEGER_BLOB output = default;
            return PInvoke.CryptProtectData(
                &input, default(PCWSTR), null, null, null, PInvoke.CRYPTPROTECT_UI_FORBIDDEN, &output)
                    ? Take(output)
                    : throw new Win32Exception(Marshal.GetLastPInvokeError());
        }
    }

    /// <returns>Null when this user did not encrypt the data, or it is damaged.</returns>
    public static unsafe byte[]? Unprotect(ReadOnlySpan<byte> data)
    {
        fixed (byte* bytes = data)
        {
            var input = new CRYPT_INTEGER_BLOB { cbData = (uint)data.Length, pbData = bytes };
            CRYPT_INTEGER_BLOB output = default;
            return PInvoke.CryptUnprotectData(
                &input, null, null, null, null, PInvoke.CRYPTPROTECT_UI_FORBIDDEN, &output)
                    ? Take(output)
                    : null;
        }
    }

    // The system allocates the result, which is copied out and freed.
    private static unsafe byte[] Take(CRYPT_INTEGER_BLOB blob)
    {
        try
        {
            return new ReadOnlySpan<byte>(blob.pbData, (int)blob.cbData).ToArray();
        }
        finally
        {
            PInvoke.LocalFree(new HLOCAL(blob.pbData));
        }
    }
}
