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
        Assert.Equal((true, false, $"Own ship and skill for {FakeLogs.Pilot}", $"Show it from where {FakeLogs.Pilot} is"), (panel.CanHaveOwn, panel.HasOwn, panel.OwnText, panel.FollowText));
        string shared = panel.RangeText;
        int before = app.Travel.Jumps.Reach.Length;

        panel.HasOwn = true;
        Assert.Equal(shared, panel.RangeText); // it starts as what it was
        panel.Ship = panel.Ships.Single(ship => ship.Value == JumpClass.Industrial);
        panel.Skill = 4;
        Assert.NotEqual(shared, panel.RangeText);
        Assert.True(app.Travel.Jumps.Reach.Length > before);
        Assert.Equal([(true, JumpClass.Industrial, 4m), (false, JumpClass.Capital, 5m)], new[] { FakeLogs.Pilot, FakeLogs.Other }.Select(name => app.Characters.Single(item => item.Name == name)).Select(item => (item.HasOwnShip, item.Ship!.Value, item.Skill!.Value)));

        // The other one still has what everybody shares, and changes that.
        app.Live.Activate(FakeLogs.Other);
        Assert.Equal((false, shared, $"Own ship and skill for {FakeLogs.Other}"), (panel.HasOwn, panel.RangeText, panel.OwnText));
        panel.Ship = panel.Ships.Single(ship => ship.Value == JumpClass.BlackOps);
        panel.ShowRange = false;
        app.Live.Activate(FakeLogs.Pilot);
        Assert.Equal((JumpClass.Industrial, 4m, false), (panel.Ship!.Value, panel.Skill, panel.ShowRange));
        panel.ShowRange = true; // for everybody, and the own ship stays
        Assert.Equal((JumpClass.Industrial, JumpClass.BlackOps), (panel.Ship!.Value, app.Settings.Current.Travel!.Jumps!.Ship));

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
    public async Task A_way_is_planned_between_two_typed_systems_with_waits()
    {
        var app = new TestApp();
        var panel = app.Panel<JumpsViewModel>("jumps");
        Assert.Equal((false, false, null), (panel.HasPlan, panel.HasEnds, panel.Summary));
        Type(panel.From, "hed-");
        Type(panel.To, "1dq1");
        Assert.Equal(("HED-GP", "1DQ1-A"), (panel.From.Text, panel.To.Text));
        Assert.False(panel.To.HasMatches);
        Assert.StartsWith($"Jumps: {app.Travel.Jumps.Route.Jumps}, stops in between: {app.Travel.Jumps.Route.Jumps - 1}", panel.Summary, StringComparison.Ordinal);
        Assert.Equal(Strings.JumpStart, panel.Steps[0].Text);
        Assert.Contains("wait ", panel.Steps[2].Text, StringComparison.Ordinal);
        Assert.DoesNotContain("wait ", panel.Steps[1].Text, StringComparison.Ordinal);
        var waits = app.Travel.Jumps.Route.Waits;
        panel.Tired = 200;
        Assert.True(app.Travel.Jumps.Route.Waits > waits);

        await panel.CopyCommand.ExecuteAsync(null);
        Assert.StartsWith("Capital Route\n=============\nHED-GP\n", app.Services.Copied, StringComparison.Ordinal);
        Assert.Contains(" LY)", app.Services.Copied, StringComparison.Ordinal);
        panel.SwapCommand.Execute(null);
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
        Assert.True(panel.From.FoundNothing);
        panel.From.Take();
        panel.From.Revert();
        Assert.Equal(("Tama", false, false, Tama), (panel.From.Text, panel.From.FoundNothing, panel.From.HasMatches, app.Travel.Jumps.Start));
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
        Assert.True(panel.Steps[1].HasOthers && panel.Steps[2].HasOthers); // not every stop has others: some jumps are as long as the ship can

        var list = panel.Steps;
        panel.Steps[1].IsOpen = true;
        panel.Steps[2].IsOpen = true;
        Assert.Same(list, panel.Steps);
        Assert.Equal((false, true), (panel.Steps[1].IsOpen, panel.Steps[2].IsOpen)); // one at a time
        Assert.Equal(jumps.Instead(2), app.Maps.Map("map").Travel.Others);
        var other = panel.Steps[2].Others[^1];
        other.Use.Execute(null);
        Assert.Equal(($"2  {other.Name}", true, true, true), (panel.Steps[2].Name, panel.Steps[2].IsPicked, panel.HasPicks, panel.Steps[2].IsOpen));
        Assert.Equal(planned[..2], Way()[..2]);
        Assert.False(panel.Steps[1].IsPicked);

        // The one that was chosen can be another one too, and the map can choose it.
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

        // Something to avoid is gone around.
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
        Assert.False(actions.JumpThroughHereCommand.CanExecute(null)); // between what?
        actions.JumpToHereCommand.Execute(null);
        Assert.Equal([.. app.Travel.Jumps.Route.Steps.Select(step => step.System)], app.Maps.Map("map").Travel.Jumps);
        Assert.True(panel.CopyCommand.CanExecute(null));
        Assert.False(actions.JumpThroughHereCommand.CanExecute(null)); // it is the end
        app.Navigation.Select(Hed);
        actions.JumpThroughHereCommand.Execute(null);
        Assert.Contains(Hed, app.Travel.Jumps.Route.Steps.Select(step => step.System));
        app.Travel.Jumps.SetEnd(Jita);
        Assert.Equal((false, Strings.Format(Strings.RouteNoWay, "Jita")), (panel.CopyCommand.CanExecute(null), panel.Summary));

        // A ship can start in high security, but only start.
        app.Navigation.Select(Jita);
        Assert.Equal((true, false, false), (actions.JumpFromHereCommand.CanExecute(null), actions.JumpToHereCommand.CanExecute(null), actions.JumpThroughHereCommand.CanExecute(null)));
        panel.ClearCommand.Execute(null);
        Assert.Empty(app.Maps.Map("map").Travel.Jumps);
    }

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

        // Delve is far from the two others, so nothing is in reach of all three.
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
