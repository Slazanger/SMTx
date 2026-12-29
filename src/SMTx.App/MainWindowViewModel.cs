using System.Diagnostics;
using System.Globalization;
using System.Reflection;
using CommunityToolkit.Mvvm.ComponentModel;
using SMTx.App.Alerts;
using SMTx.App.Characters;
using SMTx.App.Diagnostics;
using SMTx.App.Live;
using SMTx.App.Maps;
using SMTx.App.Overlay;
using SMTx.App.Panels;
using SMTx.App.Resources;
using SMTx.App.Scans;
using SMTx.App.Settings;
using SMTx.App.Shell;
using SMTx.App.Travel;
using SMTx.App.Updates;
using SMTx.Core.Maps;

namespace SMTx.App;

/// <summary>Starts the app: reads the map, then makes the shell. Makes a new shell when the language changes.</summary>
public sealed partial class MainWindowViewModel : ObservableObject, IDisposable
{
    private readonly SettingsService _settings;
    private readonly ISystemServices _services;
    private readonly Platform _platform;
    private readonly Action<Action> _onUiThread;
    private readonly INotifier? _notifier;
    private readonly Func<nint> _window;
    private readonly HttpMessageInvoker? _http;
    private readonly IOverlayHost? _overlayHost;
    private readonly CultureInfo _systemLanguage = CultureInfo.CurrentUICulture;
    private readonly Navigation _navigation = new();
    private readonly UpdateService _updates;
    private MapWorkspace? _maps;
    private LiveData? _live;
    private WorldData? _world;
    private Situation? _situation;
    private AlertService? _alerts;
    private SignInService? _signIn;
    private FleetService? _fleet;
    private CloneService? _clones;
    private TravelService? _travel;
    private ScanService? _scans;
    private OverlayService? _overlays;
    private SourceLog? _sourceLog;

    /// <param name="onUiThread">Runs something on the UI thread, soon.</param>
    /// <param name="http">The way to the internet. Null for none.</param>
    /// <param name="overlayHost">Makes the windows above the game. Null where there are none.</param>
    public MainWindowViewModel(string version, SettingsService settings, ISystemServices services, Platform platform, Action<Action> onUiThread, INotifier? notifier = null, Func<nint>? window = null, HttpMessageInvoker? http = null, IOverlayHost? overlayHost = null)
    {
        (Version, _settings, _services, _platform, _onUiThread) = (version, settings, services, platform, onUiThread);
        (_notifier, _window) = (notifier, window ?? (() => 0));
        (_http, _overlayHost) = (http, overlayHost);
        _updates = new UpdateService(platform.Updater, version, settings, TimeProvider.System, onUiThread);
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
            var (geometries, ships, implants) = await Task.Run(() => (MapWorkspace.Prepare(load(), settings, language, _platform.MapFonts), ShippedMapData.LoadShips(), ShippedMapData.LoadImplants()), cancel);
            _maps = new MapWorkspace(geometries, _settings, _navigation);
            _world = new WorldData(_maps.Data, ships, implants, _settings, TimeProvider.System, _onUiThread, _http, Version, _settings.Folder, _platform.IsWebPage);
            _live = new LiveData(_maps.Data, ships, _settings, _platform, TimeProvider.System, _onUiThread);
            _situation = new Situation(_live, _world, _settings);
            _situation.MarksChanged += () => _maps.Show(_situation.Marks);
            _maps.Show(_situation.Marks); // the bookmarks are there at once
            _live.CharactersChanged += () => _maps.Follow(_live.ActiveCharacter?.System);
            _alerts = new AlertService(_live, _world, _settings, _platform, _notifier, _navigation, system => _maps.Data.Find(system)?.Name.In(_maps.Language) ?? "", kill => World.WorldText.Ship(kill, _maps, _world), _window);
            _signIn = new SignInService(_maps.Data, _live, _world, _situation, _settings, _services, _platform.Tokens, TimeProvider.System, _onUiThread, _platform.EveClientId, callback: _platform.SignInCallback);
            _sourceLog = new SourceLog(_live, _world, _signIn, _platform.Log?.Privacy);
            _fleet = new FleetService(_maps, _live, _world, _situation, _signIn, _settings);
            _clones = new CloneService(_maps, _live, _situation, _signIn, _settings);
            _travel = new TravelService(_maps, _live, _world, _situation, _signIn, _settings, TimeProvider.System, _onUiThread);
            _scans = new ScanService(_maps.Data, _live, _world, _situation, _navigation, _services, TimeProvider.System, _onUiThread, _settings.Folder);
            _overlays = _platform.Overlays is { } overlays && _overlayHost is not null ? new OverlayService(overlays, _overlayHost, _maps, _live, _world, _situation, _travel, _navigation, _settings, _onUiThread) : null;
            Shell = MakeShell(_maps, _live, _world, _situation, _alerts, _signIn, _fleet, _travel, _scans);
            Shell.Notice = _settings.LoadProblem;
            Message = "";
            Trace.TraceInformation($"The map is ready after {watch.ElapsedMilliseconds} ms.");
            _overlays?.Restore();
            _updates.Start();

            // In case something was changed while loading.
            await _maps.ApplyAsync(Names);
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
    public void SaveViews() => _maps?.SaveViews();

    /// <summary>Closes the overlays, which open again with the next start. Call it when the main window closes, because the app runs until its last window is gone.</summary>
    public void CloseOverlays() => _overlays?.Dispose();

    public void Dispose()
    {
        _overlays?.Dispose();
        _scans?.Dispose();
        _travel?.Dispose();
        _fleet?.Dispose();
        _clones?.Dispose();
        _sourceLog?.Dispose();
        _signIn?.Dispose();
        _alerts?.Dispose();
        _situation?.Dispose();
        _live?.Dispose();
        _world?.Dispose();
        _http?.Dispose();
        _updates.Dispose(); // last, because it may install the new version as soon as the app is gone
    }

    private NameLanguage Names => AppLanguage.Choose(_settings.Current.Language, _systemLanguage).Names;

    private ShellViewModel MakeShell(MapWorkspace maps, LiveData live, WorldData world, Situation situation, AlertService alerts, SignInService signIn, FleetService fleet, TravelService travel, ScanService scans) => new(maps, live, world, situation, alerts, signIn, fleet, travel, scans, _overlays, _navigation, _settings, _services, _platform, _updates);

    private void UseLanguage() =>
        Strings.Culture = AppLanguage.Choose(_settings.Current.Language, _systemLanguage).Culture;

    private async void OnSettingsChanged(AppSettings before)
    {
        if (_maps is null || _live is null || _world is null || _situation is null || _alerts is null || _signIn is null || _fleet is null || _travel is null || _scans is null)
        {
            return;
        }

        bool languageChanged = _settings.Current.Language != before.Language;
        if (languageChanged)
        {
            UseLanguage();
        }

        await _maps.ApplyAsync(Names);
        if (languageChanged && Shell is { } old)
        {
            // The texts of a view are read once, so make all of them again.
            old.SaveLayout();
            var shell = MakeShell(_maps, _live, _world, _situation, _alerts, _signIn, _fleet, _travel, _scans);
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
            _overlays?.Renew();
        }
    }
}
