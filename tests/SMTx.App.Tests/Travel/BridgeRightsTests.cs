using SMTx.App.Details;
using SMTx.App.Overlay;
using SMTx.App.Resources;
using SMTx.App.Tests.Live;
using SMTx.App.Tests.World;
using SMTx.App.Travel;
using SMTx.Core.Maps;
using SMTx.Core.Routes;
using SMTx.Tests.Shared;

namespace SMTx.App.Tests.Travel;

/// <summary>Two characters from two alliances, known only from their logs, in a system held by the first one's alliance.</summary>
public sealed class BridgeRightsTests : IDisposable
{
    private const string Both = """[{"character_id":90000001,"corporation_id":98000001,"alliance_id":99000001},{"character_id":90000002,"corporation_id":98000002,"alliance_id":99000002}]""";
    private static readonly SystemId Delve = FakeNewEden.Claimed, Hed = new(30001161);
    private readonly FakeWeb _web = FakeNewEden.Make();
    private readonly LiveSession _session;

    public BridgeRightsTests()
    {
        _web.Put("/characters/affiliation", Both);
        _session = new LiveSession(_web);
        _session.Local.Arrive("1DQ1-A");
        _session.SecondLocal.Arrive("1DQ1-A");
        _session.App.Time.Advance(1);
        _session.Live.Activate(FakeLogs.Pilot);
    }

    private TestApp App => _session.App;

    private RouteService Routes => App.Travel.Routes;

    public void Dispose() => _session.Dispose();

    [Fact]
    public void Each_character_only_travels_over_the_bridges_of_its_alliance()
    {
        LearnAndGo();
        Assert.Equal((1, true), (Routes.Find(FakeLogs.Pilot).Jumps, Routes.Find(FakeLogs.Other).Jumps > 5));
        Assert.Equal(1, Routes.Route.Jumps);
        Assert.False(Assert.Single(App.Maps.Map("map").Travel.Bridges).IsOff);
        var (route, list) = (App.Panel<RouteViewModel>("route"), App.Panel<ConnectionsViewModel>("connections"));
        Assert.Equal((null, Strings.ByBridge), (route.BridgeNote, route.Steps[1].Text));
        Assert.Contains($"{FakeLogs.Pilot} may only use it from 1DQ1-A", list.Bridges[0].Note, StringComparison.Ordinal);

        _session.Live.Activate(FakeLogs.Other);
        Assert.True(Routes.Route.Jumps > 5);
        Assert.True(Assert.Single(App.Maps.Map("map").Travel.Bridges).IsOff);
        Assert.Contains($"Jump bridges left out of the route: 1 of 1. {FakeLogs.Other} cannot use them, because their alliance does not hold the systems.", route.BridgeNote, StringComparison.Ordinal);
        Assert.Contains($"{FakeLogs.Other} may not use it", list.Bridges[0].Note, StringComparison.Ordinal);
        App.Navigation.Select(Delve);
        Assert.Contains(new Fact(Strings.ShipAnsiblex, $"» HED-GP ({FakeLogs.Other} may not use it)"), App.Panel<DetailsViewModel>("details").News.All);

        // The player's own switch is separate, and none of this is saved.
        Assert.False(Routes.Bridges[0].IsOff);
    }

    [Fact]
    public void An_overlay_shows_the_bridges_of_its_own_character()
    {
        LearnAndGo();
        App.Overlays!.Show(FakeLogs.Other);
        var model = App.OverlayHost.Only.Model;
        Assert.True(model.Navigator!.Travel.Bridges.Single().IsOff);
        Assert.False(App.Maps.Map("map").Travel.Bridges.Single().IsOff);
        Assert.True(App.Travel.RouteOf(FakeLogs.Other).Jumps > 5);
    }

    [Fact]
    public void The_way_changes_with_the_holder_of_the_system()
    {
        LearnAndGo();
        var changed = new List<string>();
        Routes.RouteChanged += who => changed.AddRange(who);
        _web.Put("/sovereignty/systems", """{"solar_systems":[{"solar_system_id":30004759,"claim":{"alliance":{"alliance_id":99000002,"corporation_id":98000002,"is_capital_system":false}}}]}""");
        App.Time.Advance(700);
        Assert.Equal([FakeLogs.Pilot, FakeLogs.Other], changed.Order(StringComparer.Ordinal));
        Assert.Equal((true, 1), (Routes.Find(FakeLogs.Pilot).Jumps > 5, Routes.Find(FakeLogs.Other).Jumps));

        // Receiving the same data again does not count as a change.
        App.Time.Advance(700);
        Assert.Equal(2, changed.Count);
    }

    [Fact]
    public void What_is_not_known_is_used_and_said()
    {
        _web.Put("/characters/affiliation", "", System.Net.HttpStatusCode.BadGateway);
        LearnAndGo();
        Assert.Equal((1, 1), (Routes.Find(FakeLogs.Pilot).Jumps, Routes.Find(FakeLogs.Other).Jumps));
        Assert.Contains($"unknown whether {FakeLogs.Pilot} may use it", App.Panel<RouteViewModel>("route").Steps[1].Text, StringComparison.Ordinal);
        Assert.False(App.Maps.Map("map").Travel.Bridges.Single().IsOff);

        _web.Put("/characters/affiliation", Both);
        App.Time.Advance(60);
        Assert.True(Routes.Find(FakeLogs.Other).Jumps > 5);
    }

    [Fact]
    public void Nobody_is_asked_about_without_jump_bridges()
    {
        App.Time.Advance(10);
        Assert.Equal(0, _web.Count("/characters/affiliation"));
        LearnAndGo();
        Assert.Equal(1, _web.Count("/characters/affiliation"));
        Assert.Equal("[90000001,90000002]", _web.Requests.Last(request => request.Address.EndsWith("/affiliation", StringComparison.Ordinal)).Body);
    }

    private void LearnAndGo()
    {
        Routes.Learn([new(Delve, Hed, 1040000000001)]);
        App.Time.Advance(2);
        Routes.SetDestination(Hed, all: true);
    }
}
