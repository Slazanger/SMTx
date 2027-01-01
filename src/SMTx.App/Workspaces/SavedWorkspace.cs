using SMTx.App.Panels;
using SMTx.App.Settings;
using SMTx.App.World;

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
public sealed record SavedWorkspace(
    SavedLayout? Layout = null,
    IReadOnlyDictionary<string, MapLook>? Looks = null,
    MapLayers? Layers = null,
    IReadOnlyDictionary<string, MapStart>? Starts = null)
{
    public MapLayers Layers { get; init; } = Layers ?? new();

    /// <summary>What the player sees now.</summary>
    public static SavedWorkspace Of(AppSettings settings, IReadOnlyDictionary<string, MapLook> looks) => new(settings.Layout, looks, settings.Layers, settings.MapStarts);

    /// <summary>The settings with this workspace in them. The looks of the maps are not in the settings while the app runs.</summary>
    public AppSettings In(AppSettings settings) => settings with { Layout = Layout, MapStarts = Starts, Layers = Layers };
}
