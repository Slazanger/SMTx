using SMTx.App.Characters;
using SMTx.App.Live;
using SMTx.App.Panels;
using SMTx.App.Settings;
using SMTx.App.Travel;
using SMTx.App.World;
using SMTx.Map;

namespace SMTx.App.Workspaces;

/// <summary>What the player is doing. Saved, so never rename one.</summary>
public enum WorkspaceKind
{
    /// <summary>The player's own. What somebody had before there were workspaces is this one.</summary>
    Custom,
    Explore,
    Hunt,
    Intel,
    Sovereignty,
    Travel,
}

/// <summary>
/// Everything that belongs to a workspace: which panels are open, what the maps are about and which layers they show. All else is the same in each of them,
/// above all where the maps look, so that another workspace never loses the player's place (decision 0017).
/// </summary>
/// <param name="Layout">Null for the layout the app comes with.</param>
/// <param name="Looks">By the ID of the map panel. A map that is not in it stays as it is.</param>
/// <param name="Range">Mark what the ship of the active character reaches.</param>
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
    bool Range = false)
{
    /// <summary>What the player sees now.</summary>
    public static SavedWorkspace Of(AppSettings settings, IReadOnlyDictionary<string, MapLook> looks)
    {
        var (live, travel) = (settings.Live ?? new(), settings.Travel ?? new());
        return new(settings.Layout, looks, settings.Markers, settings.ConstellationBorders, live.CharacterNames, live.OfflineCharacters, (settings.Fleet ?? new()).OnMap,
            travel.ShowBridges, travel.ShowHoles, travel.ShowBeacons, (travel.Jumps ?? new()).ShowRange);
    }

    /// <summary>Only which layers are on, to compare.</summary>
    public static SavedWorkspace LayersOf(AppSettings settings) => Of(settings with { Layout = null }, new Dictionary<string, MapLook>()) with { Looks = null };

    /// <summary>The settings with this workspace in them. The looks of the maps are not in the settings while the app runs.</summary>
    public AppSettings In(AppSettings settings)
    {
        var travel = settings.Travel ?? new();
        return settings with
        {
            Layout = Layout,
            Markers = Markers,
            ConstellationBorders = ConstellationBorders,
            Live = (settings.Live ?? new()) with { CharacterNames = CharacterNames, OfflineCharacters = OfflineCharacters },
            Fleet = (settings.Fleet ?? new()) with { OnMap = Fleet },
            Travel = travel with { ShowBridges = Bridges, ShowHoles = Holes, ShowBeacons = Beacons, Jumps = (travel.Jumps ?? new()) with { ShowRange = Range } },
        };
    }
}
