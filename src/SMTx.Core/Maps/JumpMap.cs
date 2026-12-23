using System.Collections.Frozen;

namespace SMTx.Core.Maps;

/// <summary>How many stargates apart systems are.</summary>
public sealed class JumpMap(MapData data)
{
    // Whoever enters Zarzakh can for some hours only leave through the same gate, so it is no way to anywhere else.
    private static readonly SystemId Zarzakh = new(30100000);

    private readonly FrozenDictionary<SystemId, SystemId[]> _next = data.Gates
        .SelectMany(gate => new[] { (From: gate.A, To: gate.B), (From: gate.B, To: gate.A) })
        .GroupBy(link => link.From).ToFrozenDictionary(group => group.Key, group => group.Select(link => link.To).ToArray());

    /// <summary>Every system within a number of jumps, with its distance. The start itself is 0 away.</summary>
    public Dictionary<SystemId, int> Within(SystemId start, int jumps)
    {
        var found = new Dictionary<SystemId, int> { [start] = 0 };
        var queue = new Queue<SystemId>([start]);
        while (queue.TryDequeue(out var system))
        {
            int distance = found[system];
            if (distance >= jumps || (system == Zarzakh && start != Zarzakh))
            {
                continue;
            }

            foreach (var next in _next.GetValueOrDefault(system) ?? [])
            {
                if (found.TryAdd(next, distance + 1))
                {
                    queue.Enqueue(next);
                }
            }
        }

        return found;
    }
}
