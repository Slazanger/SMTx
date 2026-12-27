using System.Diagnostics;
using System.Globalization;
using System.Reflection;
using System.Runtime.InteropServices;
using Avalonia;
using SMTx.App;
using SMTx.App.Diagnostics;
using SMTx.App.Panels;
using SMTx.App.Resources;
using SMTx.Eve.ClientLogs;
using Velopack;

namespace SMTx.Desktop;

internal static class Program
{
    /// <summary>
    /// <c>--settings folder</c> keeps settings somewhere else, for a second setup or for testing. <c>--companion</c> shows what phones, tablets and browsers get, with settings of its own.
    /// </summary>
    // Avalonia needs a single-threaded apartment on Windows.
    [STAThread]
    public static int Main(string[] args)
    {
        // First of all: the installer starts the app for a moment to tell it things, and this ends it again. A new version that was fetched
        // waits until the player wants it, instead of being installed at the next start.
        VelopackApp.Build().SetAutoApplyOnStartup(false).Run();

        var log = StartLog();
        int option = Array.IndexOf(args, "--settings");
        bool isCompanion = args.Contains("--companion");
        string folder = option >= 0 && option + 1 < args.Length
            ? Path.GetFullPath(args[option + 1])
            : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData, Environment.SpecialFolderOption.DoNotVerify), isCompanion ? "SMTx-companion" : "SMTx");
        var (outcome, copy) = OnlyCopy.Start(folder, TimeSpan.FromSeconds(10));
        if (outcome == OnlyCopy.Outcome.OtherCalled)
        {
            return 0;
        }

        log.Open(Path.Combine(folder, "log"), Describe(), isFirst: copy is not null);
        using (copy)
        {
            int code = Configure(AppBuilder.Configure(() => copy is null
                ? new SmtxApplication(null, Platform.Nothing, () => Strings.OtherCopySilent)
                : isCompanion ? new SmtxApplication(folder, AsCompanion(MakePlatform()) with { Log = log, OnlyCopy = copy })
                : new SmtxApplication(folder, MakePlatform() with { Log = log, OnlyCopy = copy, Updater = VelopackUpdater.Find(ReadMetadata("UpdateFeed"), MainWindowViewModel.ReadVersion(), args) }))).StartWithClassicDesktopLifetime(args);
            log.End(); // not after a crash, so that the next start can tell
            return code;
        }
    }

    /// <summary>Keeps everything that is written with Trace, and what ends the app or is lost in the background. It has no file yet, because that can belong to another copy.</summary>
    private static AppLog StartLog()
    {
        var log = new AppLog(TimeProvider.System, LogPrivacy.ForThisComputer());
        Trace.Listeners.Add(log);
        AppDomain.CurrentDomain.UnhandledException += (_, e) => log.Write(LogLevel.Error, $"The app crashed: {e.ExceptionObject}");
        TaskScheduler.UnobservedTaskException += (_, e) => log.Write(LogLevel.Error, $"Something went wrong in the background: {e.Exception}");
        return log;
    }

    /// <summary>The version and the system, for the log. The desktop decides what overlays can do on Linux.</summary>
    private static string Describe()
    {
        string about = $"SMTx {MainWindowViewModel.ReadVersion()}, {RuntimeInformation.OSDescription.Trim()} ({RuntimeInformation.RuntimeIdentifier}), {RuntimeInformation.FrameworkDescription}, {CultureInfo.CurrentUICulture.Name}";
        return OperatingSystem.IsLinux() ? $"{about}, {Environment.GetEnvironmentVariable("XDG_CURRENT_DESKTOP")} {Environment.GetEnvironmentVariable("XDG_SESSION_TYPE")}" : about;
    }

    /// <summary>Compiled in by the project file, if whoever built this had one. Never write it to a log.</summary>
    private static string? EveClientId => ReadMetadata("EveClientId");

    private static string? ReadMetadata(string key) => typeof(Program).Assembly.GetCustomAttributes<AssemblyMetadataAttribute>().FirstOrDefault(data => data.Key == key)?.Value;

    private static Platform MakePlatform() => MakeSystemPlatform() with { EveClientId = EveClientId };

    /// <summary>Only what a phone or a browser has too.</summary>
    private static Platform AsCompanion(Platform desktop) => new(Sounds: desktop.Sounds, Speaker: desktop.Speaker, Tokens: desktop.Tokens, EveClientId: desktop.EveClientId, IsCompanion: true);

    private static Platform MakeSystemPlatform()
    {
        var system = OperatingSystem.IsWindows() ? DesktopSystem.Windows : OperatingSystem.IsMacOS() ? DesktopSystem.MacOS : DesktopSystem.Linux;
        string home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), documents = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
        IReadOnlyList<string> FindLogs() => LogFolders.Find(system, home, documents);
        if (OperatingSystem.IsWindows())
        {
            return new Platform(Capabilities.ClientLogs, FindLogs, new WindowsEveWindows(), new WindowsSoundPlayer(), new WindowsSpeaker(), new WindowsFlasher(), new WindowsTokenStore(), new WindowsOverlays(), new Tray(() => true), FindSmt: FindSmt);
        }

        if (OperatingSystem.IsMacOS())
        {
            return new Platform(Capabilities.ClientLogs, FindLogs, Sounds: CommandSoundPlayer.Find("afplay"), Speaker: CommandSpeaker.ForMac(), Tokens: new MacTokenStore(), Overlays: new MacOverlays(), Tray: new Tray(() => true));
        }

        var linux = new Platform(Capabilities.ClientLogs, FindLogs, Sounds: CommandSoundPlayer.Find("pw-play", "paplay", "aplay"), Speaker: CommandSpeaker.ForLinux(), Tokens: LinuxTokenStore.Find());
        return OperatingSystem.IsLinux() ? linux with { Overlays = LinuxOverlays.Find(), Tray = LinuxTray.Find() } : linux;
    }

    /// <summary>SMT runs on Windows only.</summary>
    private static string? FindSmt() =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "SMT") is var folder && File.Exists(Path.Combine(folder, "MapConfig_05.dat")) ? folder : null;

    // Used by the Avalonia previewer, which finds it by name.
    public static AppBuilder BuildAvaloniaApp() => Configure(AppBuilder.Configure<SmtxApplication>());

    private static AppBuilder Configure(AppBuilder builder) => builder.UsePlatformDetect().LogToTrace();
}
