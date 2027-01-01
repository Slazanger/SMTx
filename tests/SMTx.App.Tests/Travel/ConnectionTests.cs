using System.Net;
using SMTx.App.Characters;
using SMTx.App.Details;
using SMTx.App.Resources;
using SMTx.App.Settings;
using SMTx.App.Tests.Live;
using SMTx.App.Tests.World;
using SMTx.App.Travel;
using SMTx.App.World;
using SMTx.Core.Maps;
using SMTx.Core.Routes;
using SMTx.Map;
using SMTx.Tests.Shared;

namespace SMTx.App.Tests.Travel;

public sealed class ConnectionTests
{
    private const string Waypoints = "esi-ui.write_waypoint.v1", Search = "esi-search.search_structures.v1", Read = "esi-universe.read_structures.v1";
    private const long First = 1040000000001, Second = 1040000000002;

    private static readonly SystemId Jita = FakeNewEden.Jita, Tama = FakeNewEden.Tama, Delve = FakeNewEden.Claimed, Hed = new(30001161), Star = new(30002817);
    private readonly FakeWeb _web = FakeNewEden.Make();

    [Fact]
    public void Bridges_are_read_from_a_list_used_switched_off_and_written()
    {
        var app = new TestApp();
        var panel = app.Panel<ConnectionsViewModel>("connections");
        Assert.False(panel.ImportCommand.CanExecute(null));
        panel.Pasted = $"{First} 1DQ1-A --> HED-GP\n{Second} HED-GP --> 1DQ1-A\n0 Tama --> Nowhere";
        panel.ImportCommand.Execute(null);
        Assert.Equal("Bridge ends found: 2. New or changed bridges: 1. Could not be read: 1.", panel.ImportNews);
        Assert.NotEqual("", panel.Pasted);
        Assert.Equal("Bridges: 1. Missing an ID: 0. Turned off: 0.", panel.BridgeSummary);

        app.Travel.Routes.StartAt(Delve);
        app.Travel.Routes.SetDestination(Hed);
        Assert.Equal((1, LinkKind.Ansiblex), (app.Travel.Routes.Route.Jumps, app.Travel.Routes.Route.Steps[1].By!.Value.Kind));
        Assert.Equal(new RouteLine(Delve, Hed, IsGate: false), Assert.Single(app.Maps.Map("map").Travel.Route));
        Assert.Equal(Strings.ByBridge, app.Panel<RouteViewModel>("route").Steps[1].Text);

        panel.Bridges[0].IsOn = false;
        Assert.True(app.Travel.Routes.Route.Jumps > 5);
        Assert.True(Assert.Single(app.Maps.Map("map").Travel.Bridges).IsOff);
        panel.Pasted = $"{First} 1DQ1-A --> HED-GP";
        panel.ImportCommand.Execute(null);
        Assert.Equal(("Bridge ends found: 1. New or changed bridges: 0.", ""), (panel.ImportNews, panel.Pasted));

        // It is still off after a restart.
        var next = new TestApp(app.Settings.Current);
        Assert.Equal(new JumpBridge(Delve, Hed, First, Second, IsOff: true), Assert.Single(next.Travel.Routes.Bridges));
        panel.ExportCommand.Execute(null);
        Assert.Contains($"{First} 1DQ1-A --> HED-GP", app.Services.Copied, StringComparison.Ordinal);
        panel.Bridges[0].RemoveCommand.Execute(null);
        Assert.Empty(app.Maps.Map("map").Travel.Bridges);
    }

