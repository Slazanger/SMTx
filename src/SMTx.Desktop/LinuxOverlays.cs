using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using SMTx.App;

namespace SMTx.Desktop;

/// <summary>
/// Windows above the game on Linux, through X11, which Avalonia uses under Wayland too. Wayland itself has no way for a window to stay on top, and no
/// hotkeys for programs that are not in front, so the app says so there.
/// </summary>
[SupportedOSPlatform("linux")]
internal sealed unsafe partial class LinuxOverlays : IOverlayPlatform
{
    private const string X11 = "libX11.so.6", Fixes = "libXfixes.so.3", Shapes = "libXext.so.6", C = "libc";
    private const int InputShape = 2, KeyPress = 2, KeyRelease = 3, Asynchronous = 1;
    private const uint Shift = 1, CapsLock = 2, Control = 4, Alt = 8, NumLock = 16;
    private const short CanRead = 1;

    private static readonly Lock Handling = new();
    private static int s_errors;

    private readonly string _key;

    /// <param name="isWayland">The desktop uses Wayland.</param>
    /// <param name="key">The name of the key to press with Ctrl, Alt and Shift.</param>
    public LinuxOverlays(bool isWayland, string key = "t")
    {
        _key = key;
        bool hasX11 = Has(X11);
        Support = new(ClickThrough: hasX11 && Has(Fixes) && Has(Shapes), Hotkey: hasX11 && !isWayland, StaysOnTop: !isWayland);
    }

    public OverlaySupport Support { get; }

    public static LinuxOverlays Find() =>
        new(Environment.GetEnvironmentVariable("XDG_SESSION_TYPE") == "wayland" || !string.IsNullOrEmpty(Environment.GetEnvironmentVariable("WAYLAND_DISPLAY")));

    public bool LetClicksThrough(nint window, bool through)
    {
        nint display = Support.ClickThrough ? XOpenDisplay(0) : 0;
        if (display == 0)
        {
            return false;
        }

        try
        {
            int count = -1;
            return HasNoError(display, () =>
            {
                // An empty input area: the window is drawn but takes no clicks. Passing no area restores the usual one.
                nint region = through ? XFixesCreateRegion(display, 0, 0) : 0;
                XFixesSetWindowShapeRegion(display, window, InputShape, 0, 0, region);
                if (region != 0)
                {
                    XFixesDestroyRegion(display, region);
                }

                nint areas = XShapeGetRectangles(display, window, InputShape, out count, out _);
                if (areas != 0)
                {
                    XFree(areas);
                }
            }) && count == 0 == through;
        }
        finally
        {
            XCloseDisplay(display);
        }
    }

    public IDisposable? TakeHotkey(Action pressed)
    {
        if (!Support.Hotkey)
        {
            return null;
        }

        var hotkey = new Hotkey(_key, pressed);
        return hotkey.IsTaken ? hotkey : null;
    }

    private static bool Has(string library)
    {
        if (NativeLibrary.TryLoad(library, out nint handle))
        {
            NativeLibrary.Free(handle);
            return true;
        }

        return false;
    }

    private static bool HasNoError(nint display, Action ask)
    {
        lock (Handling)
        {
            int before = Volatile.Read(ref s_errors);
            nint handler = XSetErrorHandler((nint)(delegate* unmanaged<nint, nint, int>)&CountError);
            ask();
            XSync(display, 0);
            XSetErrorHandler(handler);
            return Volatile.Read(ref s_errors) == before;
        }
    }

    // Xlib ends the program on any error that is not handled, and "these keys are taken" is an error.
    [UnmanagedCallersOnly]
    private static int CountError(nint display, nint error)
    {
        Interlocked.Increment(ref s_errors);
        return 0;
    }

    /// <summary>Has its own connection and thread, which sleeps until a key is pressed.</summary>
    private sealed class Hotkey : IDisposable
    {
        private readonly Thread _thread;
        private readonly int[] _pipe = new int[2];

        public Hotkey(string key, Action pressed)
        {
            using var asked = new ManualResetEventSlim();
            fixed (int* pipe = _pipe)
            {
                if (OpenPipe(pipe) != 0)
                {
                    _thread = Thread.CurrentThread;
                    return;
                }
            }

            _thread = new Thread(() =>
            {
                nint display = XOpenDisplay(0);
                bool isTaken = display != 0 && Grab(display, key);
                IsTaken = isTaken;
                asked.Set();
                if (isTaken)
                {
                    Listen(display, pressed);
                }

                if (display != 0)
                {
                    XCloseDisplay(display); // releases the keys
                }

                _ = CloseFile(_pipe[0]);
                _ = CloseFile(_pipe[1]);
            })
            { IsBackground = true, Name = "Overlay keys" };
            _thread.Start();
            asked.Wait();
        }

