using System.Collections.Frozen;
using System.Collections.Immutable;
using SMTx.Core.Maps;

namespace SMTx.App.Regions;

/// <summary>Which regions are connected by gates. Worked out once, because gates do not change.</summary>
public sealed class RegionGraph
{
    private readonly FrozenDictionary<RegionId, ImmutableArray<RegionId>> _neighbours;
    private readonly FrozenDictionary<(RegionId, RegionId), int> _gates;

    public RegionGraph(MapData data)
    {
        Links = RegionsLayout.Links(data);
        _neighbours = Links.Concat(Links.Select(link => (A: link.B, B: link.A))).GroupBy(link => link.A, link => link.B).ToFrozenDictionary(region => region.Key, region => region.ToImmutableArray());
        _gates = data.Gates.Select(gate => Pair(data[gate.A].Region, data[gate.B].Region)).Where(pair => pair.Item1 != pair.Item2).CountBy(pair => pair).ToFrozenDictionary();
    }

    /// <summary>Pairs of regions connected by a gate, each listed once.</summary>
    public IReadOnlyList<(RegionId A, RegionId B)> Links { get; }

    public ImmutableArray<RegionId> NeighboursOf(RegionId region) => _neighbours.GetValueOrDefault(region, []);

    /// <summary>How many gates lead from one region to the other.</summary>
    public int GatesBetween(RegionId one, RegionId other) => _gates.GetValueOrDefault(Pair(one, other));

    /// <summary>The regions around a region, including itself, with how many connections away they are.</summary>
    public IReadOnlyDictionary<RegionId, int> Within(RegionId start, int most)
    {
        var found = new Dictionary<RegionId, int> { [start] = 0 };
        var next = new Queue<RegionId>([start]);
        while (next.TryDequeue(out var region))
        {
            if (found[region] == most)
            {
                break;
            }

            foreach (var neighbour in NeighboursOf(region))
            {
                if (found.TryAdd(neighbour, found[region] + 1))
                {
                    next.Enqueue(neighbour);
                }
            }
        }

        return found;
    }

    private static (RegionId, RegionId) Pair(RegionId one, RegionId other) => one.Value < other.Value ? (one, other) : (other, one);
}
