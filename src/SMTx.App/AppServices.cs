using SMTx.App.Alerts;
using SMTx.App.Characters;
using SMTx.App.Diagnostics;
using SMTx.App.Live;
using SMTx.App.Maps;
using SMTx.App.Overlay;
using SMTx.App.Scans;
using SMTx.App.Settings;
using SMTx.App.Travel;
using SMTx.App.World;
using SMTx.Core.Characters;
using SMTx.Core.Ships;
using SMTx.Eve.SignIn;
using SMTx.Map;

namespace SMTx.App;

/// <summary>The environment the services depend on. The app and the tests each supply their own, and whoever creates it owns it: <see cref="AppServices"/>
/// does not dispose of any of it.</summary>
/// <param name="OnUiThread">Runs something on the UI thread, soon.</param>
/// <param name="Window">The main window, for flashing. Null if there is none.</param>
/// <param name="Http">Internet access. Null for none.</param>
/// <param name="OverlayHost">Creates the windows above the game. Null where they are not supported.</param>
/// <param name="SignInPort">The port the browser returns to. Only tests use a different one.</param>
public sealed record AppEnvironment(
    string Version,
    SettingsService Settings,
    ISystemServices System,
    Platform Platform,
    TimeProvider Time,
    Action<Action> OnUiThread,
    INotifier? Notifier = null,
    Func<nint>? Window = null,
    HttpMessageInvoker? Http = null,
    IOverlayHost? OverlayHost = null,
    int SignInPort = SsoClient.DefaultPort);

/// <summary>
/// Creates, connects and disposes of every service that outlives the shell. This is the only place that does so, for both the app and its tests. It is only
/// for putting the app
/// together: services and view models still ask for what they need in their own constructors.
/// </summary>
public sealed class AppServices : IDisposable
{
    private readonly CloneService _clones;
    private readonly SourceLog _sourceLog;

    public AppServices(AppEnvironment around, Navigation navigation, MapGeometrySet geometries, ShipData ships, ImplantData implants)
    {
        var (settings, platform, time, onUiThread) = (around.Settings, around.Platform, around.Time, around.OnUiThread);
        (Settings, System, Platform, Navigation) = (settings, around.System, platform, navigation);
        Maps = new MapWorkspace(geometries, settings, navigation);
        World = new WorldData(Maps.Data, ships, implants, settings, time, onUiThread, around.Http, around.Version, settings.Folder, platform.IsWebPage);
        Live = new LiveData(Maps.Data, ships, settings, platform, time, onUiThread);
        Situation = new LiveSituation(Live, World, settings);
        Situation.MarksChanged += () => Maps.Show(Situation.Marks);
        Maps.Show(Situation.Marks); // show the bookmarks immediately
        Live.CharactersChanged += () => Maps.Follow(Live.ActiveCharacter?.System);
        Alerts = new AlertService(
            Live, World, settings, platform, around.Notifier, navigation, system => Maps.Data.Find(system)?.Name.In(Maps.Language) ?? "", kill => WorldText.Ship(kill, Maps, World), around.Window ?? (() => 0));
        SignIn = new SignInService(Maps.Data, Live, World, Situation, settings, System, platform.Tokens, time, onUiThread, platform.EveClientId, around.SignInPort, platform.SignInCallback);
        _sourceLog = new SourceLog(Live, World, SignIn, platform.Log?.Privacy);
        Fleet = new FleetService(Maps, Live, World, Situation, SignIn, settings);
        _clones = new CloneService(Maps, Live, Situation, SignIn, settings);
        Travel = new TravelService(Maps, Live, World, Situation, SignIn, settings, time, onUiThread);
        Scans = new ScanService(Maps.Data, Live, World, navigation, System, settings.Folder);
        Overlays = platform.Overlays is { } overlays && around.OverlayHost is { } host ? new OverlayService(overlays, host, Maps, Live, World, Situation, Travel, navigation, settings, onUiThread) : null;
    }

    public SettingsService Settings { get; }

    /// <summary>What the app needs from the operating system.</summary>
    public ISystemServices System { get; }

    public Platform Platform { get; }

    public Navigation Navigation { get; }

    public MapWorkspace Maps { get; }

    public WorldData World { get; }

    public LiveData Live { get; }

    public LiveSituation Situation { get; }

    public AlertService Alerts { get; }

    public SignInService SignIn { get; }

    public FleetService Fleet { get; }

    public TravelService Travel { get; }

    public ScanService Scans { get; }

    /// <summary>Null where windows above the game are not supported.</summary>
    public OverlayService? Overlays { get; }

    /// <summary>Disposes in reverse order of creation, because each service uses the ones before it.</summary>
    public void Dispose()
    {
        Overlays?.Dispose();
        Travel.Dispose();
        _clones.Dispose();
        Fleet.Dispose();
        _sourceLog.Dispose();
        SignIn.Dispose();
        Alerts.Dispose();
        Situation.Dispose();
        Live.Dispose();
        World.Dispose();
    }
}
