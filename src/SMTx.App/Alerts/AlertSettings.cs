using SMTx.Core.Alerts;

namespace SMTx.App.Alerts;

/// <param name="Volume">From 0 to 1, for sounds and speech.</param>
/// <param name="Rules">Null for the rules the app comes with.</param>
public sealed record AlertSettings(double Volume = 0.5, bool Muted = false, IReadOnlyList<AlertRule>? Rules = null)
{
    public IReadOnlyList<AlertRule> ActiveRules => Rules ?? AlertRule.Defaults;
}
