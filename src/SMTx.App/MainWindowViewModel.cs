using System.Diagnostics;
using System.Globalization;
using System.Reflection;
using CommunityToolkit.Mvvm.ComponentModel;
using SMTx.App.Alerts;
using SMTx.App.Maps;
using SMTx.App.Overlay;
using SMTx.App.Resources;
using SMTx.App.Settings;
using SMTx.App.Shell;
using SMTx.App.Updates;
using SMTx.Core.Maps;

namespace SMTx.App;

/// <summary>Starts the app: reads the map, then makes the shell. Makes a new shell when the language changes.</summary>
public sealed partial class MainWindowViewModel : ObservableObject, IDisposable
{
    private readonly AppSurroundings _around;
    private readonly SettingsService _settings;
    private readonly CultureInfo _systemLanguage = CultureInfo.CurrentUICulture;
    private readonly Navigation _navigation = new();
    private readonly UpdateService _updates;
    private AppServices? _app;

    /// <param name="onUiThread">Runs something on the UI thread, soon.</param>
    /// <param name="http">The way to the internet. Null for none.</param>
    /// <param name="overlayHost">Makes the windows above the game. Null where there are none.</param>
    public MainWindowViewModel(string version, SettingsService settings, ISystemServices services, Platform platform, Action<Action> onUiThread, INotifier? notifier = null, Func<nint>? window = null, HttpMessageInvoker? http = null, IOverlayHost? overlayHost = null)
    {
        (Version, _settings) = (version, settings);
        _around = new(version, settings, services, platform, TimeProvider.System, onUiThread, notifier, window, http, overlayHost);
        _updates = new UpdateService(platform.Updater, version, settings, _around.Time, onUiThread);
        UseLanguage();
        Message = Strings.Loading;
        settings.Changed += OnSettingsChanged;
    }

    /// <summary>Null until the map has been loaded.</summary>
    [ObservableProperty]
    public partial ShellViewModel? Shell { get; private set; }

    /// <summary>What to say while there is no map.</summary>
    [ObservableProperty]
    public partial string Message { get; private set; }

    public string Version { get; }

    public string Title => $"{Strings.AppName} {Version}";

    /// <summary>The app's version without the commit, which the SDK appends as "+&lt;commit&gt;" and is too long to show.</summary>
    public static string ReadVersion() =>
        (typeof(MainWindowViewModel).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion ?? "").Split('+')[0];

    /// <summary>Reads the map and places every name, away from the UI thread.</summary>
    public async Task LoadAsync(Func<MapData> load, CancellationToken cancel)
    {
        try
        {
            var watch = Stopwatch.StartNew();
            var (settings, language) = (_settings.Current, Names);
            var (geometries, ships, implants) = await Task.Run(() => (MapWorkspace.Prepare(load(), settings, language, _around.Platform.MapFonts), ShippedMapData.LoadShips(), ShippedMapData.LoadImplants()), cancel);
            var app = _app = new AppServices(_around, _navigation, geometries, ships, implants);
            Shell = new ShellViewModel(app, _updates);
            Shell.Notice = _settings.LoadProblem;
            Message = "";
            Trace.TraceInformation($"The map is ready after {watch.ElapsedMilliseconds} ms.");
            app.Overlays?.Restore();
            _updates.Start();

            // In case something was changed while loading.
            await app.Maps.ApplyAsync(Names);
        }
        catch (Exception error) when (error is InvalidDataException or System.Text.Json.JsonException)
        {
            Trace.TraceError($"The map cannot be loaded: {error}");
            Message = Strings.Format(Strings.LoadFailed, error.Message);
        }
    }

    /// <summary>The new version waits for the app to end.</summary>
    public event Action? QuitRequested
    {
        add => _updates.QuitRequested += value;
        remove => _updates.QuitRequested -= value;
    }

    public void Notify(string text)
    {
        if (Shell is { } shell)
        {
            shell.Notice = text;
        }
    }

    /// <summary>Remembers what every map shows. Call it before the app closes.</summary>
    public void SaveViews() => _app?.Maps.SaveViews();

    /// <summary>Closes the overlays, which open again with the next start. Call it when the main window closes, because the app runs until its last window is gone.</summary>
    public void CloseOverlays() => _app?.Overlays?.Dispose();

    public void Dispose()
    {
        _app?.Dispose();
        _around.Http?.Dispose();
        _updates.Dispose(); // last, because it may install the new version as soon as the app is gone
    }

    private NameLanguage Names => AppLanguage.Choose(_settings.Current.Language, _systemLanguage).Names;

    private void UseLanguage() =>
        Strings.Culture = AppLanguage.Choose(_settings.Current.Language, _systemLanguage).Culture;

    private async void OnSettingsChanged(AppSettings before)
    {
        if (_app is not { } app)
        {
            return;
        }

        bool languageChanged = _settings.Current.Language != before.Language;
        if (languageChanged)
        {
            UseLanguage();
        }

        await app.Maps.ApplyAsync(Names);
        if (languageChanged && Shell is { } old)
        {
            // The texts of a view are read once, so make all of them again.
            old.SaveLayout();
            var shell = new ShellViewModel(app, _updates);
            shell.Notice = old.Notice;
            if (old.Options.IsOpen)
            {
                shell.Options.Open(old.Options.Selected.Id);
            }

            if (old.Characters.IsOpen)
            {
                shell.Characters.Open(old.Characters.SelectedId);
            }

            Shell = shell;
            old.Dispose();
            app.Overlays?.Renew();
        }
    }
}
