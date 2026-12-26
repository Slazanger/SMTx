namespace SMTx.App.Details;

/// <summary>The parts of the system panel. Saved, so never rename one.</summary>
public enum DetailsTab
{
    Overview,

    /// <summary>Everything about getting there.</summary>
    Navigation,

    /// <summary>What happened there lately.</summary>
    Activity,

    /// <summary>All properties of the system.</summary>
    Details,
}

/// <summary>How the system panel was left.</summary>
/// <param name="ShowsAdvanced">The commands for avoiding and jumping are open.</param>
/// <param name="ShowsSeveral">The commands for several characters are open.</param>
public sealed record DetailsSettings(DetailsTab Tab = DetailsTab.Overview, bool ShowsAdvanced = false, bool ShowsSeveral = false);
