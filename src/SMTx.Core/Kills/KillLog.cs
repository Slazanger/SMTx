using System.Collections.Immutable;

namespace SMTx.Core.Kills;

/// <summary>The kills of the last two hours, each once. Not safe for several threads; the lists it gives out are.</summary>
public sealed class KillLog
{
    /// <summary>An hour to go back to, and then what was recent at that time.</summary>
    public static readonly TimeSpan Kept = TimeSpan.FromHours(2);

    private readonly HashSet<long> _known = [];

    /// <summary>In the order of their time, the newest last.</summary>
    public ImmutableArray<Kill> All { get; private set; } = [];

    /// <summary>Returns the ones that are new and recent enough. Old kills can be sent in days later.</summary>
    public IReadOnlyList<Kill> Add(IEnumerable<Kill> kills, DateTimeOffset now)
    {
        var added = kills.Where(kill => now - kill.Time < Kept && _known.Add(kill.Id)).ToList();
        if (added.Count > 0)
        {
            All = [.. All.Concat(added).OrderBy(kill => kill.Time).ThenBy(kill => kill.Id)];
        }

        return added;
    }

    /// <summary>Drops what is too old. Returns true if something was.</summary>
    public bool Forget(DateTimeOffset now)
    {
        if (All.IsEmpty || now - All[0].Time < Kept)
        {
            return false;
        }

        All = [.. All.Where(kill => now - kill.Time < Kept)];
        _known.IntersectWith(All.Select(kill => kill.Id));
        return true;
    }

    public void Clear()
    {
        All = [];
        _known.Clear();
    }
}
