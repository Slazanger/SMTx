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
        var characters = app.Panel<CharactersViewModel>("characters");
        Assert.Equal([(true, JumpClass.Industrial, 4m), (false, JumpClass.Capital, 5m)], new[] { FakeLogs.Pilot, FakeLogs.Other }.Select(name => characters.Items.Single(item => item.Name == name)).Select(item => (item.HasOwnShip, item.Ship!.Value, item.Skill!.Value)));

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
        app.Travel.Jumps.AddStop(Hed);
        app.Travel.Jumps.AddStop(Delve);
        int jumps = app.Travel.Jumps.Route.Jumps;
        app.Live.Activate(FakeLogs.Other);
        panel.HasOwn = true;
        panel.Ship = panel.Ships.Single(ship => ship.Value == JumpClass.Industrial);
        Assert.True(app.Travel.Jumps.Route.Jumps < jumps);
        app.Live.Activate(FakeLogs.Pilot);
        Assert.Equal(jumps, app.Travel.Jumps.Route.Jumps);
    }

    [Fact]
    public async Task A_way_is_planned_with_waits_and_other_systems_to_stop_in()
    {
        var app = new TestApp();
        var panel = app.Panel<JumpsViewModel>("jumps");
        foreach (var system in new[] { Hed, Delve })
        {
            app.Navigation.Select(system);
            panel.AddSelectedCommand.Execute(null);
        }

        app.Navigation.Select(Jita);
        Assert.False(panel.AddSelectedCommand.CanExecute(null)); // no ship can jump there
        Assert.StartsWith("Jumps: ", panel.Summary, StringComparison.Ordinal);
        Assert.Equal((Strings.JumpStart, 2), (panel.Steps[0].Text, panel.Stops.Count));
        Assert.Contains("wait ", panel.Steps[2].Text, StringComparison.Ordinal);
        Assert.DoesNotContain("wait ", panel.Steps[1].Text, StringComparison.Ordinal);
        var waits = app.Travel.Jumps.Route.Waits;
        panel.Tired = 200;
        Assert.True(app.Travel.Jumps.Route.Waits > waits);

        var step = panel.Steps.First(step => step.HasOthers);
        int at = panel.Steps.ToList().IndexOf(step);
        string other = step.Others[0].Name.Split(" (")[0];
        step.Others[0].Use.Execute(null);
        Assert.Equal((other, $"{at}  {other}"), (panel.Stops[1].Name, panel.Steps[at].Name));
        Assert.False(panel.Steps[at].HasOthers);

        await panel.CopyCommand.ExecuteAsync(null);
        Assert.StartsWith("Capital Route\n=============\nHED-GP\n", app.Services.Copied, StringComparison.Ordinal);
        Assert.Contains(" LY)", app.Services.Copied, StringComparison.Ordinal);
        app.Travel.Routes.Avoid(app.Travel.Jumps.Route.Steps[at + 1 < panel.Steps.Count - 1 ? at + 1 : at].System.Value, true);
        panel.ClearCommand.Execute(null);
        Assert.Equal((false, null, 0), (panel.HasStops, panel.Summary, panel.Steps.Count));
    }

    [Fact]
    public void Other_systems_are_put_into_the_right_leg()
    {
        var jumps = new TestApp().Travel.Jumps;
        SystemId amamake = new(30002537);
        foreach (var stop in new[] { Hed, Delve, amamake })
        {
            jumps.AddStop(stop);
        }

        // Two on the second leg, one after the other.
        int first = Mids().First(step => jumps.Route.Steps[step].Leg == 1);
        var one = jumps.Instead(first)[0].System;
        jumps.Use(one, first);
        Assert.Equal([Hed, Delve, one, amamake], jumps.Stops);
        int second = Mids().First(step => step > first);
        var two = jumps.Instead(second)[0].System;
        jumps.Use(two, second);
        Assert.Equal([Hed, Delve, one, two, amamake], jumps.Stops);

        // Taking out what is between two equal stops leaves them side by side.
        jumps.ClearStops();
        foreach (var stop in new[] { Hed, Delve, Tama, Delve, amamake })
        {
            jumps.AddStop(stop);
        }

        jumps.RemoveStop(2);
        int last = Mids()[^1];
        var three = jumps.Instead(last)[0].System;
        jumps.Use(three, last);
        Assert.Equal([Hed, Delve, Delve, three, amamake], jumps.Stops);

        int[] Mids() => [.. Enumerable.Range(1, jumps.Route.Jumps - 1).Where(step => !jumps.Route.Steps[step].IsStop && !jumps.Instead(step).IsEmpty)];
    }

    [Fact]
    public void The_plan_is_on_the_map_and_one_that_leads_nowhere_is_not_copied()
    {
        var app = new TestApp();
        var panel = app.Panel<JumpsViewModel>("jumps");
        var actions = app.Panel<DetailsViewModel>("details").Actions;
        app.Travel.Jumps.AddStop(Tama);
        Assert.Empty(app.Maps.Map("map").Travel.Jumps);
        app.Travel.Jumps.AddStop(new(30002537));
        Assert.Equal([.. app.Travel.Jumps.Route.Steps.Select(step => step.System)], app.Maps.Map("map").Travel.Jumps);
        Assert.StartsWith($"Jumps: {app.Travel.Jumps.Route.Jumps}, stops in between: {app.Travel.Jumps.Route.Jumps - 1}", panel.Summary, StringComparison.Ordinal);
        Assert.True(panel.CopyCommand.CanExecute(null));
        app.Travel.Jumps.AddStop(Jita);
        Assert.Equal((false, Strings.Format(Strings.RouteNoWay, "Jita")), (panel.CopyCommand.CanExecute(null), panel.Summary));

        // A ship can start in high security, but only start.
        app.Navigation.Select(Jita);
        Assert.False(actions.AddJumpStopCommand.CanExecute(null));
        panel.ClearCommand.Execute(null);
        Assert.True(actions.AddJumpStopCommand.CanExecute(null));
        Assert.Empty(app.Maps.Map("map").Travel.Jumps);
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
