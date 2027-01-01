using System.Text.Json;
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

/// <summary>A colour scheme the player made. Colours are "#RRGGBB" by the names in <see cref="ThemeColours"/>. Missing ones keep their default.</summary>
public sealed record SavedScheme(string Id, string Name, IReadOnlyDictionary<string, string> Colours);

/// <summary>How one map panel was left. Without a scale it shows everything.</summary>
/// <param name="Region">The ID of the only region it shows. 0 for the whole map.</param>
/// <param name="Warzone">The warzone it shows instead, if it shows one.</param>
/// <param name="WarLook">What it shows on warzones. Null if the player never changed that.</param>
public sealed record SavedMap(LayoutKind Layout, float X = 0, float Y = 0, float Scale = 0, bool Follow = false, LensKind Lens = LensKind.Security, GroundKind Ground = GroundKind.None,
    int Region = 0, Warzone? Warzone = null, MapLook? WarLook = null);

/// <summary>What a map opens with whenever its workspace is picked. Without anything it is the whole map.</summary>
/// <param name="Region">The ID of the only region. 0 for none.</param>
/// <param name="WarLook">What it shows on that warzone. Null for the usual.</param>
public sealed record MapStart(int Region = 0, Warzone? Warzone = null, MapLook? WarLook = null)
{
    [JsonIgnore]
    public MapPart Part => Warzone is { } zone ? zone : Region != 0 ? new RegionId(Region) : default(MapPart);
}

/// <summary>What a map shows, under a name that the player gave it.</summary>
public sealed record SavedLens(string Name, LensKind Lens, GroundKind Ground = GroundKind.None);

/// <summary>Size of the main window when it is not maximised.</summary>
public sealed record SavedWindowSize(double Width, double Height, bool Maximised);

/// <summary>How the main window behaves on a desktop.</summary>
/// <param name="CloseToTray">Closing the window hides it. The app ends through "Quit".</param>
public sealed record DesktopSettings(bool OnTop = false, bool MinimiseToTray = false, bool CloseToTray = false);

/// <summary>Everything the player has chosen. Defaults are those of a new installation.</summary>
/// <param name="Language">A code from <see cref="SMTx.App.Resources.AppLanguage"/>, or null to follow the operating system.</param>
/// <param name="TextSize">1 is normal.</param>
/// <param name="Scheme">The ID of a built-in or saved colour scheme.</param>
/// <param name="Layout">Null for the layout the app comes with.</param>
/// <param name="Characters">By name, because that is all the logs always say.</param>
/// <param name="Workspace">The ID of the one in use. What belongs to it is in the other settings here.</param>
/// <param name="OwnWorkspace">The player's own while another is in use. Null while it is in use itself.</param>
/// <param name="ShowsOwnerKey">The key of owners is open on every map that has one.</param>
/// <param name="Workspaces">Those that the player added, and those of the app that they changed.</param>
/// <param name="WorkspaceBefore">The ID of the one that the player's own was made from by changing something.</param>
/// <param name="LeftWorkspaces">By ID: how wide the panels were, and which were in front, when the player went to another one.</param>
/// <param name="MapStarts">By the ID of the map: what the maps of the workspace in use open with. Others stay as they are.</param>
/// <param name="MapsBefore">How the maps in <see cref="MapStarts"/> were before, to go back there in workspaces that say nothing about them.</param>
/// <param name="RegionNames">The large ones behind the systems.</param>
public sealed record AppSettings(
    int Version = AppSettings.CurrentVersion,
    string? Language = null,
    float TextSize = 1,
    SystemMarkers Markers = SystemMarkers.All,
    bool TrueSecurity = true,
    bool SimpleSecurity = true,
    bool ConstellationBorders = false,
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
    IReadOnlyDictionary<string, SavedMap>? MapsBefore = null,
    bool RegionNames = true)
{
    /// <summary>Goes up when an older file needs converting.</summary>
    public const int CurrentVersion = 4;

    public const float SmallestText = 0.8f, LargestText = 2;

    /// <summary>How the app looks, also if nobody has chosen anything.</summary>
    [JsonIgnore]
    public AppearanceSettings Look => Appearance ?? new();

    [JsonIgnore]
    public MapOptions MapOptions => new(Markers, TrueSecurity, SimpleSecurity, ConstellationBorders, RegionNames);

    public SavedMap Map(string id) => Maps?.GetValueOrDefault(id) ?? new SavedMap(LayoutKind.Schematic);

    /// <summary>Settings from an older file, as this version means them.</summary>
    public AppSettings Converted() => Version >= CurrentVersion ? this : this with
    {
        Version = CurrentVersion,

        // Up to version 1 borders were on unless turned off, so a file cannot say whether anybody wanted them.
        ConstellationBorders = Version > 1 && ConstellationBorders,
        OwnWorkspace = Version <= 1 && OwnWorkspace is { } own ? own with { ConstellationBorders = false } : OwnWorkspace,

        // Up to version 2 the same went for more than three security colours.
        SimpleSecurity = Version <= 2 || SimpleSecurity,

        // Up to version 3 the app was light or dark because the map was. It still looks the same, but the two can be chosen apart now.
        Appearance = Appearance ?? new(Theme: ColourSchemes.IsLight(ColourSchemes.Current(this).Theme) ? "light-grey" : "graphite"),
        Scheme = Scheme is "dark" or "light" ? ColourSchemes.Default : Scheme,
    };

    public AppSettings WithMap(string id, SavedMap map) => this with
    {
        Maps = new Dictionary<string, SavedMap>(Maps ?? new Dictionary<string, SavedMap>()) { [id] = map },
    };
}

[JsonSourceGenerationOptions(
    PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase,
    DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    UseStringEnumConverter = true,
    WriteIndented = true)]
[JsonSerializable(typeof(AppSettings))]
internal sealed partial class SettingsJson : JsonSerializerContext;
