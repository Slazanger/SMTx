using System.Collections.Immutable;
using SMTx.Core.Maps;

namespace SMTx.Core.Routes;

/// <summary>A system that the player chose to stop in.</summary>
/// <param name="Before">
/// The stops between the previous choice and this one, as they were when this choice was made. They are kept, so that a choice only changes what comes
/// after it.
/// </param>
/// <param name="IsWaypoint">The player wants to go there. Otherwise it is only where they prefer to stop on the way.</param>
public readonly record struct JumpPick(SystemId System, ImmutableArray<SystemId> Before, bool IsWaypoint = false);

/// <summary>
/// What the player wants from a jump route: its ends, and the stops they chose. <see cref="JumpPlanner"/> finds the rest. Immutable.
/// </summary>
public sealed record JumpPlan(SystemId Start, SystemId End)
{
    public ImmutableArray<JumpPick> Picks { get; private init; } = [];

    /// <summary>Everything after the start that the route has to go through, in order.</summary>
    public IEnumerable<SystemId> Stops => Picks.SelectMany(pick => pick.Before.Add(pick.System)).Append(End);

    /// <summary>The systems that the player wants to visit before the end, in order.</summary>
    public IEnumerable<SystemId> Waypoints => Picks.Where(pick => pick.IsWaypoint).Select(pick => pick.System);

    /// <summary>The index of the choice that a jump leads to. Null if the planner found that system, or if it is the start or end.</summary>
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

    /// <summary>
    /// Stops in another system. The jumps before it stay as they are, and so do later choices, but the route to those is worked out again.
    /// </summary>
    /// <param name="route">The route that was found for this plan.</param>
    /// <param name="step">The index of the step to replace. The new system can also be the same as the current one, to keep it.</param>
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

    /// <summary>Adds a system to visit, after all others and before the end.</summary>
    public JumpPlan Add(SystemId waypoint)
    {
        if (waypoint == Start || waypoint == End || Waypoints.Contains(waypoint))
        {
            return this;
        }

        int same = Picks.ToList().FindIndex(pick => pick.System == waypoint);
        var plan = same >= 0 ? Without(same) : this;
        return plan.With(plan.Picks.Length, new JumpPick(waypoint, [], true), replaces: false);
    }

    /// <summary>
    /// Visits these systems in this order. Other choices are kept between two systems that still follow each other, because anywhere else they would be out
    /// of the way.
    /// </summary>
    public JumpPlan Via(IEnumerable<SystemId> waypoints)
    {
        var between = new Dictionary<(SystemId From, SystemId To), List<JumpPick>>();
        var from = Start;
        var picks = new List<JumpPick>();
        foreach (var pick in Picks)
        {
            picks.Add(pick);
            if (pick.IsWaypoint)
            {
                between[(from, pick.System)] = picks;
                (from, picks) = (pick.System, []);
            }
        }

        between[(from, End)] = picks;
        var now = ImmutableArray.CreateBuilder<JumpPick>();
        from = Start;
        foreach (var waypoint in waypoints.Distinct().Where(system => system != Start && system != End))
        {
            now.AddRange(between.GetValueOrDefault((from, waypoint)) ?? [new JumpPick(waypoint, [], true)]);
            from = waypoint;
        }

        now.AddRange(between.GetValueOrDefault((from, End)) ?? []);
        return this with { Picks = now.ToImmutable() };
    }

    /// <summary>Adds a system to visit, at the point of the route where the detour is shortest.</summary>
    public JumpPlan Through(JumpRoute route, SystemId system, JumpPlanner planner)
    {
        for (int i = 1; i < route.Steps.Length - 1; i++)
        {
            if (route.Steps[i].System == system)
            {
                var plan = PickAt(route.Steps[i]) is null ? Use(route, i, system) : this;
                int at = plan.Picks.ToList().FindIndex(pick => pick.System == system);
                return at < 0 || plan.Picks[at].IsWaypoint ? plan : plan with { Picks = plan.Picks.SetItem(at, plan.Picks[at] with { IsWaypoint = true }) };
            }
        }

        if (system == Start || system == End || Picks.Any(pick => pick.System == system))
        {
            return this;
        }

        SystemId[] ends = [Start, .. Picks.Select(pick => pick.System), End];
        int best = Enumerable.Range(0, ends.Length - 1).MinBy(i => planner.Distance(ends[i], system) + planner.Distance(system, ends[i + 1]) - planner.Distance(ends[i], ends[i + 1]));
        return With(best, new JumpPick(system, [], true), replaces: false);
    }

    /// <summary>Removes a choice, so that the planner again decides how to get from the one before it to the one after.</summary>
    public JumpPlan Without(int pick) => this with { Picks = Loosen(Picks.RemoveAt(pick), pick) };

    /// <summary>Leaves every stop that is not a waypoint to the planner again.</summary>
    public JumpPlan OnlyWaypoints() => new JumpPlan(Start, End).Via(Waypoints);

    /// <summary>Keeps only the player's own choices, for when the ship or the avoided systems change.</summary>
    public JumpPlan KeepOnlyPicks() => this with { Picks = [.. Picks.Select(pick => pick with { Before = [] })] };

    private JumpPlan With(int at, JumpPick pick, bool replaces) => this with { Picks = Loosen(replaces ? Picks.SetItem(at, pick) : Picks.Insert(at, pick), at + 1) };

    private static ImmutableArray<JumpPick> Loosen(ImmutableArray<JumpPick> picks, int at) => at < picks.Length ? picks.SetItem(at, picks[at] with { Before = [] }) : picks;
}
