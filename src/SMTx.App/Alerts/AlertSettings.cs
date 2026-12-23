using SMTx.Core.Alerts;

namespace SMTx.App.Alerts;

/// <param name="Volume">From 0 to 1, for sounds and speech.</param>
/// <param name="Rules">Null for the rules the app comes with.</param>
/// <param name="Version">Which rules the app came with when these were saved.</param>
public sealed record AlertSettings(double Volume = 0.5, bool Muted = false, IReadOnlyList<AlertRule>? Rules = null, int Version = 1)
{
    /// <summary>Goes up when the app comes with more rules.</summary>
    public const int CurrentVersion = 2;

    /// <summary>With the rules that did not exist yet when the player last changed them.</summary>
    public IReadOnlyList<AlertRule> ActiveRules => Rules is null ? AlertRule.Defaults : Version < 2 ? [.. Rules, .. AlertRule.ForBookmarks] : Rules;
}
