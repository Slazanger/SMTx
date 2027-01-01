using SMTx.App.Characters;
using SMTx.App.Details;
using SMTx.App.Resources;
using SMTx.App.Settings;
using SMTx.App.Tests.Live;
using SMTx.App.Tests.World;
using SMTx.App.Travel;
using SMTx.Core.Maps;
using SMTx.Core.Routes;
using SMTx.Map;
using SMTx.Tests.Shared;

namespace SMTx.App.Tests.Travel;

public sealed class RouteTests
{
    private static readonly SystemId Jita = FakeNewEden.Jita, Perimeter = FakeNewEden.Perimeter, Tama = FakeNewEden.Tama, Amarr = new(30002187), Before = new(30001376), Dodixie = new(30002659); // the shortest route from Jita to Dodixie goes through Tama
    private readonly FakeWeb _web = FakeNewEden.Make();

    [Fact]
    public void Each_character_has_a_route_of_its_own_and_loses_the_stops_it_reaches()
    {
        using var session = new LiveSession();
        var (app, routes) = (session.App, session.App.Travel.Routes);
        app.Navigation.Select(Tama);
        var details = app.Panel<DetailsViewModel>("details");
        details.Actions.SetDestinationCommand.Execute(null);
        app.Navigation.Select(Amarr);
        details.Actions.AddWaypointAllCommand.Execute(null);

        var panel = app.Panel<RouteViewModel>("route");
        Assert.Equal(($"Start: Jita ({FakeLogs.Pilot})", "Tama", "Amarr"), (panel.StartText, panel.Stops[0].Name, panel.Stops[1].Name));
        Assert.Equal((Jita, Amarr), (routes.Route.Steps[0].System, routes.Route.Steps[^1].System));
        Assert.Equal(Strings.Format(Strings.JumpsCount, routes.Route.Jumps), panel.Summary);
        Assert.Equal(routes.Route.Jumps + 1, panel.Steps.Count);

        // The route is shown on every map, with a pin for each waypoint.
        var marks = app.Maps.Map("map").Travel;
        Assert.Equal((routes.Route.Jumps, true), (marks.Route.Length, marks.Moves));
        Assert.Equal([Tama, Amarr], marks.Stops);

        session.Local.Arrive("Tama");
        app.Time.Advance(1);
        Assert.Equal([Amarr], routes.Stops);

        // The other character is already in Amarr, so there is nowhere to go.
        app.Live.Activate(FakeLogs.Other);
        Assert.Equal((0, Strings.RouteNoStart != panel.StartText, false), (routes.Stops.Length, true, panel.HasStops));
        Assert.Empty(app.Maps.Map("map").Travel.Route);
    }

    [Fact]
    public void A_route_that_was_planned_before_EVE_ran_goes_to_the_first_character()
    {
        var app = new TestApp();
        var panel = app.Panel<RouteViewModel>("route");
        app.Navigation.Select(Tama);
        panel.AddSelectedCommand.Execute(null);
        Assert.Equal((Strings.RouteNoStart, null, true), (panel.StartText, panel.Summary, panel.HasStops));
        app.Travel.Routes.StartAt(Jita);
        Assert.Equal(("Start: Jita", true), (panel.StartText, panel.HasOwnStart));
        Assert.True(app.Travel.Routes.Route.Jumps > 3);

        app.Live.SignedIn(FakeLogs.Pilot, new(FakeLogs.PilotId), true);
        app.Live.Present(new(FakeLogs.PilotId), true, app.Time.GetUtcNow());
        app.Live.Located(new(FakeLogs.PilotId), Perimeter, "Perimeter", app.Time.GetUtcNow());
        Assert.Equal(Tama, Assert.Single(app.Travel.Routes.Stops));
        Assert.Equal(Perimeter, app.Travel.Routes.Route.Steps[0].System);
    }

    [Fact]
    public void Stops_can_be_moved_and_removed_without_dragging()
    {
        var app = new TestApp();
        var panel = app.Panel<RouteViewModel>("route");
        foreach (var stop in new[] { Tama, Amarr, Perimeter })
        {
            app.Travel.Routes.AddStop(stop);
        }

        Assert.Equal((false, true, true, false), (panel.Stops[0].HasUp, panel.Stops[0].HasDown, panel.Stops[2].HasUp, panel.Stops[2].HasDown));
        panel.Stops[2].Up!.Execute(null);
        panel.Stops[0].Remove.Execute(null);
        Assert.Equal([Perimeter, Amarr], app.Travel.Routes.Stops);
        panel.ClearCommand.Execute(null);
        Assert.False(panel.HasStops);
    }

