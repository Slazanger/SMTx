using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using SMTx.App;

namespace SMTx.Desktop;

/// <summary>Plays sounds with a program that is included in macOS or most Linux desktops.</summary>
internal sealed class CommandSoundPlayer : ISoundPlayer
{
    private readonly string _program;
    private readonly string _file = Path.Combine(Path.GetTempPath(), $"smtx-{Guid.NewGuid():N}.wav");
    private Process? _playing;

    private CommandSoundPlayer(string program)
    {
        _program = program;
        AppDomain.CurrentDomain.ProcessExit += (_, _) => File.Delete(_file);
    }

    /// <summary>Uses the first of these programs that is installed. Null if none is.</summary>
    public static CommandSoundPlayer? Find(params string[] programs) => Commands.Find(programs) is { } program ? new(program) : null;

    public void Play(byte[] wav)
    {
        Commands.Stop(ref _playing);
        try
        {
            File.WriteAllBytes(_file, wav);
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            Trace.TraceWarning($"Cannot play a sound: {error.Message}");
            return;
        }

        _playing = Commands.Start(_program, _file);
    }
}

/// <summary>Speaks with "say" on macOS or "spd-say" (Speech Dispatcher) on Linux.</summary>
internal sealed class CommandSpeaker : ISpeaker
{
    private readonly string _program;
    private readonly Func<string, double, CultureInfo, string[]> _arguments;
    private Process? _speaking;

    private CommandSpeaker(string program, Func<string, double, CultureInfo, string[]> arguments) => (_program, _arguments) = (program, arguments);

    public static CommandSpeaker? ForMac() => Commands.Find("say") is { } program
        ? new(program, (text, volume, _) => [string.Create(CultureInfo.InvariantCulture, $"[[volm {volume:0.##}]] {text}")])
        : null;

    public static CommandSpeaker? ForLinux() => Commands.Find("spd-say") is { } program
        ? new(program, (text, volume, language) =>
            ["--cancel", "--language", language.TwoLetterISOLanguageName, "--volume", ((int)((volume * 200) - 100)).ToString(CultureInfo.InvariantCulture), "--", text])
        : null;

    public bool Speak(string text, double volume, CultureInfo language)
    {
        Commands.Stop(ref _speaking);
        _speaking = Commands.Start(_program, _arguments(text, Math.Clamp(volume, 0, 1), language));
        return _speaking is not null;
    }
}

internal static class Commands
{
    public static string? Find(params string[] programs)
    {
        string[] folders = (Environment.GetEnvironmentVariable("PATH") ?? "").Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries);
        return programs.SelectMany(program => folders.Select(folder => Path.Combine(folder, program))).FirstOrDefault(File.Exists);
    }

    public static Process? Start(string program, params string[] arguments) => Start(new ProcessStartInfo(program, arguments) { UseShellExecute = false });

    public static Process? Start(ProcessStartInfo start)
    {
        try
        {
            return Process.Start(start);
        }
        catch (Win32Exception error)
        {
            Trace.TraceWarning($"Cannot start {start.FileName}: {error.Message}");
            return null;
        }
    }

    public static void Stop(ref Process? process)
    {
        if (process is { HasExited: false })
        {
            process.Kill();
        }

        process?.Dispose();
        process = null;
    }
}
