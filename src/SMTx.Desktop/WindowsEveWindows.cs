using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using SMTx.App;

namespace SMTx.Desktop;

/// <summary>Reads the titles of all windows, which Windows allows without asking the player.</summary>
[SupportedOSPlatform("windows")]
internal sealed partial class WindowsEveWindows : IEveWindows
{
    private const int LongestTitle = 256;

    public EveWindows Look()
    {
        var characters = new HashSet<string>();
        var handle = GCHandle.Alloc(characters);
        try
        {
            unsafe
            {
                EnumWindows(&Add, GCHandle.ToIntPtr(handle));
            }
        }
        finally
        {
            handle.Free();
        }

        return new EveWindows(characters, EveWindows.CharacterIn(TitleOf(GetForegroundWindow())));
    }

    [UnmanagedCallersOnly]
    private static int Add(nint window, nint list)
    {
        if (EveWindows.CharacterIn(TitleOf(window)) is { } character)
        {
            ((HashSet<string>)GCHandle.FromIntPtr(list).Target!).Add(character);
        }

        return 1;
    }

    private static string TitleOf(nint window)
    {
        Span<char> title = stackalloc char[LongestTitle];
        unsafe
        {
            fixed (char* start = title)
            {
                return new string(title[..GetWindowTextW(window, start, LongestTitle)]);
            }
        }
    }

    [LibraryImport("user32.dll")]
    private static unsafe partial int EnumWindows(delegate* unmanaged<nint, nint, int> callback, nint parameter);

    [LibraryImport("user32.dll")]
    private static unsafe partial int GetWindowTextW(nint window, char* text, int length);

    [LibraryImport("user32.dll")]
    private static partial nint GetForegroundWindow();
}
