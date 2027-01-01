using SMTx.Core.Kills;
using SMTx.Core.Maps;
using SMTx.Core.Routes;
using SMTx.Tests.Shared;

namespace SMTx.Core.Tests.Routes;

public sealed class RouteAheadTests
{
    private static readonly MapData Map = ShippedMap.Load();
    private static readonly SystemId Jita = new(30000142), Tama = new(30002813), Dodixie = new(30002659);

    [Fact]
    public void Says_after_how_many_jumps_the_danger_comes()
    {
        var route = new RouteFinder(Map).Plan(Jita, [Tama, Dodixie], RouteRules.Default with { Mode = RouteMode.Shortest });
        var dangers = RouteDangers.Create(KillPicture.Empty, [Tama]);

        var ahead = RouteAhead.Of(route, dangers);

        // The ship's current system is not part of the route ahead.
        Assert.Equal(route.Jumps, ahead.Steps.Length);
        Assert.DoesNotContain(ahead.Steps, step => step.System == Jita);
        int first = Assert.NotNull(ahead.FirstDanger);
        Assert.Equal((Tama, DangerLevel.High, true), (ahead.Steps[first - 1].System, ahead.Steps[first - 1].Level, ahead.Steps[first - 1].IsStop));
        Assert.All(ahead.Steps.Take(first - 1), step => Assert.Equal(DangerLevel.None, step.Level));
        Assert.Equal(ahead, RouteAhead.Of(route, dangers));
    }

    [Theory]
    [InlineData(DangerKinds.None, DangerLevel.None)]
    [InlineData(DangerKinds.CampNearby, DangerLevel.Some)]
    [InlineData(DangerKinds.Camp, DangerLevel.High)]
    [InlineData(DangerKinds.CampNearby | DangerKinds.Kills, DangerLevel.High)]
    [InlineData(DangerKinds.Hostiles, DangerLevel.High)]
    [InlineData(DangerKinds.Gang, DangerLevel.High)]
    public void A_camp_at_another_gate_is_less_of_a_danger(DangerKinds kinds, DangerLevel level) =>
        Assert.Equal(level, new AheadStep(Jita, default, new Danger(kinds, 0, 0), false).Level);

    [Fact]
    public void A_lesser_danger_is_said_if_there_is_nothing_worse()
    {
        AheadStep safe = new(Jita, default, default, false), camp = safe with { Danger = new(DangerKinds.CampNearby, 0, 0) }, gang = safe with { Danger = new(DangerKinds.Gang, 0, 0) };
        Assert.Equal(2, new RouteAhead([safe, camp]).FirstDanger);
        Assert.Equal(3, new RouteAhead([safe, camp, gang]).FirstDanger);
        Assert.Null(new RouteAhead([safe]).FirstDanger);
    }

    [Fact]
    public void No_route_has_nothing_ahead() => Assert.Null(RouteAhead.None.FirstDanger);
}
