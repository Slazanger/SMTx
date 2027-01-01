using SMTx.Core.Intel;
using SMTx.Core.Maps;
using SMTx.Core.Routes;
using SMTx.Map;

namespace SMTx.MapCheck;

/// <summary>Made-up reports and characters, for looking at and timing a busy map. The app itself never shows any of this.</summary>
internal static class LiveSample
{
    public static readonly SystemId Jita = new(30000142);

    /// <param name="reports">The number of systems with a report.</param>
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
            Clones = [new(near[Math.Min(3, near.Length - 1)], true), new(near[Math.Min(3, near.Length - 1)], false), new(near[Math.Min(8, near.Length - 1)], true), new(near[Math.Min(12, near.Length - 1)], false)],
        };
    }

    /// <summary>A route to a system 30 jumps away, a network of jump bridges, wormholes, beacons and a ship's jump range.</summary>
    public static TravelMarks Travel(MapData data, SystemId middle, int bridges)
    {
        var near = new JumpMap(data).Within(middle, 30).OrderBy(pair => pair.Value).ThenBy(pair => pair.Key.Value).Select(pair => pair.Key).ToArray();
        SystemId Near(int i) => near[Math.Min(i, near.Length - 1)];
        var route = new RouteFinder(data).Plan(middle, [Near(9), Near(25), near[^1]], RouteRules.Default with { Links = [new(Near(9), Near(20), LinkKind.Ansiblex)] });
        var planner = new JumpPlanner(data);
        return new TravelMarks
        {
            Route = [.. route.Steps.Skip(1).Select(step => new RouteLine(step.By!.Value.From, step.System, step.By.Value.Kind == LinkKind.Stargate))],
            Stops = [.. route.Steps.Skip(1).Where(step => step.IsStop).Select(step => step.System)],
            Bridges = [.. Enumerable.Range(0, Math.Min(bridges, near.Length / 7)).Select(i => new BridgeMark(near[i * 7], near[(i * 7) + 6], IsOff: i % 4 == 3))],
            Gateways = [.. near.Where((_, i) => i % 11 == 4).Take(20).SelectMany((system, i) => i % 3 == 0 ? new GatewayMark[] { new(system, GatewayKind.Thera), new(system, GatewayKind.Cyno) } : [new(system, (GatewayKind)(i % 3))])],
            Reach = [.. planner.Within(middle, 6).Select((found, i) => new ReachMark(found.System, i % 3 != 0))],
            Origins = [middle],
            Jumps = [.. planner.Plan(middle, [new(30002813), new(30002537)], JumpDrive.Of(JumpClass.Capital, 5), new HashSet<SystemId>()).Steps.Select(step => step.System)],
            MovesRoute = true,
            MovesBridges = true,
        };
    }

    /// <summary>A value, an extra text and a background for every system, which is more than any real value has.</summary>
    /// <param name="turn">A different number gives different values.</param>
    public static MapValues ValuesOf(MapData data, ValueKind kind, int turn = 0) => new(
        kind,
        [
            .. data.Systems.Where(system => system.Id.Value % 7 != 0).Select(system => (system.Id, Number: ((system.Id.Value * 31) + turn) % 60)).Select(system => new SystemValue(
                system.Id, kind == ValueKind.Sovereignty ? $"{1 + (system.Number / 10)}.{system.Number % 10}" : $"{system.Number * system.Number / 7}", ValueColours.Of(kind, system.Number / 60.0), $"EXMPL · {system.Number % 24:00}:{system.Number:00}")),
        ],
        [.. data.Constellations.Select(constellation => new ConstellationTotal(constellation.Id, $"{constellation.Id.Value % 900}"))],
        [.. data.Systems.Select(system => new BackgroundMark(system.Id, ValueColours.OfOwner(system.Constellation.Value / 3).WithAlpha(55)))]);
}
