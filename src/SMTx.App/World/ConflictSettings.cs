namespace SMTx.App.World;

/// <summary>The parts of the conflicts panel. Saved, so never rename one.</summary>
public enum ConflictTab
{
    Overview,
    Incursions,
    Insurgencies,
    Storms,
    War,
}

/// <summary>Which conflicts the overview lists, around the active character. Saved, so never rename one.</summary>
public enum NearbyArea
{
    All,

    /// <summary>In the region where they are.</summary>
    Region,
    FiveJumps,
    TenJumps,
}

/// <summary>How the storms are sorted. Nobody knows when one ends, only since when it is there. Among equals, the oldest is first. Saved, so never rename one.</summary>
public enum StormOrder
{
    Longest,
    Newest,
    System,
    Region,
    Kind,
}

/// <summary>How the contested systems are sorted. Among equals, the most contested is first. Saved, so never rename one.</summary>
public enum ContestedOrder
{
    MostContested,
    LeastContested,
    System,
    Faction,
}

/// <summary>How the conflicts panel was left.</summary>
public sealed record ConflictSettings(
    ConflictTab Tab = ConflictTab.Overview, NearbyArea Nearby = NearbyArea.All, StormOrder Storms = StormOrder.Longest, ContestedOrder Contested = ContestedOrder.MostContested);
