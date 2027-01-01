using System.Collections.Immutable;

namespace SMTx.Core.Kills;

/// <summary>The kills of the last two hours, without duplicates. Not thread-safe, but the lists it returns are.</summary>
public sealed class KillLog
{
    /// <summary>One hour to look back over, plus the kills that were recent at that time.</summary>
    public static readonly TimeSpan RetentionPeriod = TimeSpan.FromHours(2);

    private readonly HashSet<long> _known = [];

    /// <summary>In order of time, newest last.</summary>
    public ImmutableArray<Kill> All { get; private set; } = [];

    /// <summary>Returns the kills that are new and recent enough. Old kills can be submitted days later.</summary>
    public IReadOnlyList<Kill> Add(IEnumerable<Kill> kills, DateTimeOffset now)
    {
        var added = kills.Where(kill => now - kill.Time < RetentionPeriod && _known.Add(kill.Id)).ToList();
        if (added.Count > 0)
        {
            All = [.. All.Concat(added).OrderBy(kill => kill.Time).ThenBy(kill => kill.Id)];
        }

        return added;
    }

    /// <summary>Drops kills that are too old. Returns true if there were any.</summary>
    public bool Forget(DateTimeOffset now)
    {
        if (All.IsEmpty || now - All[0].Time < RetentionPeriod)
        {
            return false;
        }

        All = [.. All.Where(kill => now - kill.Time < RetentionPeriod)];
        _known.IntersectWith(All.Select(kill => kill.Id));
        return true;
    }

    public void Clear()
    {
        All = [];
        _known.Clear();
    }
}
