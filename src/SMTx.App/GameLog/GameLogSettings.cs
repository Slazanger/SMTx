namespace SMTx.App.GameLog;

/// <summary>How the game log is shown. Whether it includes combat is in the feed settings.</summary>
/// <param name="Detailed">Shows everything about each event, not only what fits in two lines.</param>
/// <param name="Group">Groups the same message from the same character if it is repeated soon.</param>
/// <param name="GroupAll">Groups messages in every category. Otherwise, only in <see cref="GameLogCategory.System"/>.</param>
/// <param name="GroupSeconds">How soon a message must be repeated to be grouped.</param>
/// <param name="HideRoutine">Hides <see cref="GameLogCategory.System"/>.</param>
/// <param name="EveTime">Shows times in EVE time instead of the player's local time.</param>
/// <param name="Follow">Stays at the newest event, unless the player is reading further down.</param>
public sealed record GameLogSettings(
    bool Detailed = false, bool Group = true, bool GroupAll = false, int GroupSeconds = GameLogSettings.UsualSeconds, bool HideRoutine = false, bool EveTime = false, bool Follow = true)
{
    public const int UsualSeconds = 10, FewestSeconds = 1, MostSeconds = 600;

    /// <summary>How long after the last message another one still belongs to the group. Null for a category that is never grouped.</summary>
    public TimeSpan? WindowOf(GameLogCategory category) =>
        Group && (GroupAll || category == GameLogCategory.System) ? TimeSpan.FromSeconds(Math.Clamp(GroupSeconds, FewestSeconds, MostSeconds)) : null;
}
