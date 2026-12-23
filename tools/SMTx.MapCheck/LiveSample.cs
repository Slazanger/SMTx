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
            [.. jumps.Within(near[0], 3).Keys])
        {
            Kills = [.. Enumerable.Range(0, Math.Min(reports, near.Length / 2)).Select(i => new KillMark(near[i * 2], (i % 5) switch { 0 => 14, 1 => 120, _ => i % 4 + 1 }))],
            Camps = [.. data.Gates.Where(gate => gate.A == near[0]).Take(2).Select(gate => new CampMark(gate.A, gate.B))],
            Gangs = [new([near[0], near[1], near[Math.Min(5, near.Length - 1)]], 12)],
            Bookmarks = [.. near.Skip(3).Where((_, i) => i % 6 == 0).Take(10).Select((system, i) => new BookmarkMark(system, i % 2 == 0 ? new(0xFFFFD84D) : new(0xFF5FD38D)))],
        };
    }

    /// <summary>A value, one more text and a ground for every system, which is more than any subject has.</summary>
    /// <param name="turn">Another one gives other values.</param>
    public static LensView Lens(MapData data, LensKind kind, int turn = 0) => new(
        kind,
        [
            .. data.Systems.Where(system => system.Id.Value % 7 != 0).Select(system => (system.Id, Number: ((system.Id.Value * 31) + turn) % 60)).Select(system => new LensValue(
                system.Id, kind == LensKind.Sovereignty ? $"{1 + (system.Number / 10)}.{system.Number % 10}" : $"{system.Number * system.Number / 7}", LensColours.Of(kind, system.Number / 60.0), $"EXMPL · {system.Number % 24:00}:{system.Number:00}")),
        ],
        [.. data.Constellations.Select(constellation => new ConstellationTotal(constellation.Id, $"{constellation.Id.Value % 900}"))],
        [.. data.Systems.Select(system => new GroundMark(system.Id, LensColours.OfOwner(system.Constellation.Value / 3).WithAlpha(55)))]);
}
