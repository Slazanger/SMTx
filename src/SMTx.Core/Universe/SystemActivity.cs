using System.Collections.Frozen;
using SMTx.Core.Maps;

namespace SMTx.Core.Universe;

/// <summary>A system's activity in the hour before the numbers were counted.</summary>
/// <param name="NpcKills">Ships of pirates and other NPCs.</param>
/// <param name="Jumps">Ships that arrived or left through stargates.</param>
public readonly record struct SystemActivity(int ShipKills = 0, int PodKills = 0, int NpcKills = 0, int Jumps = 0);

/// <summary>The activity of every system. EVE counts it once an hour.</summary>
/// <param name="Time">When the kills were counted.</param>
/// <param name="Systems">Does not include systems where nothing happened.</param>
public sealed record ActivitySnapshot(DateTimeOffset Time, FrozenDictionary<SystemId, SystemActivity> Systems)
{
    public SystemActivity this[SystemId system] => Systems.GetValueOrDefault(system);
}

/// <summary>The NPC kills in one count, kept for comparison with the next one.</summary>
public sealed record NpcKillSample(DateTimeOffset Time, FrozenDictionary<SystemId, int> Kills);

/// <summary>
/// Remembers the last few counts of NPC kills, because EVE only provides the latest. The difference shows where somebody started or stopped
/// ratting. Not thread-safe.
/// </summary>
public sealed class NpcKillHistory
{
    // Counts are one hour apart, but the server is not exact. If they were further apart, the figure would no longer mean "since the last hour".
    private static readonly TimeSpan Nearest = TimeSpan.FromMinutes(45), Furthest = TimeSpan.FromMinutes(100);

    private List<NpcKillSample> _samples = [];

    /// <summary>Oldest first.</summary>
    public IReadOnlyList<NpcKillSample> Samples => _samples;

    /// <summary>The change in NPC kills compared with an hour earlier. Null until there are two counts about an hour apart.</summary>
    public FrozenDictionary<SystemId, int>? Change { get; private set; }

    /// <summary>Adds a count, in any order. Adding one that is already there changes nothing.</summary>
    public void Add(NpcKillSample sample)
    {
        if (_samples.Any(known => known.Time == sample.Time))
        {
            return;
        }

        var newest = _samples.Append(sample).Max(known => known.Time);
        _samples = [.. _samples.Append(sample).Where(known => newest - known.Time <= Furthest).OrderBy(known => known.Time)];
        var now = _samples[^1];
        var before = _samples.LastOrDefault(known => now.Time - known.Time >= Nearest);
        Change = before is null ? null : now.Kills.Keys.Union(before.Kills.Keys)
            .Select(system => KeyValuePair.Create(system, now.Kills.GetValueOrDefault(system) - before.Kills.GetValueOrDefault(system)))
            .Where(change => change.Value != 0).ToFrozenDictionary();
    }
}
