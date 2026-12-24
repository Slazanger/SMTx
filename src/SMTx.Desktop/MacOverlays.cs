using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using SMTx.App;

namespace SMTx.Desktop;

/// <summary>Windows above the game on macOS. There are no keys: an app that is not in front has to be allowed to watch the keyboard by the player.</summary>
[SupportedOSPlatform("macos")]
internal sealed partial class MacOverlays : IOverlayPlatform
{
    private const string Library = "/usr/lib/libobjc.A.dylib";

    // Above usual windows, on every desktop, and beside apps that fill the screen.
    private const long StatusWindowLevel = 25, OnAllDesktops = 1 << 0, Stationary = 1 << 4, BesideFullScreen = 1 << 8;

    public OverlaySupport Support { get; } = new(ClickThrough: true, Hotkey: false, StaysOnTop: true);

    public bool LetClicksThrough(nint window, bool through)
    {
        SendBool(window, Selector("setIgnoresMouseEvents:"), through);
        SendLong(window, Selector("setLevel:"), StatusWindowLevel);
        SendLong(window, Selector("setCollectionBehavior:"), OnAllDesktops | Stationary | BesideFullScreen);
        return AskBool(window, Selector("ignoresMouseEvents")) == through;
    }

    public IDisposable? TakeHotkey(Action pressed) => null;

    [LibraryImport(Library, EntryPoint = "sel_registerName", StringMarshalling = StringMarshalling.Utf8)]
    private static partial nint Selector(string name);

    [LibraryImport(Library, EntryPoint = "objc_msgSend")]
    private static partial void SendBool(nint target, nint selector, [MarshalAs(UnmanagedType.I1)] bool value);

    [LibraryImport(Library, EntryPoint = "objc_msgSend")]
    private static partial void SendLong(nint target, nint selector, long value);

    [LibraryImport(Library, EntryPoint = "objc_msgSend")]
    [return: MarshalAs(UnmanagedType.I1)]
    private static partial bool AskBool(nint target, nint selector);
}
