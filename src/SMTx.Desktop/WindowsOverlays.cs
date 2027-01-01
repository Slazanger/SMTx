using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using SMTx.App;

namespace SMTx.Desktop;

/// <summary>
/// Windows above the game on Windows. Works above every window, including a game in full-screen windowed mode, but not above a game in exclusive
/// full-screen mode.
/// </summary>
[SupportedOSPlatform("windows")]
internal sealed partial class WindowsOverlays(uint modifiers = WindowsOverlays.ControlAltShift, uint key = 'T') : IOverlayPlatform
{
    public const uint ControlAltShift = 0x1 | 0x2 | 0x4;

    private const int ExtendedStyle = -20;
    private const long Transparent = 0x20, ToolWindow = 0x80, Layered = 0x80000, NoActivate = 0x08000000;
    private const uint NoRepeat = 0x4000, HotkeyMessage = 0x312, QuitMessage = 0x12;

    public OverlaySupport Support { get; } = new(ClickThrough: true, Hotkey: true, StaysOnTop: true);

    public bool LetClicksThrough(nint window, bool through)
    {
        // Never in the Alt+Tab list: this makes it a tool window, just as the overlay itself asks not to be shown in the taskbar.
        long style = GetWindowLongPtrW(window, ExtendedStyle) | ToolWindow;
        const long Through = Transparent | Layered | NoActivate;
        SetWindowLongPtrW(window, ExtendedStyle, (nint)(through ? style | Through : style & ~Through));
        if (through)
        {
            // A layered window is not drawn at all until its attributes are set.
            SetLayeredWindowAttributes(window, 0, 255, 2);
        }

        return (GetWindowLongPtrW(window, ExtendedStyle) & Transparent) != 0 == through;
    }

    public IDisposable? TakeHotkey(Action pressed)
    {
        var hotkey = new Hotkey(modifiers, key, pressed);
        return hotkey.IsTaken ? hotkey : null;
    }

    /// <summary>Windows notifies the thread that registered the hotkey, so this class has its own thread.</summary>
    private sealed class Hotkey : IDisposable
    {
        private readonly Thread _thread;
        private uint _id;

        public Hotkey(uint modifiers, uint key, Action pressed)
        {
            using var asked = new ManualResetEventSlim();
            _thread = new Thread(() =>
            {
                _id = GetCurrentThreadId();
                PeekMessageW(out _, 0, 0, 0, 0); // from here on, messages can be sent to the thread
                IsTaken = RegisterHotKey(0, 1, modifiers | NoRepeat, key) != 0;
                bool isTaken = IsTaken;
                asked.Set();
                while (isTaken && GetMessageW(out var message, 0, 0, 0) > 0)
                {
                    if (message.Kind == HotkeyMessage)
                    {
                        pressed();
                    }
                }

                if (isTaken)
                {
                    UnregisterHotKey(0, 1);
                }
            })
            { IsBackground = true, Name = "Overlay keys" };
            _thread.Start();
            asked.Wait();
        }

        public bool IsTaken { get; private set; }

        public void Dispose()
        {
            PostThreadMessageW(_id, QuitMessage, 0, 0);
            _thread.Join(TimeSpan.FromSeconds(1)); // so that the keys are free afterwards
        }
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct Message
    {
        public nint Window;
        public uint Kind;
        public nint First, Second;
        public uint Time;
        public int X, Y, Extra;
    }

    [LibraryImport("user32.dll")]
    private static partial nint GetWindowLongPtrW(nint window, int index);

    [LibraryImport("user32.dll")]
    private static partial nint SetWindowLongPtrW(nint window, int index, nint value);

    [LibraryImport("user32.dll")]
    private static partial int SetLayeredWindowAttributes(nint window, uint key, byte alpha, uint flags);

    [LibraryImport("user32.dll")]
    private static partial int RegisterHotKey(nint window, int id, uint modifiers, uint key);

    [LibraryImport("user32.dll")]
    private static partial int UnregisterHotKey(nint window, int id);

    [LibraryImport("user32.dll")]
    private static partial int GetMessageW(out Message message, nint window, uint first, uint last);

    [LibraryImport("user32.dll")]
    private static partial int PeekMessageW(out Message message, nint window, uint first, uint last, uint remove);

    [LibraryImport("user32.dll")]
    private static partial int PostThreadMessageW(uint thread, uint message, nint first, nint second);

    [LibraryImport("kernel32.dll")]
    private static partial uint GetCurrentThreadId();
}
