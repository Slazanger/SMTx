using System.Globalization;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using SMTx.App;

namespace SMTx.Desktop;

[SupportedOSPlatform("windows")]
internal sealed partial class WindowsSoundPlayer : ISoundPlayer
{
    private const uint Async = 0x1, NoDefault = 0x2, FromMemory = 0x4;

    // Windows reads from this buffer during playback, so it must not be moved or collected.
    private byte[]? _playing;

    public unsafe void Play(byte[] wav)
    {
        PlaySoundW(null, 0, 0);
        _playing = GC.AllocateUninitializedArray<byte>(wav.Length, pinned: true);
        wav.CopyTo(_playing, 0);
        PlaySoundW((byte*)Marshal.UnsafeAddrOfPinnedArrayElement(_playing, 0), 0, Async | NoDefault | FromMemory);
    }

    [LibraryImport("winmm.dll")]
    private static unsafe partial int PlaySoundW(byte* sound, nint module, uint flags);
}

/// <summary>The Windows voices, through its own speech interface (SAPI).</summary>
[SupportedOSPlatform("windows")]
internal sealed class WindowsSpeaker : ISpeaker
{
    private const int Async = 1, StopOthers = 2, NotXml = 16;

    private object? _voice;
    private bool _missing;

    public bool Speak(string text, double volume, CultureInfo language)
    {
        if (_missing)
        {
            return false;
        }

        try
        {
            if (_voice is null)
            {
                if (Type.GetTypeFromProgID("SAPI.SpVoice") is not { } type)
                {
                    _missing = true;
                    return false;
                }

                _voice = Activator.CreateInstance(type)!;
            }

            // An English voice cannot read Japanese. In that case, a sound is more useful.
            if (FindVoice(_voice, language) is not { } reader)
            {
                return false;
            }

            Call(_voice, "Voice", BindingFlags.PutRefDispProperty, reader);
            Call(_voice, "Volume", BindingFlags.SetProperty, (int)Math.Round(Math.Clamp(volume, 0, 1) * 100));
            Call(_voice, "Speak", BindingFlags.InvokeMethod, text, Async | StopOthers | NotXml);
            return true;
        }
        catch (Exception error) when (error is COMException or TargetInvocationException or MissingMethodException)
        {
            // No voice or no sound device. The caller plays its sound instead.
            System.Diagnostics.Trace.TraceWarning($"Cannot speak: {(error.InnerException ?? error).Message}");
            return false;
        }
    }

    /// <summary>A voice for the language, from any country.</summary>
    private static object? FindVoice(object voice, CultureInfo language)
    {
        const int WithoutCountry = 0x3FF;
        int wanted = CultureInfo.CreateSpecificCulture(language.Name).LCID & WithoutCountry;
        object voices = Call(voice, "GetVoices", BindingFlags.InvokeMethod, "", "")!;
        int count = (int)Call(voices, "Count", BindingFlags.GetProperty)!;
        for (int i = 0; i < count; i++)
        {
            // Such as "409;9", in hexadecimal.
            object candidate = Call(voices, "Item", BindingFlags.InvokeMethod, i)!;
            string languages = (string)Call(candidate, "GetAttribute", BindingFlags.InvokeMethod, "Language")!;
            if (languages.Split(';').Any(code => int.TryParse(code, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out int id) && (id & WithoutCountry) == wanted))
            {
                return candidate;
            }
        }

        return null;
    }

    private static object? Call(object target, string member, BindingFlags kind, params object?[] values) =>
        target.GetType().InvokeMember(member, kind, null, target, values, CultureInfo.InvariantCulture);
}

[SupportedOSPlatform("windows")]
internal sealed partial class WindowsFlasher : IWindowFlasher
{
    private const uint CaptionAndTaskbar = 3, Times = 5;

    public unsafe void Flash(nint window)
    {
        if (GetForegroundWindow() == window)
        {
            return;
        }

        var info = new FlashInfo { Size = (uint)sizeof(FlashInfo), Window = window, Flags = CaptionAndTaskbar, Count = Times };
        FlashWindowEx(&info);
    }

    [LibraryImport("user32.dll")]
    private static unsafe partial int FlashWindowEx(FlashInfo* info);

    [LibraryImport("user32.dll")]
    private static partial nint GetForegroundWindow();

    [StructLayout(LayoutKind.Sequential)]
    private struct FlashInfo
    {
        public uint Size;
        public nint Window;
        public uint Flags;
        public uint Count;
        public uint Timeout;
    }
}
