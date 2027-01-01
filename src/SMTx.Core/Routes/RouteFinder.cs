using System.Collections.Immutable;
using SMTx.Core.Maps;

namespace SMTx.Core.Routes;

/// <summary>
/// Finds routes through New Eden. A route's cost is the sum of the costs of entering its systems, as in SMT: 1, or 1000 for a system that the mode would
/// rather not enter. Thread-safe.
/// </summary>
public sealed class RouteFinder
{
    public static readonly SystemId Thera = new(31000005), Turnur = new(30002086), Zarzakh = new(30100000);

    private const long Unwanted = 1000, Avoided = 100_000_000;

    private readonly Dictionary<SystemId, int> _indexes;
    private readonly SystemId[] _ids;
    private readonly bool[] _isHigh;
    private readonly int[][] _gates;

    // Among routes with the same cost, the one whose systems come first by name. SMT does the same, so routes match.
    private readonly int[] _ranks;

    public RouteFinder(MapData data)
    {
        // Thera has no gates and is not on the map, but wormholes lead through it.
        _ids = [.. data.Systems.Select(system => system.Id), .. data.Find(Thera) is null ? [Thera] : ImmutableArray<SystemId>.Empty];
        _indexes = _ids.Select((id, index) => (id, index)).ToDictionary(pair => pair.id, pair => pair.index);
        _isHigh = [.. _ids.Select(id => data.Find(id)?.Security.Class == SecurityClass.High)];
        _ranks = new int[_ids.Length];
        foreach (var (index, rank) in Enumerable.Range(0, _ids.Length).OrderBy(i => data.Find(_ids[i])?.Name.English ?? "Thera", StringComparer.Ordinal).Select((index, rank) => (index, rank)))
        {
            _ranks[index] = rank;
        }

        var gates = data.Gates.SelectMany(gate => new[] { (From: gate.A, To: gate.B), (From: gate.B, To: gate.A) }).ToLookup(gate => gate.From, gate => _indexes[gate.To]);
        _gates = [.. _ids.Select(id => gates[id].ToArray())];
    }

    /// <summary>The best route from the start through every stop, in the given order.</summary>
    public Route Plan(SystemId start, IEnumerable<SystemId> stops, RouteRules rules)
    {
        if (!_indexes.ContainsKey(start))
        {
            return Route.None;
        }

        var links = rules.Links.Where(link => _indexes.ContainsKey(link.To)).ToLookup(link => link.From);
        var steps = ImmutableArray.CreateBuilder<RouteStep>();
        steps.Add(new RouteStep(start, null));
        foreach (var stop in stops)
        {
            var from = steps[^1].System;
            if (stop == from)
            {
                steps[^1] = steps[^1] with { IsStop = true };
                continue;
            }

            if (Leg(from, stop, rules, links) is not { } leg)
            {
                return new Route(steps.ToImmutable(), stop);
            }

            steps.AddRange(leg);
        }

        return new Route(steps.ToImmutable());
    }

    /// <summary>The steps after the start, or null if there is no route.</summary>
    private List<RouteStep>? Leg(SystemId from, SystemId to, RouteRules rules, ILookup<SystemId, TravelLink> links)
    {
        if (!_indexes.TryGetValue(to, out int end))
        {
            return null;
        }

        int start = _indexes[from], zarzakh = _indexes.GetValueOrDefault(Zarzakh, -1);
        var costs = new long[_ids.Length];
        var by = new TravelLink[_ids.Length];
        var done = new bool[_ids.Length];
        Array.Fill(costs, long.MaxValue);
        costs[start] = 0;
        var open = new PriorityQueue<int, (long Cost, int Rank)>();
        open.Enqueue(start, (0, _ranks[start]));
        while (open.TryDequeue(out int current, out _))
        {
            if (done[current])
            {
                continue;
            }

            done[current] = true;
            if (current == end)
            {
                break;
            }

            if (current == zarzakh && current != start && !rules.ThroughZarzakh)
            {
                continue;
            }

            foreach (int next in _gates[current])
            {
                Try(next, new TravelLink(_ids[current], _ids[next], LinkKind.Stargate));
            }

            foreach (var link in links[_ids[current]])
            {
                Try(_indexes[link.To], link);
            }

            void Try(int next, TravelLink link)
            {
                if (done[next])
                {
                    return;
                }

                long cost = costs[current] + CostOf(next, end, link, rules);
                if (cost < costs[next])
                {
                    (costs[next], by[next]) = (cost, link);
                    open.Enqueue(next, (cost, _ranks[next]));
                }
            }
        }

        if (!done[end])
        {
            return null;
        }

        var steps = new List<RouteStep>();
        for (int i = end; i != start; i = _indexes[by[i].From])
        {
            steps.Add(new RouteStep(_ids[i], by[i], i == end));
        }

        steps.Reverse();
        return steps;
    }

    private long CostOf(int next, int end, TravelLink link, RouteRules rules)
    {
        long cost = rules.Mode switch
        {
            RouteMode.Safest when !_isHigh[next] => Unwanted,
            RouteMode.PreferLow when _isHigh[next] => Unwanted,
            _ => 1,
        };
        return cost + (rules.Dangers?.Of(link).Weight ?? 0) + (next != end && rules.Avoided.Contains(_ids[next]) ? Avoided : 0);
    }
}
