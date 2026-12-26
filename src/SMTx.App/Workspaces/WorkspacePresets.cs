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
            Beside(["details"], ["bookmarks"], 0.65), Look(LensKind.Security), SystemMarkers.PointsOfInterest | SystemMarkers.JoveObservatories,
            OfflineCharacters: false, Bridges: false, Holes: false, Beacons: false),

        // Where players die, and where somebody is busy with computer players right now.
        WorkspaceIds.Hunt => new(
            Beside(["kills", "camps", "intel"], ["route", "local", "details"], 0.5), Look(LensKind.Intel, GroundKind.NpcChange), SystemMarkers.PointsOfInterest,
            OfflineCharacters: false, Beacons: false),

        // All characters, wherever they are.
        WorkspaceIds.Intel => new(
            Beside(["intel", "game-log"], ["details", "local"], 0.6), Look(LensKind.Intel), SystemMarkers.None, Beacons: false),

        WorkspaceIds.Sovereignty => new(
            Beside(["sovereignty", "hubs"], ["details", "conflicts"], 0.6), Look(LensKind.Sovereignty, GroundKind.Timers), SystemMarkers.None,
            OfflineCharacters: false, Holes: false, Beacons: false),

        WorkspaceIds.Travel => new(
            Beside(["route", "jumps"], ["connections", "details"], 0.55), Look(LensKind.Travel, GroundKind.Storms), SystemMarkers.PointsOfInterest, OfflineCharacters: false),

        _ => new(),
    };

    /// <summary>Maps at the left, and two groups of panels above each other at the right. The first of each is in front.</summary>
    private static SavedLayout Beside(string[] above, string[] below, double share) => new(new SavedArea(AreaKind.Row, Areas:
    [
        new SavedArea(AreaKind.Tabs, 0.77, Panels: [MapWorkspace.PanelId, "regions"], Front: MapWorkspace.PanelId, IsMain: true),
        new SavedArea(AreaKind.Column, 0.23, Areas:
        [
            new SavedArea(AreaKind.Tabs, share, Panels: above, Front: above[0]),
            new SavedArea(AreaKind.Tabs, 1 - share, Panels: below, Front: below[0]),
        ]),
    ]));

    private static Dictionary<string, MapLook> Look(LensKind lens, GroundKind ground = GroundKind.None) => new() { [MapWorkspace.PanelId] = new(lens, ground) };
}
