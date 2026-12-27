using System.Collections.Immutable;
using SMTx.Core.Maps;

namespace SMTx.Core.Routes;

/// <summary>Plans ways for ships with jump drives. Distances are the real ones in space, whatever a map looks like. Safe for several threads.</summary>
public sealed class JumpPlanner
{
    // Few jumps count for more than few light years, as in SMT.
    private const double CostOfJump = 5, CostOfAvoided = 10_000;

    private readonly MapData _map;
    private readonly ImmutableArray<SolarSystem> _targets;
    private readonly Dictionary<SystemId, int> _indexes;

    // In light years, side by side in memory: planning compares millions of distances.
    private readonly double[] _x, _y, _z;

    public JumpPlanner(MapData map)
    {
        _map = map;
        _targets = [.. map.Systems.Where(CanJumpInto).OrderBy(system => system.Name.English, StringComparer.Ordinal)];
        _indexes = _targets.Select((system, index) => (system.Id, index)).ToDictionary(pair => pair.Id, pair => pair.index);
        (_x, _y, _z) = ([.. _targets.Select(system => Years(system.Position.X))], [.. _targets.Select(system => Years(system.Position.Y))], [.. _targets.Select(system => Years(system.Position.Z))]);
    }

    /// <summary>Nobody can light a beacon in high security, in Pochven or in Zarzakh.</summary>
    public bool CanJumpInto(SolarSystem system) =>
        system.Security.Class != SecurityClass.High && system.Id != RouteFinder.Zarzakh && !_map[system.Region].Hidden && _map[system.Region].Name.English != "Pochven";

    /// <summary>Every system that a ship can jump into from somewhere, the nearest first.</summary>
    public ImmutableArray<(SystemId System, double LightYears)> Within(SystemId from, double range) => _map.Find(from) is not { } start ? [] :
    [
        .. _targets.Select(system => (system.Id, LightYears: start.Position.LightYearsTo(system.Position))).Where(system => system.LightYears <= range && system.Id != from).OrderBy(system => system.LightYears),
    ];

    /// <param name="stops">Where to jump to, in this order.</param>
    /// <param name="avoided">Only entered if there is no other way, or if one of them is a stop.</param>
    /// <param name="tired">How tired the pilot is at the start.</param>
    public JumpRoute Plan(SystemId start, IEnumerable<SystemId> stops, JumpDrive drive, IReadOnlySet<SystemId> avoided, JumpFatigue tired = default)
    {
        if (_map.Find(start) is null)
        {
            return JumpRoute.None;
        }

        var steps = ImmutableArray.CreateBuilder<JumpStep>();
        steps.Add(new JumpStep(start, 0, false, TimeSpan.Zero, tired));
        foreach (var (number, stop) in stops.Index())
        {
            var from = steps[^1].System;
            if (from == stop)
            {
                steps[^1] = steps[^1] with { IsStop = true };
                continue;
            }

            if (Leg(from, stop, drive.Range, avoided) is not { } leg)
            {
                return new JumpRoute(steps.ToImmutable(), stop);
            }

            foreach (var system in leg)
            {
                var before = steps[^1];
                double distance = Distance(before.System, system);
                steps.Add(new JumpStep(system, distance, system == stop, before.Tired.Cooldown, before.Tired.After(before.Tired.Cooldown).Jump(distance, drive), number));
            }
        }

        return new JumpRoute(steps.ToImmutable());
    }

    public JumpRoute Plan(JumpPlan plan, JumpDrive drive, IReadOnlySet<SystemId> avoided, JumpFatigue tired = default) => Plan(plan.Start, plan.Stops, drive, avoided, tired);

    /// <summary>Other systems that could take the place of one between two jumps, those that make the way longest last.</summary>
    /// <param name="taken">Systems that are no help, such as the one there now and those to avoid.</param>
    public ImmutableArray<(SystemId System, double LightYears)> Between(SystemId before, SystemId after, double range, IReadOnlySet<SystemId> taken)
    {
        var second = Within(after, range).ToDictionary(system => system.System, system => system.LightYears);
        return
        [
            .. Within(before, range).Where(system => system.System != after && !taken.Contains(system.System) && second.ContainsKey(system.System))
                .Select(system => (system.System, system.LightYears + second[system.System])).OrderBy(system => system.Item2),
        ];
    }

    public double Distance(SystemId a, SystemId b) => _map[a].Position.LightYearsTo(_map[b].Position);

    private static double Years(double metres) => metres / SpacePosition.MetresPerLightYear;

    private List<SystemId>? Leg(SystemId from, SystemId to, double range, IReadOnlySet<SystemId> avoided)
    {
        if (!_indexes.TryGetValue(to, out int end))
        {
            return null;
        }

        // The start can be a system that nobody can jump into, so it has the place after the others.
        int start = _targets.Length;
        var (costs, before, done) = (new double[start + 1], new int[start + 1], new bool[start + 1]);
        Array.Fill(costs, double.MaxValue);
        costs[start] = 0;
        double furthest = range * range;
        var open = new PriorityQueue<int, (double Cost, int Rank)>();
        open.Enqueue(start, (0, 0));
        while (open.TryDequeue(out int current, out _) && current != end)
        {
            if (done[current])
            {
                continue;
            }

            done[current] = true;
            var place = (current == start ? _map[from] : _targets[current]).Position;
            var (x, y, z) = (Years(place.X), Years(place.Y), Years(place.Z));
            for (int next = 0; next < start; next++)
            {
                double dx = _x[next] - x, square = dx * dx;
                if (square > furthest || (square += ((_y[next] - y) * (_y[next] - y)) + ((_z[next] - z) * (_z[next] - z))) > furthest || done[next] || _targets[next].Id == from)
                {
                    continue;
                }

                double distance = Math.Sqrt(square);
                double cost = costs[current] + distance + CostOfJump + (next != end && avoided.Contains(_targets[next].Id) ? CostOfAvoided : 0);
                if (cost < costs[next])
                {
                    (costs[next], before[next]) = (cost, current);
                    open.Enqueue(next, (cost, next));
                }
            }
        }

        if (costs[end] == double.MaxValue)
        {
            return null;
        }

        var way = new List<SystemId>();
        for (int i = end; i != start; i = before[i])
        {
            way.Add(_targets[i].Id);
        }

        way.Reverse();
        return way;
    }
}