    [Fact]
    public void A_character_can_have_route_options_of_its_own()
    {
        using var session = new LiveSession(_web);
        var (app, routes) = (session.App, session.App.Travel.Routes);
        app.Live.Pin(FakeLogs.Pilot);
        var (panel, sizes) = (app.Panel<RouteViewModel>("route"), app.Panel<ConnectionsViewModel>("connections"));
        var pilot = app.Characters.Single(item => item.Name == FakeLogs.Pilot);
        routes.SetDestination(Dodixie, [FakeLogs.Pilot, FakeLogs.Other]);
        var (shared, other) = (routes.Find(FakeLogs.Pilot), routes.Find(FakeLogs.Other));
        Assert.Contains(shared.Steps, step => step.System == Tama);
        Assert.Equal((true, false, $"Override route options for {FakeLogs.Pilot}", Strings.RouteOptions, null, false), (panel.CanHaveOwn, panel.HasOwn, panel.OwnText, panel.OptionsText, sizes.SizeNote, pilot.HasOwnRouteOptions));
        var changed = new List<string>();
        routes.RouteChanged += who => changed.AddRange(who);

        panel.HasOwn = true;
        Assert.Empty(changed); // it starts with the shared options
        Assert.Equal(($"{Strings.RouteOptions} · {FakeLogs.Pilot}", $"Applies only to {FakeLogs.Pilot}, who has their own route options"), (panel.OptionsText, sizes.SizeNote));
        panel.Mode = panel.Modes.Single(mode => mode.Value == RouteMode.Safest);
        Assert.Equal([FakeLogs.Pilot], changed);
        Assert.DoesNotContain(routes.Route.Steps, step => step.System == Tama);
        Assert.True(routes.Find(FakeLogs.Pilot).IsSameAs(routes.Route) && routes.Find(FakeLogs.Other).IsSameAs(other));
        Assert.Equal((true, RouteMode.Safest), (pilot.HasOwnRouteOptions, pilot.Mode!.Value));
        sizes.Size = sizes.Sizes.Single(size => size.Value == HoleSize.Large);

        // The other character still uses the shared options. Changing those does not affect a character with their own.
        app.Live.Activate(FakeLogs.Other);
        Assert.Equal((false, RouteMode.Shortest, HoleSize.Medium, null), (panel.HasOwn, panel.Mode!.Value, sizes.Size!.Value, sizes.SizeNote));
        changed.Clear();
        panel.Bridges = false;
        Assert.Equal([FakeLogs.Other], changed);
        panel.EverySystem = true;
        app.Live.Activate(FakeLogs.Pilot);
        Assert.Equal((true, RouteMode.Safest, true, true, HoleSize.Large), (panel.HasOwn, panel.Mode!.Value, panel.Bridges, panel.EverySystem, sizes.Size!.Value));

        // The avoid list applies to all characters, and everything is kept after a restart.
        changed.Clear();
        routes.Avoid(Tama.Value, true);
        Assert.Equal([FakeLogs.Pilot, FakeLogs.Other], changed.Order(StringComparer.Ordinal));
        Assert.DoesNotContain(routes.Find(FakeLogs.Other).Steps, step => step.System == Tama);
        Assert.Equal(RouteMode.Safest, new TestApp(app.Settings.Current).Settings.Current.Characters![FakeLogs.Pilot].RouteOptions!.Mode);
        routes.Avoid(Tama.Value, false);
        panel.HasOwn = false;
        Assert.Equal((RouteMode.Shortest, false), (panel.Mode!.Value, panel.Bridges));
        Assert.True(routes.Route.IsSameAs(shared));
    }

    [Fact]
    public void The_wormholes_are_asked_for_whoever_uses_them()
    {
        using var session = new LiveSession(_web);
        var app = session.App;
        app.Live.Pin(FakeLogs.Other);
        app.Options<ConnectionOptionsViewModel>("connections").ShowHoles = false;
        var panel = app.Panel<RouteViewModel>("route");
        panel.HasOwn = true;
        panel.Thera = true;
        app.Live.Activate(FakeLogs.Pilot);
        Assert.False(panel.Thera);
        app.Travel.Routes.SetDestination(FakeNewEden.Claimed, FakeLogs.Pilot);
        app.Time.Advance(700);
        int asked = _web.Count("eve-scout");
        app.Travel.Routes.SetDestination(FakeNewEden.Claimed, FakeLogs.Other); // not the active character
        app.Time.Advance(31);
        Assert.Equal(asked + 1, _web.Count("eve-scout"));
    }

    [Fact]
    public void Dangers_are_said_and_a_safer_way_is_offered()
    {
        using var session = new LiveSession(_web);
        var app = session.App;
        app.Travel.Routes.StartAt(Jita);
        app.Travel.Routes.SetDestination(Dodixie);
        var panel = app.Panel<RouteViewModel>("route");
        Assert.Contains(app.Travel.Routes.Route.Steps, step => step.System == Tama);
        Assert.Null(panel.OtherText);
        int shortest = app.Travel.Routes.Route.Jumps;

        session.Say("Tama +15");
        var row = panel.Steps.Single(row => row.Title.EndsWith("Tama", StringComparison.Ordinal));
        Assert.Contains(Strings.DangerHostiles, row.Text, StringComparison.Ordinal);
        Assert.StartsWith("A safer route has ", panel.OtherText, StringComparison.Ordinal);
        Assert.EndsWith("Dangerous systems on it: 0 instead of 1.", panel.OtherText, StringComparison.Ordinal);

        panel.ToggleAvoidDangerCommand.Execute(null);
        Assert.True(panel.AroundDanger);
        Assert.DoesNotContain(app.Travel.Routes.Route.Steps, step => step.System == Tama);
        Assert.True(app.Travel.Routes.Route.Jumps > shortest);
        Assert.StartsWith("A shorter route has ", panel.OtherText, StringComparison.Ordinal);

        session.Say("Tama clear");
        Assert.Equal((shortest, null), (app.Travel.Routes.Route.Jumps, panel.OtherText));
    }

