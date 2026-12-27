using SMTx.App.Maps;
using SMTx.App.Panels;
using SMTx.App.World;
using SMTx.Map;

namespace SMTx.App.Workspaces;

/// <summary>How each workspace comes with the app. The one of the player starts as a new installation does.</summary>
public static class WorkspacePresets
{
    public static SavedWorkspace Of(string id) => id switch
    {
        // As little as possible beside the map itself.
        WorkspaceIds.Explore => new(
            Beside(["details", "bookmarks"]), Look(LensKind.Security), SystemMarkers.PointsOfInterest | SystemMarkers.JoveObservatories,
            OfflineCharacters: false, Bridges: false, Holes: false, Beacons: false),

        // Where players die, and where somebody is busy with computer players right now.
        WorkspaceIds.Hunt => new(
            Beside(["camps", "intel"], ["kills", "route", "local", "details"], 0.45), Look(LensKind.Intel, GroundKind.NpcChange), SystemMarkers.PointsOfInterest,
            OfflineCharacters: false, Beacons: false),

        // All characters, wherever they are.
        WorkspaceIds.Intel => new(
            Beside(["intel", "game-log"], ["fleet", "details", "local"], 0.6), Look(LensKind.Intel), SystemMarkers.None, Beacons: false),

        // The table of the regions is wide, so it is below the map.
        WorkspaceIds.Strategic => new(
            Beside(["sovereignty", "hubs"], ["conflicts", "details"], 0.55, belowMap: "regions"), Look(LensKind.Sovereignty, GroundKind.Timers), SystemMarkers.None,
            OfflineCharacters: false, Holes: false, Beacons: false),

        WorkspaceIds.Travel => new(
            Beside(["route", "connections"], ["jumps", "details"], 0.5), Look(LensKind.Travel, GroundKind.Storms), SystemMarkers.PointsOfInterest, OfflineCharacters: false),

        _ => new(),
    };

    /// <summary>Maps at the left, and one or two groups of panels above each other at the right. The first of each is in front.</summary>
    /// <param name="belowMap">A panel that is always in view with the map. Otherwise the regions are behind it.</param>
    private static SavedLayout Beside(string[] above, string[]? below = null, double share = 1, string? belowMap = null) => new(new SavedArea(AreaKind.Row, Areas:
    [
        belowMap is null
            ? new SavedArea(AreaKind.Tabs, 0.77, Panels: [MapWorkspace.PanelId, "regions"], Front: MapWorkspace.PanelId, IsMain: true)
            : new SavedArea(AreaKind.Column, 0.77, Areas:
            [
                new SavedArea(AreaKind.Tabs, 0.65, Panels: [MapWorkspace.PanelId], Front: MapWorkspace.PanelId, IsMain: true),
                new SavedArea(AreaKind.Tabs, 0.35, Panels: [belowMap], Front: belowMap, IsMain: true),
            ]),
        below is null
            ? new SavedArea(AreaKind.Tabs, 0.23, Panels: above, Front: above[0])
            : new SavedArea(AreaKind.Column, 0.23, Areas:
            [
                new SavedArea(AreaKind.Tabs, share, Panels: above, Front: above[0]),
                new SavedArea(AreaKind.Tabs, 1 - share, Panels: below, Front: below[0]),
            ]),
    ]));

    private static Dictionary<string, MapLook> Look(LensKind lens, GroundKind ground = GroundKind.None) => new() { [MapWorkspace.PanelId] = new(lens, ground) };
}
