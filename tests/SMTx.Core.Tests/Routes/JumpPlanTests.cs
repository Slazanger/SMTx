using System.Collections.Immutable;
using SMTx.Core.Maps;
using SMTx.Core.Routes;
using SMTx.Tests.Shared;
using static SMTx.Core.Tests.Routes.SmtRoutes;

namespace SMTx.Core.Tests.Routes;

public sealed class JumpPlanTests
{
    private static readonly JumpPlanner Planner = new(ShippedMap.Load());
    private static readonly JumpDrive Drive = JumpDrive.Of(JumpClass.Capital, 5);
    private static readonly ImmutableHashSet<SystemId> Nothing = [];
    private static readonly SystemId Start = Id("HED-GP"), End = Id("1DQ1-A");
    private static readonly JumpPlan Plan = new(Start, End);

    [Fact]
    public void A_light_year_is_as_long_as_in_the_game() => Assert.Equal(9.46e15, SpacePosition.MetresPerLightYear); // as in SMT, not the real value of 9.4607e15

    [Fact]
    public void Another_stop_keeps_the_jumps_before_it_and_the_rest_is_the_best_way_from_there()
    {
        var route = Find(Plan);
        Assert.True(route.Jumps > 4);
        int[] steps = [.. Enumerable.Range(1, route.Jumps - 1).Where(step => Others(route, step).Length > 0)]; // some jumps are at the ship's maximum range
        Assert.True(steps.Length > 2);
        foreach (int step in steps)
        {
            var other = Others(route, step)[^1];
            var plan = Plan.Use(route, step, other);
            var now = Find(plan);
            Assert.Equal([.. Way(route)[..step], other], Way(now)[..(step + 1)]);
            Assert.Equal(Way(Planner.Plan(other, [End], Drive, Nothing)), Way(now)[step..]);
            Assert.Equal([step], Picked(plan, now));
        }
    }

    [Fact]
    public void Later_choices_stay_and_earlier_ones_too()
    {
        var route = Find(Plan);
        SystemId second = Others(route, 2)[1];
        var plan = Plan.Use(route, 2, second);
        route = Find(plan);
        SystemId last = Others(route, route.Jumps - 1)[1];
        plan = plan.Use(route, route.Jumps - 1, last);
        route = Find(plan);
        Assert.Equal([second, last], Picked(plan, route).Select(step => route.Steps[step].System));

        SystemId first = Others(route, 1)[0];
        plan = plan.Use(route, 1, first);
        route = Find(plan);
        Assert.Equal([first, second, last], Picked(plan, route).Select(step => route.Steps[step].System));
        Assert.Equal(first, Way(route)[1]);

        // A chosen midpoint is replaced by another one in the same place.
        SystemId instead = Others(route, 1)[0];
        plan = plan.Use(route, 1, instead);
        route = Find(plan);
        Assert.Equal([instead, second, last], Picked(plan, route).Select(step => route.Steps[step].System));

        plan = plan.Without(1);
        route = Find(plan);
        Assert.Equal([instead, last], Picked(plan, route).Select(step => route.Steps[step].System));
        Assert.Equal(Way(Find(Plan)), Way(Find(plan.Without(1).Without(0))));
    }

    [Fact]
    public void The_ends_cannot_be_replaced()
    {
        var route = Find(Plan);
        Assert.Same(Plan, Plan.Use(route, 0, Id("Tama")));
        Assert.Same(Plan, Plan.Use(route, route.Jumps, Id("Tama")));
        Assert.Same(Plan, Plan.Through(route, End, Planner));
        Assert.Same(Plan, Plan.Through(route, Start, Planner));
    }

    [Fact]
    public void Going_through_a_system_puts_it_where_the_detour_is_shortest()
    {
        var route = Find(Plan);
        var plan = Plan.Through(route, Id("Tama"), Planner);
        route = Find(plan);
        Assert.Contains(Id("Tama"), Way(route));

        // The first is right beside the end, so it comes after the others. The second is right beside the start, so it comes first.
        SystemId nearEnd = Planner.Within(End, 3)[0].System, nearStart = Planner.Within(Start, 3)[0].System;
        plan = plan.Through(route, nearEnd, Planner);
        plan = plan.Through(Find(plan), nearStart, Planner);
        route = Find(plan);
        Assert.Equal([nearStart, Id("Tama"), nearEnd], plan.Picks.Select(pick => pick.System));
        Assert.Same(plan, plan.Through(route, nearEnd, Planner));

        // A system that is already on the route is simply kept.
        route = Find(Plan);
        Assert.Equal(Way(route), Way(Find(Plan.Through(route, Way(route)[2], Planner))));
    }

    [Fact]
    public void Waypoints_are_gone_to_in_their_order_and_another_order_keeps_what_was_chosen_between_two_that_still_follow_each_other()
    {
        SystemId tama = Id("Tama"), amamake = Id("Amamake");
        var plan = Plan.Add(tama).Add(amamake);
        Assert.Same(plan, plan.Add(tama));
        Assert.Same(plan, plan.Add(End));
        var route = Find(plan);
        Assert.Equal([tama, amamake], Picked(plan, route).Select(step => route.Steps[step].System));
        Assert.Equal(End, route.Steps[^1].System);

        // One midpoint before the first waypoint, and one between the two.
        plan = plan.Use(route, 1, Others(route, 1)[0]);
        route = Find(plan);
        int first = Way(route).IndexOf(tama);
        int between = Enumerable.Range(first + 1, Way(route).IndexOf(amamake) - first - 1).First(step => Others(route, step).Length > 0);
        SystemId chosen = Others(route, between)[0];
        plan = plan.Use(route, between, chosen);
        SystemId last = Planner.Within(End, 3)[0].System;
        plan = plan.Add(last);
        Assert.Equal([tama, amamake, last], plan.Waypoints);

        var moved = plan.Via([last, tama, amamake]);
        Assert.Equal([last, tama, chosen, amamake], moved.Picks.Select(pick => pick.System));
        route = Find(moved);
        Assert.Equal([last, tama, chosen, amamake], Picked(moved, route).Select(step => route.Steps[step].System));
        Assert.Equal([last, tama, amamake], moved.OnlyWaypoints().Picks.Select(pick => pick.System));
        Assert.Equal(Way(Find(plan)), Way(Find(plan.Via(plan.Waypoints))));
    }