    [Fact]
    public void Kills_at_a_gate_of_the_route_count_too()
    {
        var app = new TestApp(web: _web);
        app.Travel.Routes.StartAt(Jita);
        app.Travel.Routes.SetDestination(Dodixie);
        var panel = app.Panel<RouteViewModel>("route");
        for (int i = 0; i < 5; i++)
        {
            _web.Kill(app, 1000 + i, Tama, minutesAgo: 1, pilots: 5, gate: Before, victim: 90000010 + i);
        }

        app.Time.Advance(60);
        string text = panel.Steps.Single(row => row.Title.EndsWith("Tama", StringComparison.Ordinal)).Text;
        Assert.Contains("kills: 5", text, StringComparison.Ordinal);
        Assert.Contains("camp", text, StringComparison.Ordinal);
        Assert.NotNull(panel.OtherText);
    }

    [Fact]
    public void Without_zKillboard_the_counts_of_EVE_are_used_and_only_while_there_is_a_route()
    {
        var app = new TestApp(new AppSettings { World = new SMTx.App.Live.WorldSettings(Kills: false) }, web: _web);
        app.Time.Advance(2);
        Assert.Equal(0, _web.Count("/system_kills"));
        app.Travel.Routes.StartAt(Perimeter);
        app.Travel.Routes.SetDestination(new(30000138));
        app.Travel.Routes.SetDestination(Jita);
        app.Time.Advance(2);
        Assert.Equal(1, _web.Count("/system_kills"));
        Assert.Equal("kills: 15", app.Panel<RouteViewModel>("route").Steps[1].Text);
    }

    [Fact]
    public void Systems_constellations_and_regions_can_be_avoided()
    {
        var app = new TestApp();
        app.Travel.Routes.StartAt(Jita);
        app.Travel.Routes.SetDestination(Dodixie);
        var panel = app.Panel<RouteViewModel>("route");
        var actions = app.Panel<DetailsViewModel>("details").Actions;
        app.Navigation.Select(Tama);
        Assert.Equal(("Avoid Tama", "Avoid The Citadel"), (actions.AvoidText, actions.AvoidRegionText));
        actions.AvoidCommand.Execute(null);
        Assert.DoesNotContain(app.Travel.Routes.Route.Steps, step => step.System == Tama);
        Assert.Equal("Stop avoiding Tama", actions.AvoidText);
        actions.AvoidRegionCommand.Execute(null);
        actions.AvoidConstellationCommand.Execute(null);
        Assert.Equal(3, panel.Avoided.Count);
        Assert.DoesNotContain(app.Travel.Routes.Route.Steps, step => app.Maps.Data[step.System].Region == app.Maps.Data[Tama].Region);
        Assert.Equal(("The Citadel", Strings.Region), (panel.Avoided[1].Name, panel.Avoided[1].Place));

        // The avoid list is kept after a restart.
        Assert.Equal(app.Travel.Routes.Avoided, new TestApp(app.Settings.Current).Travel.Routes.Avoided);
        foreach (int _ in Enumerable.Range(0, 3))
        {
            panel.Avoided[0].Remove.Execute(null);
        }

        Assert.Empty(app.Travel.Routes.Avoided);
    }

    [Fact]
    public async Task A_route_is_copied_in_the_games_form()
    {
        var app = new TestApp();
        app.Travel.Routes.StartAt(Jita);
        app.Travel.Routes.SetDestination(Tama);
        await app.Panel<RouteViewModel>("route").CopyCommand.ExecuteAsync(null);
        Assert.Equal("Waypoints\n==============\n<url=showinfo:5//30002813>Tama</url>\n", app.Services.Copied);
    }

    [Fact]
    public void Nothing_runs_on_the_map_once_the_player_switched_it_off()
    {
        var app = new TestApp();
        app.Travel.Routes.StartAt(Jita);
        app.Travel.Routes.SetDestination(Tama);
        app.Travel.Routes.Learn([new(Jita, Amarr, null)]);
        Assert.Equal((true, false), (app.Maps.Map("map").Travel.MovesRoute, app.Maps.Map("map").Travel.MovesBridges));
        app.Panel<RouteViewModel>("route").Animate = false;
        Assert.False(app.Maps.Map("map").Travel.Moves);
        app.Options<ConnectionOptionsViewModel>("connections").AnimateBridges = true;
        Assert.True(app.Maps.Map("map").Travel.Moves);
    }
}
