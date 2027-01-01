using System.Text.Json.Serialization;
using SMTx.App.Alerts;
using SMTx.App.Characters;
using SMTx.App.Details;
using SMTx.App.GameLog;
using SMTx.App.Live;
using SMTx.App.Overlay;
using SMTx.App.Panels;
using SMTx.App.Regions;
using SMTx.App.Scans;
using SMTx.App.Travel;
using SMTx.App.Updates;
using SMTx.App.Workspaces;
using SMTx.App.World;
using SMTx.Core.Maps;
using SMTx.Map;

namespace SMTx.App.Settings;

/// <summary>A colour scheme made by the player. Colours are "#RRGGBB", keyed by the names in <see cref="ThemeColours"/>. Missing ones keep their default.</summary>
public sealed record SavedScheme(string Id, string Name, IReadOnlyDictionary<string, string> Colours);

/// <summary>The saved state of one map panel. Without a scale it shows everything.</summary>
/// <param name="Region">The ID of the region on a region map. 0 for the whole map.</param>
/// <param name="Warzone">The warzone shown instead, if there is one.</param>
/// <param name="WarLook">What it shows on warzones. Null if the player never changed that.</param>
public sealed record SavedMap(LayoutKind Layout, float X = 0, float Y = 0, float Scale = 0, bool Follow = false, LensKind Lens = LensKind.Security, GroundKind Ground = GroundKind.None,
    int Region = 0, Warzone? Warzone = null, MapLook? WarLook = null);

/// <summary>What a map opens with whenever its workspace is chosen. If nothing is set, it opens with the whole map.</summary>
/// <param name="Region">The ID of the region on a region map. 0 for none.</param>
/// <param name="WarLook">What it shows on that warzone. Null for the default.</param>
public sealed record MapStart(int Region = 0, Warzone? Warzone = null, MapLook? WarLook = null)
{
    [JsonIgnore]
    public MapPart Part => Warzone is { } zone ? zone : Region != 0 ? new RegionId(Region) : default(MapPart);
}

/// <summary>What a map shows, saved under a name given by the player.</summary>
public sealed record SavedLens(string Name, LensKind Lens, GroundKind Ground = GroundKind.None);

/// <summary>The size of the main window when it is not maximised.</summary>
public sealed record SavedWindowSize(double Width, double Height, bool Maximised);

/// <summary>How the main window behaves on a desktop.</summary>
/// <param name="CloseToTray">Closing the window hides it. The app is closed with "Quit".</param>
public sealed record DesktopSettings(bool OnTop = false, bool MinimiseToTray = false, bool CloseToTray = false);

