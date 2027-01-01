using System.Collections.Frozen;
using System.Collections.Immutable;
using SMTx.Core.Kills;
using SMTx.Core.Maps;
using SMTx.Core.Routes;
using SMTx.Tests.Shared;
using static SMTx.Core.Tests.Routes.SmtRoutes;

namespace SMTx.Core.Tests.Routes;

public sealed class RouteFinderTests
{
    private static readonly MapData Map = ShippedMap.Load();
    private static readonly RouteFinder Finder = new(Map);
    private static readonly SystemId Jita = Id("Jita"), Perimeter = Id("Perimeter"), Amarr = Id("Amarr"), Tama = Id("Tama"), Nourvukaiken = Id("Nourvukaiken"), Amamake = Id("Amamake");

    [Fact]
    public void Gate_routes_are_the_same_as_in_SMT()
    {
        var different = Of("gate").Where(route => route.Extra == "none")
            .Where(route => !PathOf(Finder.Plan(route.From, [route.To], RouteRules.Default with { Mode = Enum.Parse<RouteMode>(route.Option) })).SequenceEqual(route.Path));
        Assert.Empty(different.Select(route => route.Text));
    }

    [Fact]
    public void Routes_over_jump_bridges_are_the_same_as_in_SMT()
    {
        foreach (var route in Of("gate").Where(route => route.Extra.StartsWith("Ansiblex", StringComparison.Ordinal)))
        {
            var links = route.Extra["Ansiblex ".Length..].Split(", ").Select(pair => pair.Split(' ')).SelectMany(pair => BothWays(Id(pair[0]), Id(pair[1]), LinkKind.Ansiblex));
            var found = Finder.Plan(route.From, [route.To], RouteRules.Default with { Mode = Enum.Parse<RouteMode>(route.Option), Links = [.. links] });
            Assert.Equal(route.Path, PathOf(found));
        }
    }

    [Fact]
    public void Routes_over_Turnur_are_the_same_as_in_SMT()
    {
        foreach (var route in Of("gate").Where(route => route.Extra.StartsWith("Turnur", StringComparison.Ordinal)))
        {
            var found = Finder.Plan(route.From, [route.To], RouteRules.Default with { Mode = Enum.Parse<RouteMode>(route.Option), Links = [.. Holes(RouteFinder.Turnur, LinkKind.Turnur, route.Extra)] });
            Assert.Equal(route.Path, PathOf(found));
        }
    }

    /// <summary>SMT connects the systems with a wormhole to Thera directly, as one jump. Here Thera is a system on the route, so it takes two jumps, as in the
    /// game.</summary>
    [Fact]
    public void Routes_over_Thera_lead_through_Thera()
    {
        var links = Holes(RouteFinder.Thera, LinkKind.Thera, "Thera Tama 1DQ1-A Amamake").ToArray();
        foreach (var route in Of("gate").Where(route => route.Extra.StartsWith("Thera", StringComparison.Ordinal) && route.Option == "Shortest"))
        {
            var found = Finder.Plan(route.From, [route.To], RouteRules.Default with { Links = links });
            Assert.Equal(route.Path, PathOf(found).Where(system => system != RouteFinder.Thera));
        }

        Assert.Equal([Tama, RouteFinder.Thera, Amamake], Finder.Plan(Tama, [Amamake], RouteRules.Default with { Links = links }).Steps.Select(step => step.System));
    }

    /// <summary>SMT connects the four systems around Zarzakh directly. In the game, anyone who enters can only leave through the same gate for six hours.</summary>
    [Fact]
    public void Zarzakh_is_only_a_way_if_the_player_says_so()
    {
        var (turnur, alsavoinon) = (Id("Turnur"), Id("Alsavoinon"));
        Assert.DoesNotContain(RouteFinder.Zarzakh, Finder.Plan(turnur, [alsavoinon], RouteRules.Default).Steps.Select(step => step.System));
        Assert.Equal([turnur, RouteFinder.Zarzakh, alsavoinon], Finder.Plan(turnur, [alsavoinon], RouteRules.Default with { ThroughZarzakh = true }).Steps.Select(step => step.System));
        Assert.Equal(1, Finder.Plan(turnur, [RouteFinder.Zarzakh], RouteRules.Default).Jumps);
        Assert.Equal(1, Finder.Plan(RouteFinder.Zarzakh, [alsavoinon], RouteRules.Default).Jumps);
    }

    [Fact]
    public void A_route_comes_through_every_stop_in_order()
    {
        var route = Finder.Plan(Jita, [Perimeter, Jita, Tama], RouteRules.Default);
        Assert.Equal([Perimeter, Jita, Tama], route.Steps.Where(step => step.IsStop).Select(step => step.System));
        Assert.Equal((6, null), (route.Jumps, route.Unreachable));
        Assert.Equal(route.Steps.Skip(1).Select(step => step.By!.Value.From), route.Steps.SkipLast(1).Select(step => step.System));

        // A waypoint where the ship already is adds no jumps.
        Assert.Equal(1, Finder.Plan(Jita, [Jita, Perimeter], RouteRules.Default).Jumps);
    }

