using SMTx.App.Panels;
using SMTx.App.Settings;
using SMTx.App.World;

namespace SMTx.App.Workspaces;

/// <summary>The IDs of the workspaces that everybody has. Saved, so never change one. Workspaces added by the player have other IDs.</summary>
public static class WorkspaceIds
{
    /// <summary>Whatever is on the screen but not saved as another workspace. Setups from before workspaces existed become this one.</summary>
    public const string Custom = "Custom";

    public const string Explore = "Explore", Hunt = "Hunt", Intel = "Intel", Travel = "Travel", FactionWarfare = "FactionWarfare";

    /// <summary>The workspace called "Strategic". It was originally called "Sovereignty", and saved files still use that name.</summary>
    public const string Strategic = "Sovereignty";

    /// <summary>The workspaces that come with the app.</summary>
    public static IReadOnlyList<string> Presets { get; } = [Explore, Hunt, Intel, Travel, Strategic, FactionWarfare];
}

/// <summary>A workspace that the player added, or the player's changes to one that comes with the app.</summary>
/// <param name="Name">Null for a workspace that comes with the app: its name depends on the language.</param>
public sealed record StoredWorkspace(string Id, SavedWorkspace Content, string? Name = null);

/// <summary>How a workspace's panels were arranged when the player left it.</summary>
/// <param name="Of">The workspace's arrangement at the time. If the arrangement has changed since, this layout no longer fits.</param>
public sealed record LeftWorkspace(string Of, SavedLayout Layout);

/// <summary>
/// Everything that belongs to a workspace: which panels are open, what the maps show and which layers are on. Everything else is shared by all workspaces,
/// above all the position of the maps, so that switching never loses the player's place (decision 0017), unless the player chose what a map opens with.
/// </summary>
/// <param name="Layout">Null for the app's default layout.</param>
/// <param name="Looks">By map panel ID. A map that is not listed stays as it is.</param>
/// <param name="Starts">What each map opens with, by map panel ID. A map that is not listed stays where the player left it.</param>
public sealed record SavedWorkspace(
    SavedLayout? Layout = null,
    IReadOnlyDictionary<string, MapLook>? Looks = null,
    MapLayers? Layers = null,
    IReadOnlyDictionary<string, MapStart>? Starts = null)
{
    public MapLayers Layers { get; init; } = Layers ?? new();

    /// <summary>What is on the screen now, as a workspace.</summary>
    public static SavedWorkspace Of(AppSettings settings, IReadOnlyDictionary<string, MapLook> looks) => new(settings.Layout, looks, settings.Layers, settings.MapStarts);

    /// <summary>The settings with this workspace applied. The looks of the maps are not in the settings while the app is running.</summary>
    public AppSettings In(AppSettings settings) => settings with { Layout = Layout, MapStarts = Starts, Layers = Layers };
}
