namespace SMTx.App.World;

/// <summary>The parts of the sovereignty panel. Saved, so never rename one.</summary>
public enum SovereigntyTab
{
    Overview,

    /// <summary>Who holds the region on the map.</summary>
    Ownership,

    /// <summary>The fights that run and those to come.</summary>
    Timers,
}

/// <summary>How the timers are sorted. Within the same region and so on, the soonest is first. Saved, so never rename one.</summary>
public enum TimerOrder
{
    Soonest,
    Latest,
    Region,
    Defender,
    Structure,
}

/// <summary>How the owners of a region are sorted. Among equals, those with the most systems are first. Saved, so never rename one.</summary>
public enum OwnerOrder
{
    MostSystems,
    FewestSystems,
    Name,

    /// <summary>The best friends first.</summary>
    Standings,
}

/// <summary>How the sovereignty panel was left, and how maps show owners. Apart from <see cref="Live.WorldSettings"/>, because a change there looks at all kills again.</summary>
/// <param name="HidesNpcOwners">Maps show only the systems of alliances where they show owners, not those of NPC factions.</param>
public sealed record SovereigntySettings(
    SovereigntyTab Tab = SovereigntyTab.Overview, TimerOrder Order = TimerOrder.Soonest, OwnerOrder Owners = OwnerOrder.MostSystems, bool HidesNpcOwners = false);
