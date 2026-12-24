namespace SMTx.App.Scans;

/// <summary>What comes first in a list of pilots. Saved, so never rename one.</summary>
public enum PilotOrder
{
    Threat,
    Name,
    Corporation,
    Alliance,
}

/// <summary>How a pasted list of pilots is shown.</summary>
/// <param name="ShowFriends">Also those with a good standing, and the player's own characters.</param>
public sealed record LocalSettings(PilotOrder Order = PilotOrder.Threat, bool ShowFriends = false);
