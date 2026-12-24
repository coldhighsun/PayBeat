using System.Globalization;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using System.Text;

namespace PayBeat.App.Platform;

/// <summary>
/// The language the user chose for the operating system UI.
/// </summary>
public static class SystemLanguage
{
    private const string CoreFoundation = "/System/Library/Frameworks/CoreFoundation.framework/CoreFoundation";

    private const uint Utf8Encoding = 0x08000100;

    /// <summary>
    /// Gets the language tag of the system UI language, such as <c>"zh-Hans-CN"</c>.
    /// </summary>
    /// <remarks>
    /// On macOS .NET derives <see cref="CultureInfo.CurrentUICulture"/> from the <c>LANG</c>
    /// environment variable when a terminal or IDE sets it, regardless of the system language,
    /// so the preferred language list of the system is read instead.
    /// </remarks>
    /// <returns>The language tag.</returns>
    public static string Current() =>
        (OperatingSystem.IsMacOS() ? MacPreferredLanguage() : null) ?? CultureInfo.CurrentUICulture.Name;

    [SupportedOSPlatform("macos")]
    private static string? MacPreferredLanguage()
    {
        var languages = CFLocaleCopyPreferredLanguages();
        if (languages == 0)
        {
            return null;
        }

        try
        {
            if (CFArrayGetCount(languages) == 0)
            {
                return null;
            }

            var buffer = new byte[64];
            return CFStringGetCString(CFArrayGetValueAtIndex(languages, 0), buffer, buffer.Length, Utf8Encoding)
                ? Encoding.UTF8.GetString(buffer, 0, Array.IndexOf(buffer, (byte)0))
                : null;
        }
        finally
        {
            CFRelease(languages);
        }
    }

    [DllImport(CoreFoundation)]
    private static extern nint CFArrayGetCount(nint array);

    [DllImport(CoreFoundation)]
    private static extern nint CFArrayGetValueAtIndex(nint array, nint index);

    [DllImport(CoreFoundation)]
    private static extern nint CFLocaleCopyPreferredLanguages();

    [DllImport(CoreFoundation)]
    private static extern void CFRelease(nint handle);

    [DllImport(CoreFoundation)]
    [return: MarshalAs(UnmanagedType.U1)]
    private static extern bool CFStringGetCString(nint text, byte[] buffer, nint bufferSize, uint encoding);
}