/// <summary>Everything the player has chosen. The defaults are those of a new installation. Groups of settings can be left out, but are never null.</summary>
/// <param name="Language">A code from <see cref="SMTx.App.Resources.AppLanguage"/>, or null to follow the operating system.</param>
/// <param name="TextSize">1 is normal.</param>
/// <param name="Scheme">The ID of a built-in or saved colour scheme.</param>
/// <param name="Layout">Null for the app's default layout.</param>
/// <param name="Characters">By name, because that is the only thing the logs always contain.</param>
/// <param name="Workspace">The ID of the workspace in use. Its contents are in the other settings here.</param>
/// <param name="OwnWorkspace">The player's own workspace while another is in use. Null while it is in use itself.</param>
/// <param name="ShowsOwnerKey">The owner key is open on every map that has one.</param>
/// <param name="Workspaces">Workspaces added by the player, and built-in ones that the player changed.</param>
/// <param name="WorkspaceBefore">The ID of the workspace that the player changed to create their own.</param>
/// <param name="LeftWorkspaces">By ID: the panel widths, and which panels were in front, when the player switched to another workspace.</param>
/// <param name="MapStarts">By map ID: what the maps of the workspace in use open with. Other maps stay as they are.</param>
/// <param name="MapsBefore">The earlier state of the maps in <see cref="MapStarts"/>, to restore in workspaces that do not specify them.</param>
public sealed record AppSettings(
    int Version = AppSettings.CurrentVersion,
    string? Language = null,
    float TextSize = 1,
    bool TrueSecurity = true,
    bool SimpleSecurity = true,
    MapLayers? Layers = null,
    string Scheme = ColourSchemes.Default,
    IReadOnlyList<SavedScheme>? Schemes = null,
    IReadOnlyDictionary<string, SavedMap>? Maps = null,
    SavedLayout? Layout = null,
    SavedWindowSize? Window = null,
    LogSettings? Logs = null,
    LiveMapSettings? Live = null,
    IReadOnlyDictionary<string, CharacterSettings>? Characters = null,
    AlertSettings? Alerts = null,
    FeedSettings? Feed = null,
    WorldSettings? World = null,
    SignInSettings? SignIn = null,
    IReadOnlyList<Bookmark>? Bookmarks = null,
    TravelSettings? Travel = null,
    OverlaySettings? Overlay = null,
    DesktopSettings? Desktop = null,
    FleetSettings? Fleet = null,
    IReadOnlyList<SavedLens>? Lenses = null,
    UpdateSettings? Updates = null,
    string Workspace = WorkspaceIds.Custom,
    SavedWorkspace? OwnWorkspace = null,
    IReadOnlyList<StoredWorkspace>? Workspaces = null,
    SovereigntySettings? Sovereignty = null,
    ConflictSettings? Conflicts = null,
    DetailsSettings? Details = null,
    RegionsSettings? Regions = null,
    CharacterWindowSettings? CharacterWindow = null,
    GameLogSettings? GameLog = null,
    bool ShowsOwnerKey = true,
    string? WorkspaceBefore = null,
    IReadOnlyDictionary<string, LeftWorkspace>? LeftWorkspaces = null,
    AppearanceSettings? Appearance = null,
    IReadOnlyDictionary<string, MapStart>? MapStarts = null,
    IReadOnlyDictionary<string, SavedMap>? MapsBefore = null)
{
    /// <summary>Increased when older files need converting.</summary>
    public const int CurrentVersion = 5;

    public const float SmallestText = 0.8f, LargestText = 2;

    // Code that reads a group never has to check whether the player has changed anything in it.
    public MapLayers Layers { get; init; } = Layers ?? new();

    public LogSettings Logs { get; init; } = Logs ?? new();

    public LiveMapSettings Live { get; init; } = Live ?? new();

    public AlertSettings Alerts { get; init; } = Alerts ?? new();

    public FeedSettings Feed { get; init; } = Feed ?? new();

    public WorldSettings World { get; init; } = World ?? new();

    public SignInSettings SignIn { get; init; } = SignIn ?? new();

    public TravelSettings Travel { get; init; } = Travel ?? new();

    public OverlaySettings Overlay { get; init; } = Overlay ?? new();

    public DesktopSettings Desktop { get; init; } = Desktop ?? new();

    public FleetSettings Fleet { get; init; } = Fleet ?? new();

    public UpdateSettings Updates { get; init; } = Updates ?? new();

    public SovereigntySettings Sovereignty { get; init; } = Sovereignty ?? new();

    public ConflictSettings Conflicts { get; init; } = Conflicts ?? new();

    public DetailsSettings Details { get; init; } = Details ?? new();

    public RegionsSettings Regions { get; init; } = Regions ?? new();

    public CharacterWindowSettings CharacterWindow { get; init; } = CharacterWindow ?? new();

    public GameLogSettings GameLog { get; init; } = GameLog ?? new();

    /// <summary>How the app looks, even if nothing has been chosen.</summary>
    [JsonIgnore]
    public AppearanceSettings Look => Appearance ?? new();

    [JsonIgnore]
    public MapOptions MapOptions => new(Layers.Markers, TrueSecurity, SimpleSecurity, Layers.ConstellationBorders, Layers.RegionNames);

    public SavedMap Map(string id) => Maps?.GetValueOrDefault(id) ?? new SavedMap(LayoutKind.Schematic);

    /// <summary>Settings from an older file, converted to their meaning in this version. Anything that was stored elsewhere in the file has already been moved.</summary>
    public AppSettings Converted() => Version >= CurrentVersion ? this : this with
    {
        Version = CurrentVersion,

        // Up to version 1, borders were on unless turned off, so a file cannot show whether the player wanted them.
        Layers = Version <= 1 ? Layers with { ConstellationBorders = false } : Layers,
        OwnWorkspace = Version <= 1 && OwnWorkspace is { } own ? own with { Layers = own.Layers with { ConstellationBorders = false } } : OwnWorkspace,

        // Up to version 2, the same was true of showing more than three security colours.
        SimpleSecurity = Version <= 2 || SimpleSecurity,

        // Up to version 3, the app was light or dark because the map was. It still looks the same, but the two can now be chosen separately.
        Appearance = Version <= 3 ? Appearance ?? new(Theme: ColourSchemes.IsLight(ColourSchemes.Current(this).Theme) ? "light-grey" : "graphite") : Appearance,
        Scheme = Version <= 3 && Scheme is ("dark" or "light") ? ColourSchemes.Default : Scheme,
    };

    public AppSettings WithMap(string id, SavedMap map) => this with
    {
        Maps = new Dictionary<string, SavedMap>(Maps ?? new Dictionary<string, SavedMap>()) { [id] = map },
    };
}
