namespace SMTx.App.Regions;

/// <summary>What the boxes of the regions say. Saved, so never rename one.</summary>
public enum RegionOverlay
{
    Standings,
    Sovereignty,
    NpcKills,

    /// <summary>Ships and pods that players lost.</summary>
    PlayerKills,
    Jumps,
    Intel,
    Incursions,
    Insurgencies,
    Storms,
}

/// <summary>The parts of the region inspector. Saved, so never rename one.</summary>
public enum RegionTab
{
    Overview,
    Activity,
    Sovereignty,
    Routes,
}

/// <summary>How the overview of the regions was left.</summary>
/// <param name="HighlightsLinks">The neighbours of the region under the pointer, and of the selected one, stand out.</param>
/// <param name="FocusReach">How many connections around the selected region stay visible while the focus is on.</param>
/// <param name="ClickOpens">One click opens the map of a region instead of selecting it.</param>
/// <param name="InspectorWidth">Beside the map, for text of the usual size.</param>
public sealed record RegionsSettings(
    RegionOverlay Overlay = RegionOverlay.Standings,
    bool HighlightsLinks = true,
    bool IsFocused = false,
    int FocusReach = 1,
    bool ClickOpens = false,
    bool ShowsInspector = false,
    RegionTab Tab = RegionTab.Overview,
    double InspectorWidth = RegionsSettings.UsualWidth)
{
    public const int FarthestReach = 3;

    public const double UsualWidth = 320, LeastWidth = 240;
}
