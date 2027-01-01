using System.Diagnostics;
using System.Globalization;
using System.Reflection;
using System.Runtime.InteropServices;
using Avalonia;
using Avalonia.Browser;
using SMTx.App;
using SMTx.App.Diagnostics;
using SMTx.App.Resources;
using SMTx.App.Settings;
using SMTx.Browser;
using SMTx.Eve.SignIn;

const string Folder = "/smtx";

var log = new AppLog(TimeProvider.System, new LogPrivacy(null));
Trace.Listeners.Add(log);
Trace.Listeners.Add(new ConsoleTraceListener());
AppDomain.CurrentDomain.UnhandledException += (_, e) => log.Write(LogLevel.Error, $"The app crashed: {e.ExceptionObject}");
TaskScheduler.UnobservedTaskException += (_, e) => log.Write(LogLevel.Error, $"Something went wrong in the background: {e.Exception}");

await Page.LoadAsync();
bool isOnly = await Page.ClaimSingleInstanceAsync();
var files = new BrowserFiles(Folder);
string? chosen = null;
if (isOnly)
{
    await files.RestoreAsync();
    log.Open(Path.Combine(Folder, "log"), $"SMTx {MainWindowViewModel.ReadVersion()}, browser, {RuntimeInformation.FrameworkDescription}, {CultureInfo.CurrentUICulture.Name}", canTellEnd: false);
    using var settings = new SettingsService(Folder, TimeProvider.System);
    chosen = settings.Current.Language;
}

var fonts = await BrowserFonts.LoadAsync(AppLanguage.Choose(chosen, CultureInfo.CurrentUICulture), new Uri(Page.CallbackAddress()));

await AppBuilder.Configure(() => isOnly ? new SmtxApplication(Folder, MakePlatform()) : new SmtxApplication(null, Platform.Nothing, () => Strings.OtherTab))
    .WithInterFont().With(fonts.Options).ConfigureFonts(fonts.AddTo).LogToTrace().StartBrowserAppAsync("out");

// Only called once Avalonia is running, because the fonts are among its files.
Platform MakePlatform()
{
    var callback = new AppCallback(Page.CallbackAddress());
    Page.ListenForSignIn(address => callback.Arrive(new Uri(address)) ? Strings.SignInPageDone : Strings.SignInPageFailed);
    string? client = Assembly.GetExecutingAssembly().GetCustomAttributes<AssemblyMetadataAttribute>().FirstOrDefault(data => data.Key == "EveClientId")?.Value; // never write it to a log
    return new Platform(Sounds: new BrowserSoundPlayer(), Speaker: new BrowserSpeaker(), Tokens: Page.CanKeepSecrets() ? new BrowserTokenStore() : null, EveClientId: client, Log: log, IsCompanion: true, IsWebPage: true,
        SignInCallback: callback, MapFonts: fonts.ForMap(), Http: () => new HttpMessageInvoker(new BrowserHttp()), KeepFiles: files.Keep, Restart: files.Restart);
}
