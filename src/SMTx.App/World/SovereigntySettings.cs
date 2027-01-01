namespace SMTx.App.World;

/// <summary>The tabs of the sovereignty panel. Saved, so never rename one.</summary>
public enum SovereigntyTab
{
    Overview,

    /// <summary>Who holds the region on the map.</summary>
    Ownership,

    /// <summary>The active and upcoming sov campaigns.</summary>
    Timers,
}

/// <summary>The sort order of the timers. Ties, such as timers in the same region, are sorted soonest first. Saved, so never rename one.</summary>
public enum TimerOrder
{
    Soonest,
    Latest,
    Region,
    Defender,
    Structure,
}

/// <summary>The sort order of a region's owners. Ties are sorted by most systems first. Saved, so never rename one.</summary>
public enum OwnerOrder
{
    MostSystems,
    FewestSystems,
    Name,

    /// <summary>Best standings first.</summary>
    Standings,
}

/// <summary>
/// The state in which the player left the sovereignty panel, and how maps show owners. Separate from <see cref="Live.WorldSettings"/>,
/// because a change there re-evaluates all kills.
/// </summary>
/// <param name="HidesNpcOwners">Where maps show owners, they show only systems held by alliances, not by NPC factions.</param>
public sealed record SovereigntySettings(
    SovereigntyTab Tab = SovereigntyTab.Overview, TimerOrder Order = TimerOrder.Soonest, OwnerOrder Owners = OwnerOrder.MostSystems, bool HidesNpcOwners = false);