    [Fact]
    public void A_way_can_end_where_it_starts_if_it_has_a_waypoint()
    {
        var plan = new JumpPlan(Start, Start).Add(Id("Tama"));
        var route = Find(plan);
        Assert.Equal((Start, Start), (route.Steps[0].System, route.Steps[^1].System));
        Assert.Single(Picked(plan, route));
    }

    [Fact]
    public void The_text_to_share_has_the_ship_the_whole_way_and_every_stop()
    {
        var plan = Plan.Add(Id("Tama"));
        var route = Find(plan);
        string[] lines = RouteText.Capital(route, plan, ShippedMap.Load(), JumpClass.Capital, 5, new(4)).TrimEnd().Split('\n');
        Assert.Equal(["Capital Route", "=============", "HED-GP > Tama > 1DQ1-A", "Ship: Dreadnought, carrier or force auxiliary, JDC 5, JFC 4, range 7.00 LY"], lines[..4]);
        Assert.StartsWith(FormattableString.Invariant($"Jumps: {route.Jumps}, distance: {route.LightYears:0.00} LY, waiting: "), lines[4], StringComparison.Ordinal);
        Assert.EndsWith(FormattableString.Invariant($", isotopes: {new JumpFuel(4).For(route, JumpClass.Capital):N0}"), lines[4], StringComparison.Ordinal);
        string freighter = RouteText.Capital(route, plan, ShippedMap.Load(), JumpClass.Industrial, 5, new(4, IndustrialShip.Ark, 3));
        Assert.Contains("Ship: Ark, JDC 5, JFC 4, JF 3, range", freighter, StringComparison.Ordinal);
        Assert.DoesNotContain("isotopes", RouteText.Capital(route, plan, ShippedMap.Load(), JumpClass.Ansiblex, 5, new()), StringComparison.Ordinal);
        Assert.Equal(route.Steps.Length, lines[6..].Length);
        Assert.Equal("0. HED-GP", lines[6]);
        Assert.DoesNotContain("wait", lines[7], StringComparison.Ordinal);
        Assert.Matches(@"^2\. .+  \(\d+\.\d\d LY, wait \d+m before\)$", lines[8]);
        Assert.Contains("Tama", Assert.Single(lines, line => line.EndsWith(" - waypoint", StringComparison.Ordinal)), StringComparison.Ordinal);
        Assert.StartsWith($"{route.Jumps}. 1DQ1-A", lines[^1], StringComparison.Ordinal);
    }

    [Fact]
    public void The_link_to_Dotlan_has_the_ship_the_skills_and_every_stop()
    {
        var map = ShippedMap.Load();
        var route = new JumpRoute([new(Id("Jita"), 0, false, default, default), new(Id("Old Man Star"), 5, false, default, default), new(Id("Tama"), 5, true, default, default)]);
        Assert.Equal("https://evemaps.dotlan.net/jump/Nomad,543/Jita:Old_Man_Star:Tama", SystemLinks.Dotlan(route, map, JumpClass.Industrial, 5, new(4, IndustrialShip.Nomad, 3)).AbsoluteUri);
        Assert.Equal("https://evemaps.dotlan.net/jump/Archon,455/Jita:Old_Man_Star:Tama", SystemLinks.Dotlan(route, map, JumpClass.Capital, 4, new()).AbsoluteUri);
        Assert.Equal("https://evemaps.dotlan.net/jump/Jump_Bridge,555/Jita:Old_Man_Star:Tama", SystemLinks.Dotlan(route, map, JumpClass.Ansiblex, 5, new()).AbsoluteUri);
        string[] ships = [.. Enum.GetValues<JumpClass>().Select(ship => SystemLinks.Dotlan(route, map, ship, 5, new()).Segments[2])];
        Assert.Equal(ships.Length, ships.Distinct().Count());
    }

    [Fact]
    public void Another_ship_keeps_only_what_the_player_chose()
    {
        var route = Find(Plan);
        SystemId other = Others(route, 3)[0];
        var plan = Plan.Use(route, 3, other);
        Assert.Equal(4, plan.Stops.Count());
        Assert.Equal([other, End], plan.KeepOnlyPicks().Stops);
    }

    private static JumpRoute Find(JumpPlan plan) => Planner.Plan(plan, Drive, Nothing);

    private static SystemId[] Way(JumpRoute route) => [.. route.Steps.Select(step => step.System)];

    private static int[] Picked(JumpPlan plan, JumpRoute route) => [.. Enumerable.Range(0, route.Steps.Length).Where(step => plan.PickAt(route.Steps[step]) is not null)];

    private static SystemId[] Others(JumpRoute route, int step) =>
        [.. Planner.Between(route.Steps[step - 1].System, route.Steps[step + 1].System, Drive.Range, Way(route).ToHashSet()).Select(other => other.System)];
}
