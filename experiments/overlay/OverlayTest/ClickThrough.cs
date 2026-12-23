using System.Runtime.InteropServices;
using Avalonia.Controls;

namespace OverlayTest;

/// <summary>Asks the window system to let clicks pass through a window. Avalonia has no setting for this.</summary>
internal static partial class ClickThrough
{
    /// <returns>What was done, or why it could not be. Accepted by the system does not mean it works.</returns>
    public static string Set(Window window, bool on)
    {
        var handle = window.TryGetPlatformHandle();
        if (handle is null)
        {
            return "no window handle";
        }

        return handle.HandleDescriptor switch
        {
            "HWND" => Windows(handle.Handle, on),
            "NSWindow" => Mac(handle.Handle, on),
            "XID" => X11(handle.Handle, on),
            _ => $"NOT POSSIBLE HERE: no known way for a \"{handle.HandleDescriptor}\" window",
        };
    }

    private static string Windows(nint window, bool on)
    {
        const int ExtendedStyle = -20;
        const long Transparent = 0x20, ToolWindow = 0x80, Layered = 0x80000, NoActivate = 0x08000000;
        const long Wanted = Transparent | ToolWindow | Layered | NoActivate;
        long style = GetWindowLongPtr(window, ExtendedStyle);
        SetWindowLongPtr(window, ExtendedStyle, (nint)(on ? style | Wanted : style & ~Wanted));
        if (on)
        {
            SetLayeredWindowAttributes(window, 0, 255, 2);
        }

        return $"extended style is 0x{GetWindowLongPtr(window, ExtendedStyle):X}";
    }

    private static string Mac(nint window, bool on)
    {
        const long StatusWindowLevel = 25;
        const long AllSpaces = 1 << 0, Stationary = 1 << 4, OverFullScreenApps = 1 << 8;
        SendBool(window, Selector("setIgnoresMouseEvents:"), on);
        SendLong(window, Selector("setLevel:"), StatusWindowLevel);
        SendLong(window, Selector("setCollectionBehavior:"), AllSpaces | Stationary | OverFullScreenApps);
        return "ignoresMouseEvents, level and collectionBehavior set";
    }

    private static string X11(nint window, bool on)
    {
        const int Input = 2;
        nint display = XOpenDisplay(0);
        if (display == 0)
        {
            return "could not open the X11 display";
        }

        // An empty input area: the window is drawn but takes no clicks. 0 puts the normal area back.
        nint region = on ? XFixesCreateRegion(display, 0, 0) : 0;
        XFixesSetWindowShapeRegion(display, window, Input, 0, 0, region);
        XSync(display, 0);
        nint rectangles = XShapeGetRectangles(display, window, Input, out int count, out _);
        if (rectangles != 0)
        {
            XFree(rectangles);
        }

        XCloseDisplay(display);
        return $"the X server reports {count} input area(s); 0 means clicks pass through";
    }

    [LibraryImport("user32", EntryPoint = "GetWindowLongPtrW")] private static partial nint GetWindowLongPtr(nint window, int index);
    [LibraryImport("user32", EntryPoint = "SetWindowLongPtrW")] private static partial nint SetWindowLongPtr(nint window, int index, nint value);
    [LibraryImport("user32")] private static partial int SetLayeredWindowAttributes(nint window, uint key, byte alpha, uint flags);

    private const string ObjC = "/usr/lib/libobjc.A.dylib";
    [LibraryImport(ObjC, EntryPoint = "sel_registerName", StringMarshalling = StringMarshalling.Utf8)] private static partial nint Selector(string name);
    [LibraryImport(ObjC, EntryPoint = "objc_msgSend")] private static partial void SendBool(nint target, nint selector, [MarshalAs(UnmanagedType.I1)] bool value);
    [LibraryImport(ObjC, EntryPoint = "objc_msgSend")] private static partial void SendLong(nint target, nint selector, long value);

    [LibraryImport("libX11.so.6")] private static partial nint XOpenDisplay(nint name);
    [LibraryImport("libX11.so.6")] private static partial int XCloseDisplay(nint display);
    [LibraryImport("libX11.so.6")] private static partial int XSync(nint display, int discard);
    [LibraryImport("libX11.so.6")] private static partial int XFree(nint data);
    [LibraryImport("libXfixes.so.3")] private static partial nint XFixesCreateRegion(nint display, nint rectangles, int count);
    [LibraryImport("libXfixes.so.3")] private static partial void XFixesSetWindowShapeRegion(nint display, nint window, int kind, int x, int y, nint region);
    [LibraryImport("libXext.so.6")] private static partial nint XShapeGetRectangles(nint display, nint window, int kind, out int count, out int ordering);
}
