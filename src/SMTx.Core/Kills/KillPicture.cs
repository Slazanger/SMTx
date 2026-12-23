using System.Collections.Frozen;
using System.Collections.Immutable;
using SMTx.Core.Characters;
using SMTx.Core.Maps;

namespace SMTx.Core.Kills;

/// <param name="Last">When the newest was.</param>
public readonly record struct SystemKills(int Ships, int Pods, DateTimeOffset Last)
{
    public int All => Ships + Pods;
}

/// <summary>Somebody probably waits at a stargate. Worked out from kills, so it is only a guess.</summary>
/// <param name="Gate">Where the gate leads to.</param>
/// <param name="Victims">How many players lost a ship or pod there.</param>
/// <param name="Pilots">How many different players shot there.</param>
public sealed record GateCamp(SystemId System, SystemId Gate, int Victims, int Pilots, DateTimeOffset Last, bool HasSmartbombs, bool HasBubbles);

/// <param name="Time">Of the first kill there.</param>
public readonly record struct GangStop(SystemId System, DateTimeOffset Time);

/// <summary>The same pilots killed in several systems, so they are probably on their way through. Only a guess.</summary>
/// <param name="Path">The oldest place first.</param>
/// <param name="Leader">Who made the last kill, to name the gang by.</param>
public sealed record Gang(ImmutableArray<GangStop> Path, int Pilots, int Kills, DateTimeOffset Last, KillParty? Leader)
{
    public SystemId System => Path[^1].System;
}

/// <summary>What the kills of the last while say at one moment, now or earlier. Computed from kills that are already there, without asking anybody.</summary>
/// <param name="Kills">Without those of computer players. The newest first.</param>
public sealed record KillPicture(
    ImmutableArray<Kill> Kills, FrozenDictionary<SystemId, SystemKills> Systems, ImmutableArray<GateCamp> Camps, ImmutableArray<Gang> Gangs)
{
    /// <summary>Two kills at one gate within this time are a camp.</summary>
    public static readonly TimeSpan CampWindow = TimeSpan.FromMinutes(30);

    /// <summary>One kill by several pilots at a gate is a camp for this long.</summary>
    public static readonly TimeSpan GroupWindow = TimeSpan.FromMinutes(15);

    public const int GroupSize = 4;

    /// <summary>How far back a gang is followed.</summary>
    public static readonly TimeSpan GangWindow = TimeSpan.FromHours(1);

    /// <summary>After this without a kill, nobody knows where a gang went.</summary>
    public static readonly TimeSpan GangGone = TimeSpan.FromMinutes(20);

    public static KillPicture Empty { get; } = new([], FrozenDictionary<SystemId, SystemKills>.Empty, [], []);

    /// <param name="window">How old a kill may be to count for a system.</param>
    public static KillPicture Create(IEnumerable<Kill> kills, DateTimeOffset now, TimeSpan window)
    {
        var past = kills.Where(kill => kill.Time <= now && !kill.IsNpc).OrderByDescending(kill => kill.Time).ThenByDescending(kill => kill.Id).ToList();
        ImmutableArray<Kill> recent = [.. past.TakeWhile(kill => now - kill.Time <= window)];
        var systems = recent.GroupBy(kill => kill.System).ToFrozenDictionary(
            group => group.Key, group => new SystemKills(group.Count(kill => !kill.IsPod), group.Count(kill => kill.IsPod), group.First().Time));
        return new KillPicture(recent, systems, FindCamps(past, now), FindGangs(past, now));
    }

    private static ImmutableArray<GateCamp> FindCamps(List<Kill> kills, DateTimeOffset now)
    {
        var camps = new List<GateCamp>();
        foreach (var gate in kills.TakeWhile(kill => now - kill.Time <= CampWindow).Where(kill => kill.Gate is not null && !kill.Pilots.IsEmpty).GroupBy(kill => (kill.System, Gate: kill.Gate!.Value)))
        {
            // A ship and then the pod of the same pilot are one victim.
            int victims = gate.Select(kill => kill.Victim.Character?.Value ?? -kill.Id).Distinct().Count();
            if (victims >= 2 || gate.Any(kill => kill.Pilots.Length >= GroupSize && now - kill.Time <= GroupWindow))
            {
                camps.Add(new GateCamp(
                    gate.Key.System, gate.Key.Gate, victims, gate.SelectMany(kill => kill.Pilots).Distinct().Count(), gate.First().Time,
                    gate.Any(kill => kill.Traits.HasFlag(KillTraits.Smartbombs)), gate.Any(kill => kill.Traits.HasFlag(KillTraits.Bubbles))));
            }
        }

        return [.. camps.OrderByDescending(camp => camp.Last)];
    }

    private static ImmutableArray<Gang> FindGangs(List<Kill> kills, DateTimeOffset now)
    {
        var groups = new List<(HashSet<CharacterId> Pilots, List<Kill> Kills)>();
        foreach (var kill in kills.TakeWhile(kill => now - kill.Time <= GangWindow).Where(kill => kill.Pilots.Length >= 2).Reverse())
        {
            // The group that shares the most. One pilot can also have changed sides, so it takes two, and half of the smaller side.
            var best = groups.Select(group => (Group: group, Shared: kill.Pilots.Count(group.Pilots.Contains)))
                .Where(match => match.Shared >= 2 && match.Shared * 2 >= Math.Min(kill.Pilots.Length, match.Group.Pilots.Count)).OrderByDescending(match => match.Shared).FirstOrDefault();
            if (best.Shared > 0)
            {
                best.Group.Pilots.UnionWith(kill.Pilots);
                best.Group.Kills.Add(kill);
            }
            else
            {
                groups.Add(([.. kill.Pilots], [kill]));
            }
        }

        var gangs = new List<Gang>();
        foreach (var (pilots, theirs) in groups)
        {
            var path = new List<GangStop>();
            foreach (var kill in theirs)
            {
                if (path.Count == 0 || path[^1].System != kill.System)
                {
                    path.Add(new(kill.System, kill.Time));
                }
            }

            if (path.Count > 1 && now - theirs[^1].Time <= GangGone)
            {
                gangs.Add(new Gang([.. path], pilots.Count, theirs.Count, theirs[^1].Time, theirs[^1].FinalBlow));
            }
        }

        return [.. gangs.OrderByDescending(gang => gang.Last)];
    }
}
