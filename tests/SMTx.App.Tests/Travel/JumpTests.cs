using SMTx.App.Characters;
using SMTx.App.Details;
using SMTx.App.Resources;
using SMTx.App.Tests.Live;
using SMTx.App.Tests.World;
using SMTx.App.Travel;
using SMTx.Core.Maps;
using SMTx.Core.Routes;
using SMTx.Map;
using SMTx.Tests.Shared;

namespace SMTx.App.Tests.Travel;

public sealed class JumpTests
{
    private static readonly SystemId Jita = FakeNewEden.Jita, Tama = FakeNewEden.Tama, Delve = FakeNewEden.Claimed, Hed = new(30001161), Near = new(30000162);

    [Fact]
    public void The_range_follows_the_character_and_any_system_can_be_added()
    {
        using var session = new LiveSession();
        var (app, panel) = (session.App, session.App.Panel<JumpsViewModel>("jumps"));
        var marks = () => app.Maps.Map("map").Travel;
        Assert.Equal((0, null), (marks().Reach.Length, panel.ReachText));
        panel.ShowRange = true;
        Assert.Equal([Jita], marks().Origins);
        var before = marks().Reach;
        Assert.Contains(before, mark => mark is { System: var system, IsShared: true } && system == Near);
        Assert.DoesNotContain(before, mark => app.Maps.Data[mark.System].Security.Class == SecurityClass.High);

        panel.Skill = 0;
        Assert.True(marks().Reach.Length < before.Length);
        panel.Skill = 5;
        panel.Ship = panel.Ships.Single(ship => ship.Value == JumpClass.Industrial);
        Assert.True(marks().Reach.Length > before.Length);
        Assert.Equal("Range: 10.00 ly", panel.RangeText);

        app.Navigation.Select(Hed);
        app.Panel<DetailsViewModel>("details").Actions.ToggleReachCommand.Execute(null);
        Assert.Equal([Hed, Jita], marks().Origins);
        Assert.DoesNotContain(marks().Reach, mark => mark.IsShared && mark.System == Near);
        Assert.Equal((Strings.JumpHideFrom, "HED-GP"), (app.Panel<DetailsViewModel>("details").Actions.ReachText, Assert.Single(panel.Origins).Name));

        session.Local.Arrive("Tama");
        app.Time.Advance(1);
        Assert.Equal([Hed, Tama], marks().Origins);
        panel.Origins[0].Remove.Execute(null);
        panel.ShowRange = false;
        Assert.Empty(marks().Reach);
    }

    [Fact]
    public void A_character_can_have_a_ship_of_its_own_and_the_range_changes_with_them()
    {
        using var session = new LiveSession();
        var (app, panel) = (session.App, session.App.Panel<JumpsViewModel>("jumps"));
        app.Live.Pin(FakeLogs.Pilot);
        panel.ShowRange = true;
        Assert.Equal((true, false, $"Use {FakeLogs.Pilot}'s ship and skill", $"Show from {FakeLogs.Pilot}'s location"), (panel.CanHaveOwn, panel.HasOwn, panel.OwnText, panel.FollowText));
        string shared = panel.RangeText;
        int before = app.Travel.Jumps.Reach.Length;

        panel.HasOwn = true;
        Assert.Equal(shared, panel.RangeText); // it starts with the shared values
        panel.Ship = panel.Ships.Single(ship => ship.Value == JumpClass.Industrial);
        panel.Skill = 4;
        Assert.NotEqual(shared, panel.RangeText);
        Assert.True(app.Travel.Jumps.Reach.Length > before);
        Assert.Equal([(true, JumpClass.Industrial, 4m), (false, JumpClass.Capital, 5m)], new[] { FakeLogs.Pilot, FakeLogs.Other }.Select(name => app.Characters.Single(item => item.Name == name)).Select(item => (item.HasOwnShip, item.Ship!.Value, item.Skill!.Value)));

        // The other character still uses the shared options, and changes them.
        app.Live.Activate(FakeLogs.Other);
        Assert.Equal((false, shared, $"Use {FakeLogs.Other}'s ship and skill"), (panel.HasOwn, panel.RangeText, panel.OwnText));
        panel.Ship = panel.Ships.Single(ship => ship.Value == JumpClass.BlackOps);
        panel.ShowRange = false;
        app.Live.Activate(FakeLogs.Pilot);
        Assert.Equal((JumpClass.Industrial, 4m, false), (panel.Ship!.Value, panel.Skill, panel.ShowRange));
        panel.ShowRange = true; // applies to everybody, and the character keeps their own ship
        Assert.Equal((JumpClass.Industrial, JumpClass.BlackOps), (panel.Ship!.Value, app.Settings.Current.Travel.Jumps!.Ship));

        panel.HasOwn = false;
        Assert.Equal((JumpClass.BlackOps, 5m), (panel.Ship!.Value, panel.Skill));
    }

