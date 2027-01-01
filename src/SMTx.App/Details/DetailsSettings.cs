namespace SMTx.App.Details;

/// <summary>The tabs of the system panel. Saved in the settings, so never rename one.</summary>
public enum DetailsTab
{
    Overview,

    /// <summary>Everything about getting there.</summary>
    Navigation,

    /// <summary>Recent activity in the system.</summary>
    Activity,

    /// <summary>All of the system's properties.</summary>
    Details,
}

/// <summary>The state in which the system panel was left.</summary>
/// <param name="ShowsAdvanced">Whether the commands for avoiding and jumping are expanded.</param>
/// <param name="ShowsSeveral">Whether the commands for several characters are expanded.</param>
public sealed record DetailsSettings(DetailsTab Tab = DetailsTab.Overview, bool ShowsAdvanced = false, bool ShowsSeveral = false);
