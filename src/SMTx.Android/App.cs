using System.Diagnostics;
using System.Globalization;
using System.Reflection;
using System.Runtime.InteropServices;
using Android.App;
using Android.Content;
using Android.Content.PM;
using Android.Runtime;
using Avalonia;
using Avalonia.Android;
using SMTx.App;
using SMTx.App.Diagnostics;
using SMTx.Eve.SignIn;
using BuildInfo = Android.OS.Build;

namespace SMTx.Android;

/// <summary>Starts the app. It lives as long as its process, while Android can throw the activity away and make another one.</summary>
[Application]
public sealed class App(nint handle, JniHandleOwnership ownership) : AvaloniaAndroidApplication<SmtxApplication>(handle, ownership)
{
    protected override AppBuilder CreateAppBuilder()
    {
        string folder = FilesDir!.AbsolutePath;
        var log = StartLog(folder);
        var platform = new Platform(Sounds: new AndroidSoundPlayer(), Speaker: new AndroidSpeaker(this), Tokens: new AndroidTokenStore(Path.Combine(NoBackupFilesDir!.AbsolutePath, "sign-ins")),
            EveClientId: EveClientId, Log: log, IsCompanion: true, SignInCallback: new AppCallback(AppCallback.UsualAddress));
        return AppBuilder.Configure(() => new SmtxApplication(folder, platform)).UseAndroid().LogToTrace();
    }

    /// <summary>Compiled in by the project file, if whoever built this had one. Never write it to a log.</summary>
    private static string? EveClientId => typeof(App).Assembly.GetCustomAttributes<AssemblyMetadataAttribute>().FirstOrDefault(data => data.Key == "EveClientId")?.Value;

    /// <summary>Keeps everything that is written with Trace, and what ends the app or is lost in the background.</summary>
    private static AppLog StartLog(string folder)
    {
        var log = new AppLog(TimeProvider.System, LogPrivacy.ForThisComputer());
        Trace.Listeners.Add(log);
        AppDomain.CurrentDomain.UnhandledException += (_, e) => log.Write(LogLevel.Error, $"The app crashed: {e.ExceptionObject}");
        TaskScheduler.UnobservedTaskException += (_, e) => log.Write(LogLevel.Error, $"Something went wrong in the background: {e.Exception}");
        string about = $"SMTx {MainWindowViewModel.ReadVersion()}, Android {BuildInfo.VERSION.Release} ({RuntimeInformation.RuntimeIdentifier}), {RuntimeInformation.FrameworkDescription}, {CultureInfo.CurrentUICulture.Name}";
        log.Open(Path.Combine(folder, "log"), about, canTellEnd: false);
        return log;
    }
}

/// <summary>The only screen. It stays when the phone is turned, but Android makes it again when everything on it gets another size. It is the one that EVE's sign-in page comes back to.</summary>
[Activity(Theme = "@style/SMTx", MainLauncher = true, Exported = true, LaunchMode = LaunchMode.SingleTask,
    ConfigurationChanges = ConfigChanges.Orientation | ConfigChanges.ScreenSize | ConfigChanges.SmallestScreenSize | ConfigChanges.ScreenLayout | ConfigChanges.UiMode
        | ConfigChanges.Keyboard | ConfigChanges.KeyboardHidden | ConfigChanges.Navigation)]
[IntentFilter([Intent.ActionView], Categories = [Intent.CategoryDefault, Intent.CategoryBrowsable], DataScheme = "eveauth-smtx", DataHost = "callback")]
public sealed class MainActivity : AvaloniaMainActivity;