    [Fact]
    public void A_plan_changes_with_the_ship_of_who_is_active_and_comes_back()
    {
        using var session = new LiveSession();
        var (app, panel) = (session.App, session.App.Panel<JumpsViewModel>("jumps"));
        app.Live.Pin(FakeLogs.Pilot);
        app.Travel.Jumps.SetStart(Hed);
        app.Travel.Jumps.SetEnd(Delve);
        int jumps = app.Travel.Jumps.Route.Jumps;
        app.Live.Activate(FakeLogs.Other);
        panel.HasOwn = true;
        panel.Ship = panel.Ships.Single(ship => ship.Value == JumpClass.Industrial);
        Assert.True(app.Travel.Jumps.Route.Jumps < jumps);
        app.Live.Activate(FakeLogs.Pilot);
        Assert.Equal(jumps, app.Travel.Jumps.Route.Jumps);
    }

    [Fact]
    public void Fuel_follows_the_ship_and_the_skills_without_another_way()
    {
        using var session = new LiveSession();
        var (app, panel) = (session.App, session.App.Panel<JumpsViewModel>("jumps"));
        var jumps = app.Travel.Jumps;
        app.Live.Pin(FakeLogs.Pilot);
        jumps.SetStart(Hed);
        jumps.SetEnd(Delve);
        var route = jumps.Route;
        long best = jumps.Isotopes!.Value;
        Assert.Equal((true, false, false), (panel.HasFuel, panel.IsIndustrial, panel.IsFreighter));
        panel.Conservation = panel.ConservationLevels[0];
        Assert.Same(route, jumps.Route);
        Assert.InRange(jumps.Isotopes!.Value, (best * 2) - route.Jumps, best * 2);
        Assert.Equal(TravelText.Amount(jumps.Isotopes.Value), panel.Metrics[^1].Value);
        Assert.EndsWith($"isotopes: {panel.Metrics[^1].Value}", panel.Summary, StringComparison.Ordinal);

        // A character with their own ship also has their own skills.
        panel.HasOwn = true;
        panel.Ship = panel.Ships.Single(ship => ship.Value == JumpClass.Industrial);
        panel.Industrial = panel.Industrials.Single(ship => ship.Value == IndustrialShip.Nomad);
        panel.Freighters = panel.FreighterLevels[2];
        Assert.Equal((true, new JumpFuel(0, IndustrialShip.Nomad, 3)), (panel.IsFreighter, jumps.Fuel));
        app.Live.Activate(FakeLogs.Other);
        Assert.Equal(new JumpFuel(0), jumps.Fuel);
        app.Live.Activate(FakeLogs.Pilot);
        Assert.Equal(3, panel.Freighters!.Value);
        panel.Industrial = panel.Industrials.Single(ship => ship.Value == IndustrialShip.Rorqual);
        Assert.Equal((true, false), (panel.IsIndustrial, panel.IsFreighter));

        panel.Ship = panel.Ships.Single(ship => ship.Value == JumpClass.Ansiblex);
        Assert.Equal((false, 4), (panel.HasFuel, panel.Metrics.Count));
        Assert.DoesNotContain("isotopes", panel.Summary, StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_way_is_planned_between_two_typed_systems_with_waits()
    {
        var app = new TestApp();
        var panel = app.Panel<JumpsViewModel>("jumps");
        Assert.Equal((false, false, null), (panel.HasPlan, panel.HasEnds, panel.Summary));
        Type(panel.From, "hed-");
        Type(panel.To, "1dq1");
        Assert.Equal(("HED-GP", "1DQ1-A"), (panel.From.Text, panel.To.Text));
        Assert.False(panel.To.HasMatches);
        Assert.StartsWith($"Jumps: {app.Travel.Jumps.Route.Jumps}, midpoints: {app.Travel.Jumps.Route.Jumps - 1}", panel.Summary, StringComparison.Ordinal);
        Assert.Equal(("HED-GP → 1DQ1-A", true, null), (panel.StopsText, panel.HasRoute, panel.Problem));
        var route = app.Travel.Jumps.Route;
        Assert.Equal([$"{route.Jumps}", $"{route.Jumps - 1}", TravelText.LightYears(route.LightYears), TravelText.Time(route.Waits), TravelText.Amount(app.Travel.Jumps.Isotopes!.Value)], panel.Metrics.Select(metric => metric.Value));

        // There is no jump before the start, and no wait before the first jump.
        Assert.Equal(("START", null, null, null), (panel.Steps[0].Badge, panel.Steps[0].Distance, panel.Steps[0].Wait, panel.Steps[0].Fatigue));
        Assert.Equal((null, "0m", "DESTINATION"), (panel.Steps[1].Badge, panel.Steps[1].Wait, panel.Steps[^1].Badge));
        Assert.NotEqual("0m", panel.Steps[2].Wait);
        Assert.Equal(route.Steps.Skip(1).Select(step => (TravelText.LightYears(step.LightYears), TravelText.Time(step.Wait), TravelText.Time(step.Tired.Fatigue))), panel.Steps.Skip(1).Select(step => (step.Distance!, step.Wait!, step.Fatigue!)));
        var waits = app.Travel.Jumps.Route.Waits;
        panel.Tired = 200;
        Assert.True(app.Travel.Jumps.Route.Waits > waits);

        await panel.CopyCommand.ExecuteAsync(null);
        Assert.Equal((true, Strings.Copied), (panel.IsCopied, panel.CopyText));
        Assert.StartsWith("Capital Route\n=============\nHED-GP > 1DQ1-A\n", app.Services.Copied, StringComparison.Ordinal);
        Assert.Contains(" LY)", app.Services.Copied, StringComparison.Ordinal);
        await panel.OpenDotlanCommand.ExecuteAsync(null);
        string opened = app.Services.Opened!.AbsoluteUri;
        Assert.StartsWith("https://evemaps.dotlan.net/jump/Archon,555/HED-GP:", opened, StringComparison.Ordinal);
        Assert.Equal((route.Steps.Length, "1DQ1-A"), (opened.Split('/')[^1].Split(':').Length, opened.Split(':')[^1]));
        panel.SwapCommand.Execute(null);
        Assert.False(panel.IsCopied);
        Assert.Equal(("1DQ1-A", "HED-GP", Delve), (panel.From.Text, panel.To.Text, app.Travel.Jumps.Route.Steps[0].System));

        panel.To.Text = "";
        panel.To.Take();
        Assert.Equal((false, true, 0), (panel.HasPlan, panel.HasEnds, panel.Steps.Count));
        panel.ClearCommand.Execute(null);
        Assert.Equal((false, ""), (panel.HasEnds, panel.From.Text));
    }

    [Fact]
    public void A_box_for_a_system_forgets_what_was_not_taken_and_takes_the_selected_one()
    {
        var app = new TestApp();
        var panel = app.Panel<JumpsViewModel>("jumps");
        Assert.False(panel.From.TakeSelectedCommand.CanExecute(null));
        app.Navigation.Select(Tama);
        Assert.Contains("Tama", panel.From.SelectedText, StringComparison.Ordinal);
        panel.From.TakeSelectedCommand.Execute(null);
        Assert.Equal(("Tama", Tama), (panel.From.Text, app.Travel.Jumps.Start));

        panel.From.Text = "Ama";
        Assert.True(panel.From.Matches.Count > 1);
        var first = panel.From.Chosen;
        panel.From.Move(1);
        Assert.NotEqual(first, panel.From.Chosen);
        app.Travel.Jumps.Tired = TimeSpan.FromMinutes(5); // a change elsewhere does not disturb the player
        Assert.Equal("Ama", panel.From.Text);
        panel.From.Text = "no such system";
        Assert.True(panel.From.HasNoResults);
        panel.From.Take();
        panel.From.Revert();
        Assert.Equal(("Tama", false, false, Tama), (panel.From.Text, panel.From.HasNoResults, panel.From.HasMatches, app.Travel.Jumps.Start));
    }

    [Fact]
    public void The_start_is_where_the_character_is_unless_another_was_chosen()
    {
        using var session = new LiveSession();
        var (jumps, panel) = (session.App.Travel.Jumps, session.App.Panel<JumpsViewModel>("jumps"));
        Assert.Contains("Jita", panel.FromPlaceText, StringComparison.Ordinal);
        jumps.SetEnd(Tama);
        Assert.Equal((Jita, null), (jumps.Start, panel.FromPlaceText));
        session.Local.Arrive("Tama");
        session.App.Time.Advance(1);
        Assert.Equal(Jita, jumps.Start); // the plan stays while the pilot travels
        jumps.SetEnd(Hed);
        panel.FromPlaceCommand.Execute(null);
        Assert.Equal((Tama, Hed), (jumps.Start, jumps.End));
    }

    [Fact]
    public void A_stop_can_be_another_one_again_and_again_and_the_rest_is_planned_from_there()
    {
        var app = new TestApp();
        var (jumps, panel) = (app.Travel.Jumps, app.Panel<JumpsViewModel>("jumps"));
        jumps.SetStart(Hed);
        jumps.SetEnd(Delve);
        var planned = Way();
        Assert.True(planned.Length > 4);
        Assert.False(panel.Steps[0].HasOthers || panel.Steps[^1].HasOthers);
        Assert.True(panel.Steps[1].HasOthers && panel.Steps[2].HasOthers); // not every midpoint has alternatives: some jumps are at the ship's maximum range

        var list = panel.Steps;
        panel.Steps[1].IsOpen = true;
        panel.Steps[2].IsOpen = true;
        Assert.Same(list, panel.Steps);
        Assert.Equal((false, true), (panel.Steps[1].IsOpen, panel.Steps[2].IsOpen)); // only one is open at a time
        Assert.Equal(jumps.Instead(2), app.Maps.Map("map").Travel.Others);
        var other = panel.Steps[2].Others[^1];
        other.Use.Execute(null);
        Assert.Equal((other.Look.Name, "MANUAL", true, true, true), (panel.Steps[2].Look.Name, panel.Steps[2].Badge, panel.Steps[2].IsPicked, panel.HasPicks, panel.Steps[2].IsOpen));
        Assert.Equal(planned[..2], Way()[..2]);
        Assert.False(panel.Steps[1].IsPicked);

        // A chosen midpoint can be replaced again, also from the map.
        var third = jumps.Instead(2)[0];
        app.Navigation.Select(third);
        app.Panel<DetailsViewModel>("details").Actions.JumpThroughHereCommand.Execute(null);
        Assert.Equal(third, Way()[2]);
        Assert.Single(jumps.Plan!.Picks);

        panel.Steps[2].Release.Execute(null);
        Assert.Equal(planned, Way());
        Assert.False(panel.HasPicks);
        jumps.Use(jumps.Instead(1)[0], 1);
        panel.ReleaseAllCommand.Execute(null);
        Assert.Equal(planned, Way());
        Assert.False(panel.HasPicks);
        jumps.SetEnd(Tama);
        Assert.Equal((null, 0), (jumps.Open, app.Maps.Map("map").Travel.Others.Length));

        SystemId[] Way() => [.. jumps.Route.Steps.Select(step => step.System)];
    }

    [Fact]
    public void Waypoints_are_added_moved_and_removed_and_stay_with_other_ends()
    {
        var app = new TestApp();
        var (jumps, panel) = (app.Travel.Jumps, app.Panel<JumpsViewModel>("jumps"));
        SystemId amamake = new(30002537);
        Type(panel.Next, "tama"); // before there is a route
        Assert.Equal(("", true, false), (panel.Next.Text, panel.HasEnds, panel.HasPlan));
        jumps.SetStart(Hed);
        jumps.SetEnd(Delve);
        Type(panel.Next, "amamake");
        Type(panel.Next, "amamake"); // adding it twice has no effect
        Assert.Equal([Tama, amamake], jumps.Waypoints);
        Assert.Equal(["Tama", "Amamake"], panel.Waypoints.Select(item => item.Name));
        Assert.Equal("HED-GP → Tama → Amamake → 1DQ1-A", panel.StopsText);
        Assert.Equal(["Tama", "Amamake"], panel.Steps.Where(step => step.IsWaypoint).Select(step => step.Look.Name));
        Assert.All(panel.Steps.Where(step => step.IsWaypoint), step => Assert.Equal(("WAYPOINT", false, false), (step.Badge, step.HasOthers, step.IsPicked)));
        Assert.False(panel.HasPicks);

        panel.Waypoints[1].Up!.Execute(null);
        Assert.Equal([amamake, Tama], jumps.Waypoints);
        var stop = panel.Steps.First(step => step.HasOthers);
        stop.Change.Execute(null);
        stop.Others[0].Use.Execute(null);
        Assert.True(panel.HasPicks);
        panel.ReleaseAllCommand.Execute(null);
        Assert.Equal((false, 2), (panel.HasPicks, jumps.Waypoints.Length));
        panel.SwapCommand.Execute(null);
        Assert.Equal([Tama, amamake], jumps.Waypoints);

        jumps.SetEnd(amamake); // the end cannot also be a waypoint
        Assert.Equal([Tama], jumps.Waypoints);
        panel.Steps.Single(step => step.IsWaypoint).Remove.Execute(null);
        Assert.Equal((false, 0), (panel.HasWaypoints, jumps.Waypoints.Length));

        // A waypoint that no ship can jump to is reported, and can be removed again.
        jumps.AddWaypoint(Jita);
        Assert.Equal(Strings.Format(Strings.RouteNoWay, "Jita"), panel.Problem);
        panel.Waypoints[0].Remove.Execute(null);
        Assert.True(panel.HasRoute);
        jumps.AddWaypoint(Tama);
        panel.ClearCommand.Execute(null);
        Assert.Equal((false, 0), (panel.HasEnds, jumps.Waypoints.Length));
    }

    [Fact]
    public void Planning_again_keeps_what_the_player_chose()
    {
        var app = new TestApp();
        var (jumps, panel) = (app.Travel.Jumps, app.Panel<JumpsViewModel>("jumps"));
        jumps.SetStart(Hed);
        jumps.SetEnd(Delve);
        var chosen = jumps.Instead(2)[^1];
        jumps.Use(chosen, 2);
        var before = jumps.Route;
        panel.AgainCommand.Execute(null);
        Assert.NotSame(before, jumps.Route);
        int picked = Assert.Single(Enumerable.Range(0, panel.Steps.Count), i => panel.Steps[i].IsPicked);
        Assert.Equal(chosen, jumps.Route.Steps[picked].System);
        Assert.Equal((Hed, Delve), (jumps.Route.Steps[0].System, jumps.Route.Steps[^1].System));
    }

    [Fact]
    public void What_the_player_chose_stays_with_another_ship()
    {
        var app = new TestApp();
        var (jumps, panel) = (app.Travel.Jumps, app.Panel<JumpsViewModel>("jumps"));
        jumps.SetStart(Hed);
        jumps.SetEnd(Delve);
        var chosen = jumps.Instead(2)[^1];
        jumps.Use(chosen, 2);
        int before = jumps.Route.Jumps;
        panel.Ship = panel.Ships.Single(ship => ship.Value == JumpClass.Industrial);
        Assert.True(jumps.Route.Jumps < before);
        Assert.Contains(chosen, jumps.Route.Steps.Select(step => step.System));

        // The route goes around an avoided system.
        var mid = jumps.Route.Steps.First(step => !step.IsStop && step.LightYears > 0).System;
        app.Travel.Routes.Avoid(mid.Value, true);
        Assert.DoesNotContain(mid, jumps.Route.Steps.Select(step => step.System));
        Assert.Contains(chosen, jumps.Route.Steps.Select(step => step.System));
    }

    [Fact]
    public void The_plan_is_on_the_map_and_one_that_leads_nowhere_is_not_copied()
    {
        var app = new TestApp();
        var panel = app.Panel<JumpsViewModel>("jumps");
        var actions = app.Panel<DetailsViewModel>("details").Actions;
        SystemId amamake = new(30002537);
        app.Navigation.Select(Tama);
        actions.JumpFromHereCommand.Execute(null);
        Assert.Empty(app.Maps.Map("map").Travel.Jumps);
        app.Navigation.Select(amamake);
        Assert.False(actions.JumpThroughHereCommand.CanExecute(null)); // there is no route to go through it yet
        actions.JumpToHereCommand.Execute(null);
        Assert.Equal([.. app.Travel.Jumps.Route.Steps.Select(step => step.System)], app.Maps.Map("map").Travel.Jumps);
        Assert.True(panel.CopyCommand.CanExecute(null));
        Assert.False(actions.JumpThroughHereCommand.CanExecute(null)); // it is already the end
        app.Navigation.Select(Hed);
        actions.JumpThroughHereCommand.Execute(null);
        Assert.Contains(Hed, app.Travel.Jumps.Route.Steps.Select(step => step.System));
        app.Travel.Jumps.SetEnd(Jita);
        Assert.Equal((false, false, Strings.Format(Strings.RouteNoWay, "Jita")), (panel.CopyCommand.CanExecute(null), panel.OpenDotlanCommand.CanExecute(null), panel.Problem));
        Assert.Equal((false, null, 0), (panel.HasRoute, panel.Summary, panel.Metrics.Count));
        Assert.All(panel.Steps, step => Assert.False(step.IsEnd));

        // A ship can start in high security, but cannot jump into it.
        app.Navigation.Select(Jita);
        Assert.Equal((true, false, false), (actions.JumpFromHereCommand.CanExecute(null), actions.JumpToHereCommand.CanExecute(null), actions.JumpThroughHereCommand.CanExecute(null)));
        panel.ClearCommand.Execute(null);
        Assert.Empty(app.Maps.Map("map").Travel.Jumps);
    }

    [Fact]
    public async Task A_stop_is_shown_copied_and_marked_as_selected_and_its_other_systems_close_again()
    {
        var app = new TestApp();
        var (jumps, panel) = (app.Travel.Jumps, app.Panel<JumpsViewModel>("jumps"));
        jumps.SetStart(Hed);
        jumps.SetEnd(Delve);
        var step = panel.Steps[2];
        step.Show.Execute(null);
        Assert.Equal(jumps.Route.Steps[2].System, app.Navigation.Selected);
        Assert.Equal([2], Enumerable.Range(0, panel.Steps.Count).Where(i => panel.Steps[i].IsSelected));
        Assert.True(step.IsOpen);
        step.Close.Execute(null);
        Assert.Equal((false, 0, null), (step.IsOpen, step.Others.Count, jumps.Open));
        step.Change.Execute(null);
        Assert.Equal((2, true), (jumps.Open, step.Others.Count > 0));
        await ((CommunityToolkit.Mvvm.Input.IAsyncRelayCommand)step.Copy).ExecuteAsync(null);
        Assert.Equal(step.Look.Name, app.Services.Copied);
    }

    [Fact]
    public void What_is_avoided_is_in_the_options_and_goes_from_there()
    {
        var app = new TestApp();
        var panel = app.Panel<JumpsViewModel>("jumps");
        Assert.False(panel.HasAvoided);
        app.Travel.Routes.Avoid(Tama.Value, true);
        Assert.Equal("Tama", Assert.Single(panel.Avoided).Name);
        panel.Avoided[0].Remove.Execute(null);
        Assert.Equal((false, false), (panel.HasAvoided, app.Travel.Routes.IsAvoided(Tama.Value)));
    }

    [Theory]
    [InlineData(0, "0m")]
    [InlineData(6.2, "7m")]
    [InlineData(59.5, "1h 00m")]
    [InlineData(63, "1h 03m")]
    [InlineData(300, "5h 00m")]
    public void Times_are_short(double minutes, string text) => Assert.Equal(text, TravelText.Time(TimeSpan.FromMinutes(minutes)));

    private static void Type(SystemEntry entry, string text)
    {
        entry.Text = text;
        entry.Take();
    }

    [Fact]
    public void Where_two_of_three_ranges_meet_is_marked_and_all_go_at_once()
    {
        var app = new TestApp();
        var panel = app.Panel<JumpsViewModel>("jumps");
        foreach (var system in new[] { Jita, Tama, Delve })
        {
            app.Travel.Jumps.ShowFrom(system, true);
        }

        // Delve is far from the other two, so no system is in range of all three.
        var shared = app.Travel.Jumps.Reach.Where(found => found.Count == 2).Select(found => found.System).ToList();
        Assert.NotEmpty(shared);
        Assert.Equal(shared, app.Maps.Map("map").Travel.Reach.Where(mark => mark.IsShared).Select(mark => mark.System));
        Assert.Contains(app.Maps.Map("map").Travel.Reach, mark => !mark.IsShared);
        panel.HideRangesCommand.Execute(null);
        Assert.Equal((false, 0), (panel.HasOrigins, app.Maps.Map("map").Travel.Reach.Length));
        panel.Ship = panel.Ships.Single(ship => ship.Value == JumpClass.Ansiblex);
        Assert.Equal("Range: 5.00 ly", panel.RangeText);
    }

    [Fact]
    public void Beacons_are_typed_shown_and_kept()
    {
        var app = new TestApp();
        var panel = app.Panel<JumpsViewModel>("jumps");
        panel.BeaconText = "tama\n1DQ1-A\nNowhere\n";
        Assert.Equal("Not a system: Nowhere", panel.BeaconProblem);
        Assert.Equal([new(Tama, GatewayKind.Cyno), new(Delve, GatewayKind.Cyno)], app.Maps.Map("map").Travel.Gateways);

        var next = new TestApp(app.Settings.Current);
        Assert.Equal(2, next.Maps.Map("map").Travel.Gateways.Length);
        Assert.Equal("Tama\n1DQ1-A", next.Panel<JumpsViewModel>("jumps").BeaconText);
        panel.ShowBeacons = false;
        Assert.Empty(app.Maps.Map("map").Travel.Gateways);
        panel.ShowBeacons = true;
        Assert.Equal(2, app.Maps.Map("map").Travel.Gateways.Length);
        panel.BeaconText = "";
        Assert.Empty(app.Maps.Map("map").Travel.Gateways);
    }
}