    [Fact]
    public void Wormholes_are_shown_used_when_wanted_and_gone_when_they_close()
    {
        var app = new TestApp(web: _web);
        app.Time.Advance(2);
        var panel = app.Panel<ConnectionsViewModel>("connections");
        Assert.Equal(["Thera » 1DQ1-A", "Thera » Tama", "Turnur » J000001"], panel.Holes.Select(row => row.Title).Order(StringComparer.Ordinal));
        Assert.Equal("Signature in Thera: AAA-100, on the other side: BBB-200\nMedium (battlecruisers) · closes within 11 h 59 min", panel.Holes.Single(row => row.Title == "Thera » Tama").Text);
        Assert.Contains(Strings.HoleUnknown, panel.Holes.Single(row => row.Title == "Turnur » J000001").Text, StringComparison.Ordinal);
        Assert.Equal([new(Delve, GatewayKind.Thera), new(Tama, GatewayKind.Thera)], app.Maps.Map("map").Travel.Gateways.OrderByDescending(mark => mark.System.Value));

        var route = app.Panel<RouteViewModel>("route");
        app.Travel.Routes.StartAt(Tama);
        app.Travel.Routes.SetDestination(Delve);
        int gates = app.Travel.Routes.Route.Jumps;
        route.Thera = true;
        Assert.Equal((2, "Thera"), (app.Travel.Routes.Route.Jumps, route.Steps[1].Title[3..]));
        Assert.Equal(new RouteLine(Tama, Delve, IsGate: false), Assert.Single(app.Maps.Map("map").Travel.Route));

        // A battleship does not fit through the wormhole in Tama.
        panel.Size = panel.Sizes.Single(size => size.Value == HoleSize.Large);
        Assert.Equal(gates, app.Travel.Routes.Route.Jumps);
        panel.Size = panel.Sizes.Single(size => size.Value == HoleSize.Medium);
        Assert.Equal(2, app.Travel.Routes.Route.Jumps);
        app.Time.Advance(3601);
        Assert.Equal((gates, 2), (app.Travel.Routes.Route.Jumps, panel.Holes.Count));
    }

    [Fact]
    public void EVE_Scout_is_asked_every_five_minutes_and_only_while_somebody_wants_to_know()
    {
        var app = new TestApp(web: _web);
        app.Time.Advance(700);
        Assert.Equal(3, _web.Count("eve-scout"));
        app.Options<ConnectionOptionsViewModel>("connections").ShowHoles = false;
        app.Time.Advance(700);
        Assert.Equal((3, true), (_web.Count("eve-scout"), app.Maps.Map("map").Travel.Gateways.IsEmpty));
        app.Panel<RouteViewModel>("route").Turnur = true;
        app.Travel.Routes.StartAt(Jita);
        app.Travel.Routes.SetDestination(Tama);
        app.Time.Advance(31);
        Assert.Equal(4, _web.Count("eve-scout"));
    }

    [Fact]
    public void A_change_of_the_route_is_set_in_the_game_once_the_player_is_done()
    {
        var app = SignedIn(Waypoints);
        Assert.True(app.Travel.Game.CanSet);
        app.Travel.Routes.SetDestination(Tama);
        app.Travel.Routes.AddStop(Star);
        Assert.Empty(Set());
        app.Time.Advance(3);
        Assert.Equal(["true&destination_id=30002813", "false&destination_id=30002817"], Set());
        Assert.Equal($"Set in game for {FakeLogs.Pilot}", app.Panel<RouteViewModel>("route").News);
        Assert.All(_web.Requests.Where(request => request.Method == "POST" && request.Address.Contains("/ui/", StringComparison.Ordinal)), request => Assert.StartsWith("Bearer ", request.Headers["Authorization"], StringComparison.Ordinal));

        // The game cannot clear a route, but setting one to the character's own location has the same effect.
        app.Travel.Routes.Clear();
        app.Time.Advance(3);
        Assert.Equal("true&destination_id=30000142", Set()[^1]);
        Assert.Equal($"Cleared in game for {FakeLogs.Pilot}", app.Travel.Game.RouteNews);
        int before = Set().Length;
        app.Panel<RouteViewModel>("route").InGame = false;
        app.Travel.Routes.SetDestination(Tama);
        app.Time.Advance(3);
        Assert.Equal(before, Set().Length);
        app.Panel<RouteViewModel>("route").SetInGameCommand.Execute(null);
        app.Time.Advance(1);
        Assert.Equal(before + 1, Set().Length);
    }

    [Fact]
    public void Many_quick_changes_are_one_for_the_game()
    {
        var app = SignedIn(Waypoints);
        for (int i = 0; i < 25; i++)
        {
            app.Travel.Routes.SetDestination(i % 2 == 0 ? Tama : Star);
        }

        app.Time.Advance(3);
        Assert.Equal(["true&destination_id=30002813"], Set());
    }

