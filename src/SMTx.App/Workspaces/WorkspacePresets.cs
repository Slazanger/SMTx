using SMTx.App.Maps;
using SMTx.App.Panels;
using SMTx.App.Settings;
using SMTx.App.World;
using SMTx.Core.Maps;
using SMTx.Map;

namespace SMTx.App.Workspaces;

/// <summary>The original contents of each workspace that comes with the app. The player's own starts out like a new installation.</summary>
public static class WorkspacePresets
{
    public static SavedWorkspace Of(string id) => id switch
    {
        // The map itself, and things to discover.
        WorkspaceIds.Explore => new(
            Beside(new(0.3882, ["details"]), new(0.3882, ["intel", "game-log", "signatures", "connections"]), new(0.2236, ["route", "bookmarks"], Front: "bookmarks")),
            Look(ValueKind.Security), new(
                SystemMarkers.PointsOfInterest | SystemMarkers.JoveObservatories | SystemMarkers.BlueStars | SystemMarkers.IceBelts, OfflineCharacters: false, Homes: true, Clones: true)),

        // Where players are dying, and who is hostile there.
        WorkspaceIds.Hunt => new(
            Beside(new(0.45, ["camps", "intel"]), new(0.55, ["kills", "route", "details"])),
            Look(ValueKind.Intel, BackgroundKind.Standings), new(
                SystemMarkers.PointsOfInterest | SystemMarkers.JoveObservatories | SystemMarkers.IceBelts, OfflineCharacters: false, Beacons: false, Homes: true, Clones: true)),

        // All characters, wherever they are.
        WorkspaceIds.Intel => new(
            Beside(new(0.5549, ["intel", "game-log", "kills", "camps", "conflicts"]), new(0.2459, ["fleet", "details"]), new(0.1992, ["bookmarks"])),
            Look(ValueKind.Intel, BackgroundKind.Standings), new(Beacons: false, Homes: true, Clones: true)),

        // The regions and their owners are always visible, to the left of the map.
        WorkspaceIds.Strategic => new(
            new(new SavedArea(AreaKind.Row, Areas:
            [
                new SavedArea(AreaKind.Column, 0.3197, Areas:
                [
                    new SavedArea(AreaKind.Tabs, 0.5, Panels: ["regions"], Front: "regions", IsMain: true),
                    new SavedArea(AreaKind.Tabs, 0.5, Panels: ["sovereignty"], Front: "sovereignty"),
                ]),
                new SavedArea(AreaKind.Tabs, 0.4498, Panels: [MapWorkspace.PanelId], Front: MapWorkspace.PanelId, IsMain: true),
                Column(0.2304, [new(0.6981, ["details", "conflicts"]), new(0.3019, ["bookmarks"])]),
            ])),
            Look(ValueKind.Sovereignty, BackgroundKind.Owner), new(SystemMarkers.None, OfflineCharacters: false, Holes: false, Beacons: false)),

        WorkspaceIds.Travel => new(
            Beside(new(0.4085, ["route", "intel", "kills", "camps", "signatures"]), new(0.4228, ["jumps", "details", "connections", "conflicts"]), new(0.1687, ["bookmarks"])),
            Look(ValueKind.Intel, BackgroundKind.Storms), new(OfflineCharacters: false, Homes: true, Clones: true)),

        // One map for each of the two warzones. Leaving a warzone for the universe keeps the same colours.
        WorkspaceIds.FactionWarfare => new(
            MapsBeside([MapWorkspace.PanelId, OtherMap, "regions"], new(0.45, ["conflicts", "details"]), new(0.35, ["kills", "camps", "intel", "route"]), new(0.2, ["bookmarks"])),
            new Dictionary<string, MapLook> { [MapWorkspace.PanelId] = MapWorkspace.WarLook, [OtherMap] = MapWorkspace.WarLook },
            new(SystemMarkers.PointsOfInterest, OfflineCharacters: false, Beacons: false, Homes: true, Clones: true),
            Starts: new Dictionary<string, MapStart> { [MapWorkspace.PanelId] = new(Warzone: Warzone.AmarrMinmatar), [OtherMap] = new(Warzone: Warzone.CaldariGallente) }),

        _ => new(),
    };

    private const string OtherMap = MapWorkspace.PanelId + "-2";

    /// <summary>A group of tabs.</summary>
    /// <param name="Front">The tab in front. Null for the first one.</param>
    private readonly record struct Group(double Share, string[] Panels, string? Front = null);

    /// <summary>The map on the left with the regions in a tab behind it, and groups of panels stacked on the right.</summary>
    private static SavedLayout Beside(params Group[] groups) => MapsBeside([MapWorkspace.PanelId, "regions"], groups);

    /// <summary>Maps on the left with the first one in front, and groups of panels stacked on the right.</summary>
    private static SavedLayout MapsBeside(string[] maps, params Group[] groups) => new(new SavedArea(AreaKind.Row, Areas:
    [
        new SavedArea(AreaKind.Tabs, 0.77, Panels: maps, Front: maps[0], IsMain: true),
        Column(0.23, groups),
    ]));

    private static SavedArea Column(double share, Group[] groups) =>
        new(AreaKind.Column, share, Areas: [.. groups.Select(group => new SavedArea(AreaKind.Tabs, group.Share, Panels: group.Panels, Front: group.Front ?? group.Panels[0]))]);

    private static Dictionary<string, MapLook> Look(ValueKind valueKind, BackgroundKind background = BackgroundKind.None) => new() { [MapWorkspace.PanelId] = new(valueKind, background) };
}
