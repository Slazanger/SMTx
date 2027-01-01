using System.Globalization;
using Avalonia;
using Avalonia.Headless;
using Avalonia.Threading;
using SMTx.App.Alerts;
using SMTx.App.Characters;
using SMTx.App.Live;
using SMTx.App.Maps;
using SMTx.App.Overlay;
using SMTx.App.Panels;
using SMTx.App.Resources;
using SMTx.App.Scans;
using SMTx.App.Settings;
using SMTx.App.Shell;
using SMTx.App.Tests;
using SMTx.App.Tests.Overlay;
using SMTx.App.Travel;
using SMTx.App.Updates;
using SMTx.Core.Maps;
using SMTx.Core.Ships;
using SMTx.Map;
using SMTx.Tests.Shared;

[assembly: AvaloniaTestApplication(typeof(TestAppBuilder))]
[assembly: CollectionBehavior(DisableTestParallelization = true)] // the display language is shared

namespace SMTx.App.Tests;

public static class TestAppBuilder
{
    public static AppBuilder BuildAvaloniaApp() =>
        AppBuilder.Configure<SmtxApplication>().UseHeadless(new AvaloniaHeadlessPlatformOptions());
}

/// <summary>
/// Runs the work of the app's timers and downloads on the UI thread of a single test, and shuts the app down with that test. Otherwise its timers would keep
/// running in later tests, when their own UI thread is gone, and that would end the whole test run.
/// </summary>
internal sealed class TestUi : IDisposable
{
    private readonly Lock _lock = new();
    private readonly List<(Dispatcher Thread, MainWindowViewModel Main)> _open = [];
    private bool _ended;

    /// <summary>Call this in a test, not while its class is being constructed.</summary>
    /// <param name="make">Receives a function that runs an action on the UI thread.</param>
    public MainWindowViewModel Start(Func<Action<Action>, MainWindowViewModel> make)
    {
        var thread = Dispatcher.UIThread;
        var main = make(run => Run(thread, run));
        _open.Add((thread, main));
        return main;
    }

    public void Dispose()
    {
        lock (_lock)
        {
            _ended = true;
        }

        _open.ForEach(open => open.Main.Dispose());
    }

    private void Run(Dispatcher thread, Action run)
    {
        if (thread.CheckAccess())
        {
            run();
            return;
        }

        lock (_lock)
        {
            if (!_ended)
            {
                thread.Post(run);
            }
        }
    }
}

/// <summary>Remembers what was copied and opened.</summary>
internal sealed class FakeServices : ISystemServices
{
    public string? Copied { get; private set; }

    public Uri? Opened { get; private set; }

    public bool CanOpen { get; set; } = true;

    public bool CanCopy { get; set; } = true;

    public Task<bool> CopyAsync(string text)
    {
        Copied = text;
        return Task.FromResult(CanCopy);
    }

    /// <summary>The text the player copied in the game.</summary>
    public string? Clipboard { get; set; }

    public Task<string?> ReadClipboardAsync() => Task.FromResult(Clipboard);

    /// <summary>The folder the player chooses.</summary>
    public string? Folder { get; set; }

    public Task<string?> PickFolderAsync(string title, string? start) => Task.FromResult(Folder);

    /// <summary>The contents of the file the player chooses, or of the file that was saved.</summary>
    public string? File { get; set; }

    public Task<string?> OpenFileAsync(string title, int most) => Task.FromResult(File);

    public Task<bool> SaveFileAsync(string title, string name, string text)
    {
        File = text;
        return Task.FromResult(true);
    }

    public string? OpenedFolder { get; private set; }

    public Task<bool> OpenFolderAsync(string folder)
    {
        OpenedFolder = folder;
        return Task.FromResult(CanOpen);
    }

    public Task<bool> OpenAsync(Uri page)
    {
        Opened = page;
        return Task.FromResult(CanOpen);
    }
}

/// <summary>The app without a window, on the real map.</summary>
internal sealed class TestApp
{
    /// <summary>Not the usual port, because the tests of SMTx.Eve use that at the same time.</summary>
    public const int CallbackPort = 8764;

    private static readonly MapGeometrySet Geometries = MapWorkspace.Prepare(ShippedMapData.Load(), new AppSettings(), NameLanguage.English);

    private static readonly ShipData Ships = ShippedMapData.LoadShips();

    private static readonly SMTx.Core.Characters.ImplantData Implants = ShippedMapData.LoadImplants();

    public TestApp(AppSettings? settings = null, Platform? platform = null, INotifier? notifier = null, FakeWeb? web = null, ITokenStore? tokens = null, string? folder = null)
    {
        Strings.Culture = CultureInfo.GetCultureInfo("en");
        Settings = new SettingsService(folder, Time);
        if (settings is not null)
        {
            Settings.Change(_ => settings);
        }

        var around = new AppEnvironment(
            "1.2.3", Settings, Services, (platform ?? Platform.Nothing) with { Tokens = tokens ?? platform?.Tokens }, Time, run => run(), notifier, () => 1, web is null ? null : new HttpMessageInvoker(web), OverlayHost, CallbackPort);
        App = new AppServices(around, Navigation, Geometries, Ships, Implants);
        Updates = new UpdateService(around.Platform.Updater, around.Version, Settings, Time, run => run());
        Shell = new ShellViewModel(App, Updates);
    }

    public static SystemId Jita { get; } = new(30000142);

    /// <summary>Put together in the same way as in the real app.</summary>
    public AppServices App { get; }

    public SettingsService Settings { get; }

    public Navigation Navigation { get; } = new();

    public FakeServices Services { get; } = new();

    public ManualTime Time { get; } = new();

    public LiveData Live => App.Live;

    public WorldData World => App.World;

    public LiveSituation Situation => App.Situation;

    public AlertService Alerts => App.Alerts;

    public SignInService SignIn => App.SignIn;

    public FleetService Fleet => App.Fleet;

    public TravelService Travel => App.Travel;

    public ScanService Scans => App.Scans;

    public UpdateService Updates { get; }

    public FakeOverlayHost OverlayHost { get; } = new();

    /// <summary>Null unless the platform supports overlays.</summary>
    public OverlayService? Overlays => App.Overlays;

    public MapWorkspace Maps => App.Maps;

    public ShellViewModel Shell { get; }

    /// <summary>Every character with a page in the Characters window.</summary>
    public IReadOnlyList<CharacterItem> Characters => [.. Shell.Characters.Characters];

    public T Panel<T>(string id)
        where T : PanelViewModel => (T)Shell.Panels.Find(id)!.Content;

    /// <summary>A single tab of the options.</summary>
    public T Options<T>(string id)
        where T : PanelViewModel => (T)Shell.Options.Find(id)!;
}