    [Fact]
    public void Another_way_is_set_too_but_not_what_is_only_a_plan()
    {
        var app = SignedIn(Waypoints);
        _web.Put($"destination_id={First}", "", HttpStatusCode.NoContent);
        app.Travel.Routes.Learn([new(Jita, Delve, First)]);
        app.Travel.Routes.SetDestination(Delve);
        app.Time.Advance(3);
        Assert.Equal([$"true&destination_id={First}", $"false&destination_id={Delve.Value}"], Set());
        app.Panel<RouteViewModel>("route").Animate = false;
        app.Panel<RouteViewModel>("route").Turnur = true; // this does not change the route
        app.Time.Advance(3);
        Assert.Equal(2, Set().Length);
        app.Panel<ConnectionsViewModel>("connections").Bridges[0].IsOn = false;
        app.Time.Advance(3);
        Assert.Equal($"true&destination_id={Delve.Value}", Assert.Single(Set().Skip(2)));

        app.Travel.Routes.StartAt(Star);
        app.Travel.Routes.SetDestination(Tama);
        app.Time.Advance(3);
        Assert.Equal(3, Set().Length);
        Assert.StartsWith($"Not set in game for {FakeLogs.Pilot}, because", app.Travel.Game.RouteNews, StringComparison.Ordinal);
        app.Travel.Routes.Clear();
        app.Time.Advance(3);
        Assert.Equal(3, Set().Length);
    }

    [Fact]
    public void A_bridge_that_changes_hands_changes_the_route_in_the_game()
    {
        _web.Put("/characters/affiliation", $$"""[{"character_id":{{FakeLogs.PilotId}},"corporation_id":98000001,"alliance_id":99000001}]""");
        var app = SignedIn(Waypoints);
        _web.Put($"destination_id={First}", "", HttpStatusCode.NoContent);
        _web.Put($"destination_id={Hed.Value}", "", HttpStatusCode.NoContent);
        app.Travel.Routes.Learn([new(Delve, Hed, First)]);
        app.Time.Advance(2);
        app.Travel.Routes.SetDestination(Delve);
        app.Travel.Routes.AddStop(Hed);
        app.Time.Advance(3);
        Assert.Contains($"false&destination_id={First}", Set());
        int before = Set().Length;

        _web.Put("/sovereignty/systems", """{"solar_systems":[]}""");
        app.Time.Advance(700);
        Assert.Equal([$"true&destination_id={Delve.Value}", $"false&destination_id={Hed.Value}"], Set().Skip(before));
    }

    [Fact]
    public void One_bad_waypoint_does_not_stop_the_others()
    {
        var app = SignedIn(Waypoints);
        _web.Put($"destination_id={First}", """{"error":"No such structure"}""", HttpStatusCode.NotFound);
        app.Travel.Routes.Learn([new(Jita, Delve, First)]);
        app.Travel.Routes.SetDestination(Delve);
        app.Time.Advance(3);
        Assert.Equal([$"true&destination_id={First}", $"true&destination_id={Delve.Value}"], Set());
        Assert.StartsWith($"Set in game for {FakeLogs.Pilot}, but without 1 waypoints: ", app.Travel.Game.RouteNews, StringComparison.Ordinal);
    }

    [Fact]
    public void What_leads_out_of_a_system_is_said_there()
    {
        var app = new TestApp(web: _web);
        app.Time.Advance(2);
        app.Travel.Routes.Learn([new(Delve, Hed, First)]);
        app.Navigation.Select(Delve);
        var news = app.Panel<DetailsViewModel>("details").News.All;
        Assert.Contains(new Fact(Strings.ShipAnsiblex, "» HED-GP"), news);
        Assert.StartsWith("» Thera\nSignature in Thera: ", news.Single(fact => fact.Label == Strings.HoleHere).Value, StringComparison.Ordinal);
        app.Panel<ConnectionsViewModel>("connections").ClearCommand.Execute(null);
        Assert.DoesNotContain(app.Panel<DetailsViewModel>("details").News.All, fact => fact.Label == Strings.ShipAnsiblex);
    }

    [Fact]
    public void All_characters_get_the_way_from_where_they_are()
    {
        var app = SignedIn(Waypoints);
        app.Travel.Routes.SetDestination(Star, all: true);
        app.Time.Advance(3);
        Assert.Equal(2, Set().Length);
        Assert.Equal(2, _web.Requests.Where(request => request.Address.Contains("/ui/", StringComparison.Ordinal)).Select(request => request.Headers["Authorization"]).Distinct().Count());
    }

