using SMTx.Core.Intel;
using SMTx.Core.Maps;
using SMTx.Map;

namespace SMTx.MapCheck;

/// <summary>Made-up reports and characters, to look at and time a busy map. The app itself never shows any of this.</summary>
internal static class LiveSample
{
    public static readonly SystemId Jita = new(30000142);

    /// <param name="reports">How many systems have a report.</param>
    public static LiveMarks Around(MapData data, SystemId middle, int reports)
    {
        var jumps = new JumpMap(data);
        var near = jumps.Within(middle, 40).OrderBy(pair => pair.Value).ThenBy(pair => pair.Key.Value).Select(pair => pair.Key).ToArray();
        var hostiles = Enumerable.Range(0, Math.Min(reports, near.Length / 2)).Select(i => new HostileMark(
            near[(i * 2) + 1], (IntelAge)(i % 3), (i % 4) switch { 0 => null, 1 => 1, 2 => 12, _ => 140 }, IsClear: i % 5 == 4, IsGuess: i % 7 == 6));
        return new LiveMarks(
            [.. hostiles],
            [
                new(near[0], "Example Capsuleer", IsActive: true),
                new(near[0], "Second Example"),
                new(near[Math.Min(6, near.Length - 1)], "Third Example", HasWarning: true),
                new(near[Math.Min(9, near.Length - 1)], "Sleeping Example", IsOnline: false),
            ],
            [.. jumps.Within(near[0], 3).Keys]);
    }
}
