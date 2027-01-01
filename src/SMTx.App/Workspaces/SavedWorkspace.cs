using SMTx.App.Characters;
using SMTx.App.Live;
using SMTx.App.Panels;
using SMTx.App.Settings;
using SMTx.App.Travel;
using SMTx.App.World;
using SMTx.Map;

namespace SMTx.App.Workspaces;

/// <summary>The IDs of the workspaces that everybody has. Saved, so never change one. Those that the player added have other IDs.</summary>
public static class WorkspaceIds
{
    /// <summary>What is on the screen without being saved as anything else. What somebody had before there were workspaces is this one.</summary>
    public const string Custom = "Custom";

    public const string Explore = "Explore", Hunt = "Hunt", Intel = "Intel", Travel = "Travel", FactionWarfare = "FactionWarfare";

    /// <summary>The one called "Strategic". It was "Sovereignty" at first, and files still say so.</summary>
    public const string Strategic = "Sovereignty";

    /// <summary>Those that come with the app.</summary>
    public static IReadOnlyList<string> Presets { get; } = [Explore, Hunt, Intel, Travel, Strategic, FactionWarfare];
}

/// <summary>A workspace that the player added, or how they changed one that comes with the app.</summary>
/// <param name="Name">Null for one that comes with the app: its name depends on the language.</param>
public sealed record StoredWorkspace(string Id, SavedWorkspace Content, string? Name = null);

/// <summary>How the panels of a workspace were when the player left it.</summary>
/// <param name="Of">The arrangement that the workspace had then. If it has another one now, this no longer fits.</param>
public sealed record LeftWorkspace(string Of, SavedLayout Layout);

/// <summary>
/// Everything that belongs to a workspace: which panels are open, what the maps are about and which layers they show. All else is the same in each of them,
/// above all where the maps look, so that another workspace never loses the player's place (decision 0017), unless the player chose what a map opens with.
/// </summary>
/// <param name="Layout">Null for the layout the app comes with.</param>
/// <param name="Looks">By the ID of the map panel. A map that is not in it stays as it is.</param>
/// <param name="Starts">By the ID of the map panel: what it opens with. A map that is not in it stays where the player left it.</param>
/// <param name="Range">Mark what the ship of the active character reaches.</param>
/// <param name="RegionNames">The large ones behind the systems.</param>
public sealed record SavedWorkspace(
    SavedLayout? Layout = null,
    IReadOnlyDictionary<string, MapLook>? Looks = null,
    SystemMarkers Markers = SystemMarkers.All,
    bool ConstellationBorders = false,
    bool CharacterNames = true,
    bool OfflineCharacters = true,
    bool Fleet = true,
    bool Bridges = true,
    bool Holes = true,
    bool Beacons = true,
    bool Range = false,
    bool Homes = false,
    bool Clones = false,
    IReadOnlyDictionary<string, MapStart>? Starts = null,
    bool RegionNames = true)
{
    /// <summary>What the player sees now.</summary>
    public static SavedWorkspace Of(AppSettings settings, IReadOnlyDictionary<string, MapLook> looks)
    {
        var (live, travel) = (settings.Live ?? new(), settings.Travel ?? new());
        return new(settings.Layout, looks, settings.Markers, settings.ConstellationBorders, live.CharacterNames, live.OfflineCharacters, (settings.Fleet ?? new()).OnMap,
            travel.ShowBridges, travel.ShowHoles, travel.ShowBeacons, (travel.Jumps ?? new()).ShowRange, live.Homes, live.Clones, settings.MapStarts, settings.RegionNames);
    }

    /// <summary>Only which layers are on, to compare.</summary>
    public static SavedWorkspace LayersOf(AppSettings settings) => Of(settings with { Layout = null, MapStarts = null }, new Dictionary<string, MapLook>()) with { Looks = null };

    /// <summary>The settings with this workspace in them. The looks of the maps are not in the settings while the app runs.</summary>
    public AppSettings In(AppSettings settings)
    {
        var travel = settings.Travel ?? new();
        return settings with
        {
            Layout = Layout,
            MapStarts = Starts,
            Markers = Markers,
            ConstellationBorders = ConstellationBorders,
            RegionNames = RegionNames,
            Live = (settings.Live ?? new()) with { CharacterNames = CharacterNames, OfflineCharacters = OfflineCharacters, Homes = Homes, Clones = Clones },
            Fleet = (settings.Fleet ?? new()) with { OnMap = Fleet },
            Travel = travel with { ShowBridges = Bridges, ShowHoles = Holes, ShowBeacons = Beacons, Jumps = (travel.Jumps ?? new()) with { ShowRange = Range } },
        };
    }
}