    [Fact]
    public void Only_the_chosen_characters_get_it_and_each_has_an_answer()
    {
        var app = SignedIn(Waypoints);
        _web.Put($"destination_id={Star.Value}", _ => _web.Requests[^1].Headers["Authorization"] == _web.Requests.First(request => request.Address.Contains($"/{FakeLogs.OtherId}/", StringComparison.Ordinal)).Headers["Authorization"]
            ? FakeWeb.Answer("""{"error":"Character is offline"}""", HttpStatusCode.Forbidden) : FakeWeb.Answer("", HttpStatusCode.NoContent));
        app.Navigation.Select(Star);
        app.Panel<DetailsViewModel>("details").Actions.ChooseCharactersCommand.Execute(null);
        var panel = app.Panel<RouteViewModel>("route");
        var choice = panel.Recipients;
        Assert.Equal((true, true, false, false), (choice.IsOpen, choice.HasSeveral, choice.SetDestinationCommand.CanExecute(null), choice.ClearCommand.CanExecute(null)));

        choice.Items.Single(item => item.Name == FakeLogs.Other).IsPicked = true;
        choice.SetDestinationCommand.Execute(null);
        app.Time.Advance(3);
        Assert.Single(Set());
        Assert.False(panel.HasStops); // the active character was not chosen
        Assert.Contains("Character is offline", Item(FakeLogs.Other).Game, StringComparison.Ordinal);
        Assert.Equal((null, null), (Item(FakeLogs.Pilot).Destination, Item(FakeLogs.Pilot).Game));

        Item(FakeLogs.Pilot).IsPicked = true;
        choice.SetDestinationCommand.Execute(null);
        app.Time.Advance(3);
        Assert.StartsWith($"To {app.Maps.Name(Star)} · Jumps: ", Item(FakeLogs.Pilot).Destination, StringComparison.Ordinal);
        Assert.Equal($"Set in game for {FakeLogs.Pilot}", Item(FakeLogs.Pilot).Game);
        Assert.Null(panel.News); // the list already says it
        choice.IsOpen = false;
        string[] news = panel.News!.Split('\n');
        choice.IsOpen = true;
        Assert.Equal((2, true, true), (news.Length, news.Contains(Item(FakeLogs.Pilot).Game), news.Contains(Item(FakeLogs.Other).Game)));

        panel.InGame = false;
        choice.ClearCommand.Execute(null);
        Assert.Equal((null, null, null), (Item(FakeLogs.Pilot).Destination, Item(FakeLogs.Other).Destination, app.Travel.Game.RouteNews));
        Assert.Equal($"Routes are not sent to the game: {Strings.ReasonTurnedOff}", Item(FakeLogs.Pilot).Game);

        RecipientItem Item(string name) => choice.Items.Single(item => item.Name == name);
    }

    [Fact]
    public void Who_cannot_get_it_in_the_game_is_told_before_and_after()
    {
        using var session = new LiveSession();
        var app = session.App;
        app.Navigation.Select(Star);
        app.Travel.Recipients.IsOpen = true;
        var choice = app.Panel<RouteViewModel>("route").Recipients;
        Assert.All(choice.Items, item => Assert.StartsWith("Routes are not sent to the game: ", item.Game, StringComparison.Ordinal));

        app = SignedIn(Search);
        app.Travel.Recipients.IsOpen = true;
        Assert.All(app.Panel<RouteViewModel>("route").Recipients.Items, item => Assert.Equal($"Routes are not sent to the game: {Strings.ReasonNotAllowed}", item.Game));
        app.Travel.Routes.SetDestination(Star, all: true);
        app.Time.Advance(3);
        Assert.Empty(Set());
        Assert.Equal(new[] { FakeLogs.Pilot, FakeLogs.Other }.Select(name => $"Not set in game for {name}: {Strings.ReasonNotAllowed}").Order(), app.Travel.Game.RouteNews!.Split('\n').Order());
    }