        public bool IsTaken { get; private set; }

        public void Dispose()
        {
            byte any = 0;
            _ = Write(_pipe[1], &any, 1);
            _thread.Join(TimeSpan.FromSeconds(1));
        }

        private static bool Grab(nint display, string key)
        {
            byte code = XKeysymToKeycode(display, XStringToKeysym(key));
            if (code == 0)
            {
                return false;
            }

            XkbSetDetectableAutoRepeat(display, 1, 0);
            return HasNoError(display, () =>
            {
                // Caps Lock and Num Lock count as modifier keys being held.
                foreach (uint locks in (ReadOnlySpan<uint>)[0, CapsLock, NumLock, CapsLock | NumLock])
                {
                    _ = XGrabKey(display, code, Control | Alt | Shift | locks, XDefaultRootWindow(display), 0, Asynchronous, Asynchronous);
                }
            });
        }

        private void Listen(nint display, Action pressed)
        {
            bool isDown = false;
            var waits = stackalloc Wait[2] { new() { File = XConnectionNumber(display), Wanted = CanRead }, new() { File = _pipe[0], Wanted = CanRead } };
            long* found = stackalloc long[24];
            while (true)
            {
                while (XPending(display) > 0)
                {
                    _ = XNextEvent(display, found);
                    int kind = *(int*)found;
                    if (kind == KeyPress && !isDown)
                    {
                        pressed();
                    }

                    // Holding a key sends repeated presses, but only one release.
                    isDown = kind == KeyPress || (kind != KeyRelease && isDown);
                }

                int ready = Poll(waits, 2, -1);
                if (waits[1].Found != 0 || (ready > 0 && (waits[0].Found & ~CanRead) != 0))
                {
                    return;
                }
            }
        }
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct Wait
    {
        public int File;
        public short Wanted, Found;
    }

    [LibraryImport(X11)]
    private static partial nint XOpenDisplay(nint name);

    [LibraryImport(X11)]
    private static partial int XCloseDisplay(nint display);

    [LibraryImport(X11)]
    private static partial int XSync(nint display, int discard);

    [LibraryImport(X11)]
    private static partial int XFree(nint data);

    [LibraryImport(X11)]
    private static partial int XPending(nint display);

    [LibraryImport(X11)]
    private static partial int XNextEvent(nint display, long* found);

    [LibraryImport(X11)]
    private static partial int XConnectionNumber(nint display);

    [LibraryImport(X11)]
    private static partial nint XDefaultRootWindow(nint display);

    [LibraryImport(X11)]
    private static partial nint XSetErrorHandler(nint handler);

    [LibraryImport(X11, StringMarshalling = StringMarshalling.Utf8)]
    private static partial nint XStringToKeysym(string name);

    [LibraryImport(X11)]
    private static partial byte XKeysymToKeycode(nint display, nint key);

    [LibraryImport(X11)]
    private static partial int XkbSetDetectableAutoRepeat(nint display, int on, nint supported);

    [LibraryImport(X11)]
    private static partial int XGrabKey(nint display, int key, uint modifiers, nint window, int ownerEvents, int pointer, int keyboard);

    [LibraryImport(Fixes)]
    private static partial nint XFixesCreateRegion(nint display, nint rectangles, int count);

    [LibraryImport(Fixes)]
    private static partial void XFixesDestroyRegion(nint display, nint region);

    [LibraryImport(Fixes)]
    private static partial void XFixesSetWindowShapeRegion(nint display, nint window, int kind, int x, int y, nint region);

    [LibraryImport(Shapes)]
    private static partial nint XShapeGetRectangles(nint display, nint window, int kind, out int count, out int ordering);

    [LibraryImport(C, EntryPoint = "pipe")]
    private static partial int OpenPipe(int* ends);

    [LibraryImport(C, EntryPoint = "close")]
    private static partial int CloseFile(int file);

    [LibraryImport(C, EntryPoint = "write")]
    private static partial nint Write(int file, byte* data, nint length);

    [LibraryImport(C, EntryPoint = "poll")]
    private static partial int Poll(Wait* files, nuint count, int milliseconds);
}
