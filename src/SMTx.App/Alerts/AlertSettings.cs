using SMTx.Core.Alerts;

namespace SMTx.App.Alerts;

/// <param name="Volume">From 0 to 1, for sounds and speech.</param>
/// <param name="Rules">Null for the app's default rules.</param>
/// <param name="Version">The version of the default rules when these were saved.</param>
public sealed record AlertSettings(double Volume = 0.5, bool Muted = false, IReadOnlyList<AlertRule>? Rules = null, int Version = 1)
{
    /// <summary>Increases when the app gains new default rules.</summary>
    public const int CurrentVersion = 2;

    /// <summary>Includes the default rules added since the player last changed their rules.</summary>
    public IReadOnlyList<AlertRule> ActiveRules => Rules is null ? AlertRule.Defaults : Version < 2 ? [.. Rules, .. AlertRule.ForBookmarks] : Rules;
}