    [Fact]
    public void Says_which_stop_there_is_no_way_to()
    {
        var pochven = Map.Systems.First(system => Map[system.Region].Name.English == "Pochven").Id;
        var route = Finder.Plan(Jita, [Perimeter, pochven, Tama], RouteRules.Default);
        Assert.Equal((pochven, 1), (route.Unreachable!.Value, route.Jumps));
        Assert.Equal(pochven, Finder.Plan(Jita, [pochven], RouteRules.Default).Unreachable);
        Assert.Empty(Finder.Plan(new SystemId(31000001), [Jita], RouteRules.Default).Steps); // a wormhole system
        Assert.Equal(new SystemId(31000001), Finder.Plan(Jita, [new SystemId(31000001)], RouteRules.Default).Unreachable);
    }

    [Fact]
    public void Avoided_systems_are_only_entered_if_there_is_no_other_way()
    {
        var usual = Finder.Plan(Jita, [Amarr], RouteRules.Default);
        var avoided = usual.Steps.Skip(1).SkipLast(1).Select(step => step.System).ToHashSet();
        var around = Finder.Plan(Jita, [Amarr], RouteRules.Default with { Avoided = avoided });
        Assert.DoesNotContain(around.Steps, step => avoided.Contains(step.System));

        // A waypoint is entered even if it is avoided, and so is a system that cannot be bypassed.
        Assert.Equal(1, Finder.Plan(Jita, [Perimeter], RouteRules.Default with { Avoided = new HashSet<SystemId> { Perimeter, Jita } }).Jumps);
        var end = Map.Systems.First(system => Map.NeighboursOf(system.Id).Count() == 1 && Map.NeighboursOf(Map.NeighboursOf(system.Id).Single().Id).Count() > 1);
        var door = Map.NeighboursOf(end.Id).Single().Id;
        var beyond = Map.NeighboursOf(door).First(system => system.Id != end.Id).Id;
        Assert.Equal(2, Finder.Plan(beyond, [end.Id], RouteRules.Default with { Avoided = new HashSet<SystemId> { door } }).Jumps);
    }

    [Fact]
    public void A_safer_route_goes_around_a_camp_but_not_around_the_whole_world()
    {
        var usual = Finder.Plan(Jita, [Tama], RouteRules.Default);
        Assert.Equal(Nourvukaiken, usual.Steps[^2].System);
        var camp = new GateCamp(Tama, Nourvukaiken, 3, 5, DateTimeOffset.UnixEpoch, false, false);
        var dangers = RouteDangers.Create(KillPicture.Empty with { Camps = [camp] }, []);
        Assert.Equal((DangerKinds.Camp, 35), (dangers.Of(usual.Steps[^1].By!.Value).Kinds, dangers.WeightOf(usual)));

        var safer = Finder.Plan(Jita, [Tama], RouteRules.Default with { Dangers = dangers });
        Assert.NotEqual(Nourvukaiken, safer.Steps[^2].System);
        Assert.Equal((DangerKinds.CampNearby, 5), (dangers.Of(safer.Steps[^1].By!.Value).Kinds, dangers.WeightOf(safer)));
        Assert.True(safer.Jumps > usual.Jumps);

        // The campers can also be waiting on the other side of the same gate.
        Assert.Equal(DangerKinds.Camp, dangers.Of(new TravelLink(Tama, Nourvukaiken, LinkKind.Stargate)).Kinds & DangerKinds.Camp);
        Assert.Equal(DangerKinds.CampNearby, dangers.Of(new TravelLink(Nourvukaiken, Tama, LinkKind.Ansiblex)).Kinds);
    }

    [Fact]
    public void Dangers_add_up_and_a_few_kills_are_none()
    {
        var kills = KillPicture.Empty with
        {
            Systems = new Dictionary<SystemId, SystemKills> { [Jita] = new(4, 0, default), [Tama] = new(9, 3, default) }.ToFrozenDictionary(),
            Gangs = [new Gang([new(Jita, default), new(Tama, default)], 5, 3, default, null)],
        };
        var dangers = RouteDangers.Create(kills, [Tama, Tama]);
        Assert.Equal(new Danger(DangerKinds.Gang | DangerKinds.Hostiles | DangerKinds.Kills, 42, 12), dangers.Of(Tama));
        Assert.Equal(new Danger(DangerKinds.None, 0, 4), dangers.Of(Jita));
        Assert.Equal(default, dangers.Of(Amarr));
    }

    private static IEnumerable<TravelLink> Holes(SystemId hub, LinkKind kind, string list) => list.Split(' ').Skip(1).SelectMany(name => BothWays(hub, Id(name), kind));

    private static TravelLink[] BothWays(SystemId a, SystemId b, LinkKind kind) => [new(a, b, kind), new(b, a, kind)];
}
