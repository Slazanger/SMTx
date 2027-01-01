namespace SMTx.App.World;

/// <summary>The tabs of the conflicts panel. Saved, so never rename one.</summary>
public enum ConflictTab
{
    Overview,
    Incursions,
    Insurgencies,
    Storms,
    War,
}

/// <summary>Which conflicts around the active character the overview lists. Saved, so never rename one.</summary>
public enum NearbyArea
{
    All,

    /// <summary>In the character's current region.</summary>
    Region,
    FiveJumps,
    TenJumps,
}

/// <summary>
/// The sort order of the storms. Nobody knows when a storm will end, only how long it has been there. Ties are sorted oldest first.
/// Saved, so never rename one.
/// </summary>
public enum StormOrder
{
    Longest,
    Newest,
    System,
    Region,
    Kind,
}

/// <summary>The sort order of the contested systems. Ties are sorted most contested first. Saved, so never rename one.</summary>
public enum ContestedOrder
{
    MostContested,
    LeastContested,
    System,
    Faction,
}

/// <summary>The state in which the player left the conflicts panel.</summary>
public sealed record ConflictSettings(
    ConflictTab Tab = ConflictTab.Overview, NearbyArea Nearby = NearbyArea.All, StormOrder Storms = StormOrder.Longest, ContestedOrder Contested = ContestedOrder.MostContested);
