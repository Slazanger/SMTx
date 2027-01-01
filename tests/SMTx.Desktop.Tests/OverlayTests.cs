using System.Runtime.InteropServices;
using System.Runtime.Versioning;

namespace SMTx.Desktop.Tests;

public sealed partial class OverlayTests
{
    private const uint KeyF24 = 0x87; // no keyboard has this key, so nobody else uses it

    [Fact]
    [SupportedOSPlatform("windows")]
    public void Windows_gives_the_keys_to_one_program_and_takes_them_back()
    {
        Assert.SkipUnless(OperatingSystem.IsWindows(), "Only Windows.");
        var overlays = new WindowsOverlays(WindowsOverlays.ControlAltShift, KeyF24);

        var first = overlays.TakeHotkey(() => { });
        Assert.NotNull(first);
        Assert.Null(overlays.TakeHotkey(() => { }));
        first.Dispose();
        using var again = overlays.TakeHotkey(() => { });
        Assert.NotNull(again);
    }

    [Fact]
    [SupportedOSPlatform("windows")]
    public void Windows_says_no_for_a_window_that_is_not_there()
    {
        Assert.SkipUnless(OperatingSystem.IsWindows(), "Only Windows.");
        Assert.False(new WindowsOverlays().LetClicksThrough(0, true));
    }

    [Fact]
    [SupportedOSPlatform("linux")]
    public async Task Linux_hears_the_keys_and_gives_them_to_one_program()
    {
        Assert.SkipUnless(OperatingSystem.IsLinux(), "Only Linux.");
        nint display = NativeLibrary.TryLoad("libX11.so.6", out _) && NativeLibrary.TryLoad("libXtst.so.6", out _) ? XOpenDisplay(0) : 0;
        Assert.SkipWhen(display == 0, "There is no X11 desktop, or nothing that can press its keys.");
        var overlays = new LinuxOverlays(isWayland: false, key: "F12");
        var pressed = new SemaphoreSlim(0);

        var hotkey = overlays.TakeHotkey(() => pressed.Release());
        Assert.NotNull(hotkey);
        Assert.Null(overlays.TakeHotkey(() => { }));
        string[] keys = ["Control_L", "Alt_L", "Shift_L", "F12"];
        Press(keys, 1);
        bool heard = await pressed.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);
        Press(keys.Reverse(), 0);
        hotkey.Dispose();
        Assert.True(heard);

        using var again = overlays.TakeHotkey(() => { });
        Assert.NotNull(again);
        XCloseDisplay(display);

        void Press(IEnumerable<string> names, int down)
        {
            foreach (string name in names)
            {
                XTestFakeKeyEvent(display, XKeysymToKeycode(display, XStringToKeysym(name)), down, 0);
            }

            XSync(display, 0);
        }
    }

    [Fact]
    [SupportedOSPlatform("linux")]
    public void Linux_lets_clicks_through_a_window_and_takes_them_again()
    {
        Assert.SkipUnless(OperatingSystem.IsLinux(), "Only Linux.");
        nint display = NativeLibrary.TryLoad("libX11.so.6", out _) ? XOpenDisplay(0) : 0;
        var overlays = new LinuxOverlays(isWayland: true);
        Assert.SkipWhen(display == 0 || !overlays.Support.ClickThrough, "There is no X11 desktop.");
        nint window = XCreateSimpleWindow(display, XDefaultRootWindow(display), 0, 0, 100, 100, 0, 0, 0);
        XSync(display, 0);

        Assert.True(overlays.LetClicksThrough(window, true));
        Assert.True(overlays.LetClicksThrough(window, false));
        XDestroyWindow(display, window);
        XSync(display, 0);
        Assert.False(overlays.LetClicksThrough(window, true)); // and the program keeps running
        XCloseDisplay(display);

        // Wayland does not support such hotkeys, and the app has to know that.
        Assert.Equal((false, false), (overlays.Support.Hotkey, overlays.Support.StaysOnTop));
        Assert.Null(overlays.TakeHotkey(() => { }));
    }

    [LibraryImport("libX11.so.6")]
    private static partial nint XOpenDisplay(nint name);

    [LibraryImport("libX11.so.6")]
    private static partial int XCloseDisplay(nint display);

    [LibraryImport("libX11.so.6")]
    private static partial int XSync(nint display, int discard);

    [LibraryImport("libX11.so.6")]
    private static partial nint XDefaultRootWindow(nint display);

    [LibraryImport("libX11.so.6")]
    private static partial nint XCreateSimpleWindow(nint display, nint parent, int x, int y, uint width, uint height, uint border, nuint borderColour, nuint background);

    [LibraryImport("libX11.so.6")]
    private static partial int XDestroyWindow(nint display, nint window);

    [LibraryImport("libX11.so.6", StringMarshalling = StringMarshalling.Utf8)]
    private static partial nint XStringToKeysym(string name);

    [LibraryImport("libX11.so.6")]
    private static partial byte XKeysymToKeycode(nint display, nint key);

    [LibraryImport("libXtst.so.6")]
    private static partial int XTestFakeKeyEvent(nint display, uint key, int down, nuint delay);
}
