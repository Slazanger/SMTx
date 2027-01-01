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

/// <summary>Starts the app. It lives as long as its process, whereas Android can discard the activity and create another one.</summary>
[Application]
public sealed class App(nint handle, JniHandleOwnership ownership) : AvaloniaAndroidApplication<SmtxApplication>(handle, ownership)
{
    protected override AppBuilder CreateAppBuilder()
    {
        string folder = FilesDir!.AbsolutePath;
        var log = StartLog(folder);
        var platform = new Platform(Sounds: new AndroidSoundPlayer(), Speaker: new AndroidSpeaker(this), Tokens: new AndroidTokenStore(Path.Combine(NoBackupFilesDir!.AbsolutePath, "sign-ins")),
            EveClientId: EveClientId, Log: log, IsCompanion: true, SignInCallback: new AppCallback(AppCallback.DefaultAddress));
        return AppBuilder.Configure(() => new SmtxApplication(folder, platform)).UseAndroid().LogToTrace();
    }

    /// <summary>Compiled in by the project file, if whoever built the app had one. Never write it to a log.</summary>
    private static string? EveClientId => typeof(App).Assembly.GetCustomAttributes<AssemblyMetadataAttribute>().FirstOrDefault(data => data.Key == "EveClientId")?.Value;

    /// <summary>Logs everything written with Trace, as well as errors that end the app or go unnoticed in the background.</summary>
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

/// <summary>The only screen. It survives rotating the phone, but Android recreates it when everything on it changes size. EVE's sign-in page returns to this
/// activity.</summary>
[Activity(Theme = "@style/SMTx", MainLauncher = true, Exported = true, LaunchMode = LaunchMode.SingleTask,
    ConfigurationChanges = ConfigChanges.Orientation | ConfigChanges.ScreenSize | ConfigChanges.SmallestScreenSize | ConfigChanges.ScreenLayout | ConfigChanges.UiMode
        | ConfigChanges.Keyboard | ConfigChanges.KeyboardHidden | ConfigChanges.Navigation)]
[IntentFilter([Intent.ActionView], Categories = [Intent.CategoryDefault, Intent.CategoryBrowsable], DataScheme = "eveauth-smtx", DataHost = "callback")]
public sealed class MainActivity : AvaloniaMainActivity;
