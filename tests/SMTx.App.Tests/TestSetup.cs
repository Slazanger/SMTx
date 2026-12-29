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
[assembly: CollectionBehavior(DisableTestParallelization = true)] // the language of the texts is shared

namespace SMTx.App.Tests;

public static class TestAppBuilder
{
    public static AppBuilder BuildAvaloniaApp() =>
        AppBuilder.Configure<SmtxApplication>().UseHeadless(new AvaloniaHeadlessPlatformOptions());
}

/// <summary>
/// Runs what the app's timers and downloads bring on the UI thread of one test, and ends the app with the test. Otherwise its timers go on in later tests, when their own UI
/// thread is gone, and that ends the whole run.
/// </summary>
internal sealed class TestUi : IDisposable
{
    private readonly Lock _lock = new();
    private readonly List<(Dispatcher Thread, MainWindowViewModel Main)> _open = [];
    private bool _ended;

    /// <summary>To be called in a test, not while its class is made.</summary>
    /// <param name="make">Gets what runs something on the UI thread.</param>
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

    /// <summary>What the player copied in the game.</summary>
    public string? Clipboard { get; set; }

    public Task<string?> ReadClipboardAsync() => Task.FromResult(Clipboard);

    /// <summary>What the player chooses.</summary>
    public string? Folder { get; set; }

    public Task<string?> PickFolderAsync(string title, string? start) => Task.FromResult(Folder);

    /// <summary>What is in the file that the player chooses, or what was saved to one.</summary>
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
    /// <summary>Not the usual one, because the tests of SMTx.Eve use that at the same time.</summary>
    public const int CallbackPort = 8764;

    private static readonly MapGeometrySet Geometries = MapWorkspace.Prepare(ShippedMapData.Load(), new AppSettings(), NameLanguage.English);

    private static readonly ShipData Ships = ShippedMapData.LoadShips();

    private static readonly SMTx.Core.Characters.ImplantData Implants = ShippedMapData.LoadImplants();

    public TestApp(AppSettings? settings = null, Platform? platform = null, INotifier? notifier = null, FakeWeb? web = null, ITokenStore? tokens = null, string? folder = null)
    {
        Strings.Culture = CultureInfo.GetCultureInfo("en");
        if (settings is not null)
        {
            Settings.Change(_ => settings);
        }

        Maps = new MapWorkspace(Geometries, Settings, Navigation);
        World = new WorldData(Maps.Data, Ships, Implants, Settings, Time, run => run(), web is null ? null : new HttpMessageInvoker(web), "1.2.3", folder);
        Live = new LiveData(Maps.Data, Ships, Settings, platform ?? Platform.Nothing, Time, run => run());
        Situation = new Situation(Live, World, Settings);
        Situation.MarksChanged += () => Maps.Show(Situation.Marks);
        Maps.Show(Situation.Marks);
        Live.CharactersChanged += () => Maps.Follow(Live.ActiveCharacter?.System);
        Alerts = new AlertService(Live, World, Settings, platform ?? Platform.Nothing, notifier, Navigation, system => Maps.Data[system].Name.English, kill => App.World.WorldText.Ship(kill, Maps, World), () => 1);
        SignIn = new SignInService(Maps.Data, Live, World, Situation, Settings, Services, tokens, Time, run => run(), platform?.EveClientId, CallbackPort);
        Fleet = new FleetService(Maps, Live, World, Situation, SignIn, Settings);
        _ = new CloneService(Maps, Live, Situation, SignIn, Settings);
        Travel = new TravelService(Maps, Live, World, Situation, SignIn, Settings, Time, run => run());
        Overlays = platform?.Overlays is { } overlays ? new OverlayService(overlays, OverlayHost, Maps, Live, World, Situation, Travel, Navigation, Settings, run => run()) : null;
        Scans = new ScanService(Maps.Data, Live, World, Situation, Navigation, Services, Time, run => run(), folder);
        Updates = new UpdateService(platform?.Updater, "1.2.3", Settings, Time, run => run());
        Shell = new ShellViewModel(Maps, Live, World, Situation, Alerts, SignIn, Fleet, Travel, Scans, Overlays, Navigation, Settings, Services, platform ?? Platform.Nothing, Updates);
    }

    public static SystemId Jita { get; } = new(30000142);

    public SettingsService Settings { get; } = new(null, TimeProvider.System);

    public Navigation Navigation { get; } = new();

    public FakeServices Services { get; } = new();

    public ManualTime Time { get; } = new();

    public LiveData Live { get; }

    public WorldData World { get; }

    public Situation Situation { get; }

    public AlertService Alerts { get; }

    public SignInService SignIn { get; }

    public FleetService Fleet { get; }

    public TravelService Travel { get; }

    public ScanService Scans { get; }

    public UpdateService Updates { get; }

    public FakeOverlayHost OverlayHost { get; } = new();

    /// <summary>Null unless the platform has them.</summary>
    public OverlayService? Overlays { get; }

    public MapWorkspace Maps { get; }

    public ShellViewModel Shell { get; }

    /// <summary>Everybody who has a page in the window of the characters.</summary>
    public IReadOnlyList<CharacterItem> Characters => [.. Shell.Characters.Characters];

    public T Panel<T>(string id)
        where T : PanelViewModel => (T)Shell.Panels.Find(id)!.Content;

    /// <summary>One tab of the options.</summary>
    public T Options<T>(string id)
        where T : PanelViewModel => (T)Shell.Options.Find(id)!;
}
