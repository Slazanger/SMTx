namespace SMTx.App.GameLog;

/// <summary>How the game log is shown. Whether combat is in it is in the settings of the feeds.</summary>
/// <param name="Detailed">Everything about each event, and not only what fits in two lines.</param>
/// <param name="Group">Puts the same message of the same character together if it comes again soon.</param>
/// <param name="GroupAll">Does so with every category. Otherwise only with <see cref="GameLogCategory.System"/>.</param>
/// <param name="GroupSeconds">How soon that is.</param>
/// <param name="HideRoutine">Leaves out <see cref="GameLogCategory.System"/>.</param>
/// <param name="EveTime">Times are EVE's, and not those of the player's clock.</param>
/// <param name="Follow">Stays at the newest event, unless the player reads further down.</param>
public sealed record GameLogSettings(
    bool Detailed = false, bool Group = true, bool GroupAll = false, int GroupSeconds = GameLogSettings.UsualSeconds, bool HideRoutine = false, bool EveTime = false, bool Follow = true)
{
    public const int UsualSeconds = 10, FewestSeconds = 1, MostSeconds = 600;

    /// <summary>How long after the last one a message still belongs to it. Null for a category that is never grouped.</summary>
    public TimeSpan? WindowOf(GameLogCategory category) =>
        Group && (GroupAll || category == GameLogCategory.System) ? TimeSpan.FromSeconds(Math.Clamp(GroupSeconds, FewestSeconds, MostSeconds)) : null;
}
