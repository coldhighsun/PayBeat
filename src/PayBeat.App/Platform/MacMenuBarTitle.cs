using System.Runtime.InteropServices;
using System.Runtime.Versioning;

namespace PayBeat.App.Platform;

/// <summary>
/// Writes text into the macOS status item that Avalonia created for the tray icon.
/// </summary>
/// <remarks>
/// Avalonia has no API for a status item title and creates the item with a square width, so the item
/// is looked up through the application's status bar window and changed through the Objective-C
/// runtime. That window class and its <c>statusItem</c> key are AppKit internals: when they are not
/// found nothing happens, and the earnings remain available as the icon's tooltip.
/// </remarks>
[SupportedOSPlatform("macos")]
public sealed class MacMenuBarTitle : IMenuBarTitle
{
    private const string ObjectiveC = "/usr/lib/libobjc.A.dylib";

    /// <summary><c>NSVariableStatusItemLength</c>: as wide as the content.</summary>
    private const double VariableLength = -1;

    /// <summary><c>NSSquareStatusItemLength</c>: the width Avalonia creates the item with.</summary>
    private const double SquareLength = -2;

    /// <summary><c>NSImageOnly</c>.</summary>
    private const nint ImageOnly = 1;

    /// <summary><c>NSImageLeft</c>.</summary>
    private const nint ImageLeft = 2;

    /// <inheritdoc/>
    public bool IsSupported => true;

    /// <inheritdoc/>
    public void SetTitle(string? title)
    {
        var item = FindStatusItem();
        if (item == 0)
        {
            return;
        }

        var button = Send(item, Selector("button"));
        if (button == 0)
        {
            return;
        }

        var hasTitle = !string.IsNullOrEmpty(title);
        if (hasTitle)
        {
            // Digits of equal width keep the neighboring menu bar icons from shifting on every tick.
            var fontClass = Class("NSFont");
            var size = SendReturningDouble(
                SendDouble(fontClass, Selector("menuBarFontOfSize:"), 0),
                Selector("pointSize"));
            var font = SendTwoDoubles(fontClass, Selector("monospacedDigitSystemFontOfSize:weight:"), size, 0);
            SendPointer(button, Selector("setFont:"), font);
        }

        SendPointer(button, Selector("setTitle:"), ToNSString(title ?? string.Empty));
        SendPointer(button, Selector("setImagePosition:"), hasTitle ? ImageLeft : ImageOnly);
        SendDouble(item, Selector("setLength:"), hasTitle ? VariableLength : SquareLength);
    }

    /// <summary>
    /// Returns the tray icon's status item, or zero when there is none.
    /// </summary>
    /// <remarks>
    /// AppKit keeps further status bar windows off screen as replicas, so only an item with a menu counts.
    /// </remarks>
    private static nint FindStatusItem()
    {
        var application = Send(Class("NSApplication"), Selector("sharedApplication"));
        var windows = Send(application, Selector("windows"));
        var count = Send(windows, Selector("count"));
        var statusItem = Selector("statusItem");

        for (nint i = 0; i < count; i++)
        {
            var window = SendPointer(windows, Selector("objectAtIndex:"), i);
            if (Marshal.PtrToStringUTF8(object_getClassName(window)) == "NSStatusBarWindow"
                && SendReturningBool(window, Selector("respondsToSelector:"), statusItem) != 0)
            {
                var item = Send(window, statusItem);
                if (item != 0 && Send(item, Selector("menu")) != 0)
                {
                    return item;
                }
            }
        }

        return 0;
    }

    private static nint ToNSString(string text)
    {
        var utf8 = Marshal.StringToCoTaskMemUTF8(text);
        try
        {
            return SendPointer(Class("NSString"), Selector("stringWithUTF8String:"), utf8);
        }
        finally
        {
            Marshal.FreeCoTaskMem(utf8);
        }
    }

    private static nint Class(string name) => objc_getClass(name);

    private static nint Selector(string name) => sel_registerName(name);

    [DllImport(ObjectiveC)]
    private static extern nint objc_getClass([MarshalAs(UnmanagedType.LPUTF8Str)] string name);

    [DllImport(ObjectiveC)]
    private static extern nint object_getClassName(nint instance);

    [DllImport(ObjectiveC)]
    private static extern nint sel_registerName([MarshalAs(UnmanagedType.LPUTF8Str)] string name);

    [DllImport(ObjectiveC, EntryPoint = "objc_msgSend")]
    private static extern nint Send(nint receiver, nint selector);

    [DllImport(ObjectiveC, EntryPoint = "objc_msgSend")]
    private static extern nint SendPointer(nint receiver, nint selector, nint argument);

    // An Objective-C BOOL is one byte; the rest of the return register is undefined.
    [DllImport(ObjectiveC, EntryPoint = "objc_msgSend")]
    private static extern byte SendReturningBool(nint receiver, nint selector, nint argument);

    [DllImport(ObjectiveC, EntryPoint = "objc_msgSend")]
    private static extern nint SendDouble(nint receiver, nint selector, double argument);

    [DllImport(ObjectiveC, EntryPoint = "objc_msgSend")]
    private static extern nint SendTwoDoubles(nint receiver, nint selector, double first, double second);

    [DllImport(ObjectiveC, EntryPoint = "objc_msgSend")]
    private static extern double SendReturningDouble(nint receiver, nint selector);
}
