using System.Collections.Immutable;
using SMTx.Core.Maps;

namespace SMTx.Core.Routes;

/// <summary>A system to stop in that the player chose.</summary>
/// <param name="Before">The stops between the choice before and this one, as they were when it was made. They stay, so that a choice only changes what comes after it.</param>
public readonly record struct JumpPick(SystemId System, ImmutableArray<SystemId> Before);

/// <summary>What the player wants from a way with a jump drive: its ends, and the stops they chose. <see cref="JumpPlanner"/> finds the rest. It never changes once made.</summary>
public sealed record JumpPlan(SystemId Start, SystemId End)
{
    public ImmutableArray<JumpPick> Picks { get; private init; } = [];

    /// <summary>Everything after the start that the way has to go through, in order.</summary>
    public IEnumerable<SystemId> Stops => Picks.SelectMany(pick => pick.Before.Add(pick.System)).Append(End);

    /// <summary>The number of the choice that a jump leads to. Null if the planner found that system, or if it is one of the ends.</summary>
    public int? PickAt(JumpStep step)
    {
        int last = -1;
        for (int i = 0; step.IsStop && step.LightYears > 0 && i < Picks.Length; i++)
        {
            last += Picks[i].Before.Length + 1;
            if (last == step.Leg)
            {
                return i;
            }
        }

        return null;
    }

    /// <summary>Stops in another system. The jumps before it stay as they are, and so do later choices, but the way to those is found again.</summary>
    /// <param name="route">The way that was found for this plan.</param>
    /// <param name="step">Which of its steps to replace. The system can also be the one that is there, to keep it.</param>
    public JumpPlan Use(JumpRoute route, int step, SystemId system)
    {
        if (step <= 0 || step >= route.Steps.Length || (step == route.Steps.Length - 1 && route.Unreachable is null))
        {
            return this;
        }

        var before = Enumerable.Range(1, step - 1).Where(i => PickAt(route.Steps[i]) is not null).ToList();
        int after = before.Count > 0 ? before[^1] : 0;
        var pick = new JumpPick(system, [.. route.Steps.Skip(after + 1).Take(step - after - 1).Select(other => other.System)]);
        return With(before.Count, pick, replaces: PickAt(route.Steps[step]) is not null);
    }

    /// <summary>Also goes through a system, wherever on the way that is the shortest detour.</summary>
    public JumpPlan Through(JumpRoute route, SystemId system, JumpPlanner planner)
    {
        for (int i = 1; i < route.Steps.Length - 1; i++)
        {
            if (route.Steps[i].System == system)
            {
                return PickAt(route.Steps[i]) is null ? Use(route, i, system) : this;
            }
        }

        if (system == Start || system == End || Picks.Any(pick => pick.System == system))
        {
            return this;
        }

        SystemId[] ends = [Start, .. Picks.Select(pick => pick.System), End];
        int at = Enumerable.Range(0, ends.Length - 1).MinBy(i => planner.Distance(ends[i], system) + planner.Distance(system, ends[i + 1]) - planner.Distance(ends[i], ends[i + 1]));
        return With(at, new JumpPick(system, []), replaces: false);
    }

    /// <summary>Leaves it to the planner again how to get from the choice before to the one after.</summary>
    public JumpPlan Without(int pick) => this with { Picks = Loosen(Picks.RemoveAt(pick), pick) };

    /// <summary>Keeps only what the player chose, for another ship or when other systems are avoided.</summary>
    public JumpPlan Loose() => this with { Picks = [.. Picks.Select(pick => pick with { Before = [] })] };

    private JumpPlan With(int at, JumpPick pick, bool replaces) => this with { Picks = Loosen(replaces ? Picks.SetItem(at, pick) : Picks.Insert(at, pick), at + 1) };

    private static ImmutableArray<JumpPick> Loosen(ImmutableArray<JumpPick> picks, int at) => at < picks.Length ? picks.SetItem(at, picks[at] with { Before = [] }) : picks;
}
