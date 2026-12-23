using System.Globalization;
using System.Reflection;
using CommunityToolkit.Mvvm.ComponentModel;
using SMTx.App.Maps;
using SMTx.App.Panels;
using SMTx.App.Resources;
using SMTx.App.Settings;
using SMTx.App.Shell;
using SMTx.Core.Maps;

namespace SMTx.App;

/// <summary>Starts the app: reads the map, then makes the shell. Makes a new shell when the language changes.</summary>
public sealed partial class MainWindowViewModel : ObservableObject
{
    private readonly SettingsService _settings;
    private readonly ISystemServices _services;
    private readonly Capabilities _device;
    private readonly CultureInfo _systemLanguage = CultureInfo.CurrentUICulture;
    private readonly Navigation _navigation = new();
    private MapWorkspace? _maps;

    public MainWindowViewModel(string version, SettingsService settings, ISystemServices services, Capabilities device)
    {
        (Version, _settings, _services, _device) = (version, settings, services, device);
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
            var (settings, language) = (_settings.Current, Names);
            var geometries = await Task.Run(() => MapWorkspace.Prepare(load(), settings, language), cancel);
            _maps = new MapWorkspace(geometries, _settings, _navigation);
            Shell = MakeShell(_maps);
            Shell.Notice = _settings.LoadProblem;
            Message = "";

            // In case something was changed while loading.
            await _maps.ApplyAsync(Names);
        }
        catch (Exception error) when (error is InvalidDataException or System.Text.Json.JsonException)
        {
            Message = Strings.Format(Strings.LoadFailed, error.Message);
        }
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

    private NameLanguage Names => AppLanguage.Choose(_settings.Current.Language, _systemLanguage).Names;

    private ShellViewModel MakeShell(MapWorkspace maps) => new(maps, _navigation, _settings, _services, _device);

    private void UseLanguage() =>
        Strings.Culture = AppLanguage.Choose(_settings.Current.Language, _systemLanguage).Culture;

    private async void OnSettingsChanged(AppSettings before)
    {
        if (_maps is null)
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
            var shell = MakeShell(_maps);
            shell.Notice = old.Notice;
            Shell = shell;
            old.Dispose();
        }
    }
}
