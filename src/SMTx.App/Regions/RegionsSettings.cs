namespace SMTx.App.Regions;

/// <summary>What the region boxes show. These names are saved, so never rename one.</summary>
public enum RegionOverlay
{
    Standings,
    Sovereignty,
    NpcKills,

    /// <summary>Ships and pods lost by players.</summary>
    PlayerKills,
    Jumps,
    Intel,
    Incursions,
    Insurgencies,
    Storms,
}

/// <summary>The tabs of the region inspector. These names are saved, so never rename one.</summary>
public enum RegionTab
{
    Overview,
    Activity,
    Sovereignty,
    Routes,
}

/// <summary>The saved state of the region overview.</summary>
/// <param name="HighlightsLinks">Highlights the neighbours of the region under the pointer and of the selected one.</param>
/// <param name="FocusReach">How many connections around the selected region stay visible while the focus is on.</param>
/// <param name="ClickOpens">One click opens a region's map instead of selecting it.</param>
/// <param name="InspectorWidth">The width when it is beside the map, for text of the default size.</param>
public sealed record RegionsSettings(
    RegionOverlay Overlay = RegionOverlay.Standings,
    bool HighlightsLinks = true,
    bool IsFocused = false,
    int FocusReach = 1,
    bool ClickOpens = false,
    bool ShowsInspector = false,
    RegionTab Tab = RegionTab.Overview,
    double InspectorWidth = RegionsSettings.DefaultWidth)
{
    public const int FarthestReach = 3;

    public const double DefaultWidth = 320, MinWidth = 240;
}