    [Fact]
    public void Who_did_not_allow_it_or_is_refused_is_told()
    {
        var app = SignedIn(Search);
        app.Travel.Routes.SetDestination(Tama);
        app.Time.Advance(3);
        Assert.Empty(Set());
        Assert.Equal((true, false), (app.Panel<RouteViewModel>("route").CannotSetInGame, app.Panel<RouteViewModel>("route").CanSetInGame));

        app = SignedIn(Waypoints);
        _web.Put($"destination_id={Tama.Value}", """{"error":"Character is offline"}""", HttpStatusCode.Forbidden);
        app.Travel.Routes.SetDestination(Tama);
        app.Time.Advance(3);
        Assert.StartsWith($"Not set in game for {FakeLogs.Pilot}: ", app.Travel.Game.RouteNews, StringComparison.Ordinal);
        Assert.Contains("Character is offline", app.Travel.Game.RouteNews, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Bridges_are_found_through_a_signed_in_character()
    {
        foreach (long id in new[] { FakeLogs.PilotId, FakeLogs.OtherId })
        {
            _web.Put($"/characters/{id}/search?categories=structure&search= » &strict=false", $$"""{"structure":[{{First}},{{Second}},3,4]}""");
        }

        _web.Put($"/universe/structures/{First}", """{"name":"1DQ1-A » HED-GP - Example","owner_id":98000001,"solar_system_id":30004759,"type_id":35841,"position":{"x":1,"y":1,"z":1}}""");
        _web.Put($"/universe/structures/{Second}", """{"name":"HED-GP » 1DQ1-A - Example","owner_id":98000001,"solar_system_id":30001161,"type_id":35841}""");
        _web.Put("/universe/structures/3", """{"name":"Tama » Jita - a castle","owner_id":98000001,"solar_system_id":30002813,"type_id":35834}""");
        _web.Put("/universe/structures/4", """{"error":"Forbidden"}""", HttpStatusCode.Forbidden);
        var app = SignedIn(Search, Read);
        var panel = app.Panel<ConnectionsViewModel>("connections");
        Assert.True(panel.CanSearch);
        await panel.SearchCommand.ExecuteAsync(null);
        Assert.Equal(new JumpBridge(Delve, Hed, First, Second), Assert.Single(app.Travel.Routes.Bridges));
        Assert.Equal("Bridge ends found: 2. New or changed bridges: 1. Could not be read: 1.", panel.SearchNews);
        Assert.Equal((true, false), (panel.CanSearch, panel.CannotSearch));

        // Answers that arrive are kept even if another request fails.
        _web.Put($"/universe/structures/{First}", "", HttpStatusCode.BadGateway);
        app = SignedIn(Search, Read);
        await app.Travel.Game.SearchAsync();
        Assert.Equal(new JumpBridge(Delve, Hed, null, Second), Assert.Single(app.Travel.Routes.Bridges) is var bridge && bridge.A == Delve ? bridge : new JumpBridge(bridge.B, bridge.A, bridge.AtB, bridge.AtA));
        Assert.Contains("502", app.Travel.Game.SearchNews, StringComparison.Ordinal);
    }

    /// <summary>The waypoints that were set, without the part that is the same for all of them.</summary>
    private string[] Set() => [.. _web.Requests.Where(request => request.Address.Contains("/ui/autopilot/waypoint", StringComparison.Ordinal)).Select(request => request.Address.Split("clear_other_waypoints=")[1])];

    /// <summary>One character online in Jita and one in Tama, both with some permissions.</summary>
    private TestApp SignedIn(params string[] scopes)
    {
        var store = new FakeTokenStore();
        foreach (var (id, i) in new[] { (FakeLogs.PilotId, 1), (FakeLogs.OtherId, 2) })
        {
            store.Tokens[new(id)] = $"refresh-{i}";
            _web.Put($"/characters/{id}/online", """{"online":true}""");
            _web.Put($"/characters/{id}/location", $$"""{"solar_system_id":{{(i == 1 ? Jita : new SystemId(30000144)).Value}} }""");
        }

        foreach (var system in new[] { Jita, Tama, Star, Delve })
        {
            _web.Put($"destination_id={system.Value}", "", HttpStatusCode.NoContent);
        }

        var eve = new FakeSso(_web, new ManualTime()) { Allowed = $"[{string.Join(',', new[] { FakeSso.Location, FakeSso.Online }.Concat(scopes).Select(scope => $"\"{scope}\""))}]" };
        eve.Know(("refresh-1", FakeLogs.PilotId, FakeLogs.Pilot), ("refresh-2", FakeLogs.OtherId, FakeLogs.Other));
        var app = new TestApp(new AppSettings { SignIn = new SignInSettings(FakeSso.Client, false, [new(FakeLogs.PilotId, FakeLogs.Pilot, FakeSso.Client), new(FakeLogs.OtherId, FakeLogs.Other, FakeSso.Client)]) }, web: _web, tokens: store);
        app.Time.Advance(2);
        app.Live.Activate(FakeLogs.Pilot);
        return app;
    }
}
