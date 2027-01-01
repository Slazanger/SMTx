using SMTx.Core.Maps;
using SMTx.Core.Routes;
using SMTx.Tests.Shared;
using static SMTx.Core.Tests.Routes.SmtRoutes;

namespace SMTx.Core.Tests.Routes;

public sealed class RouteTextTests
{
    private const long Bridge = 1040000000001;
    private static readonly MapData Map = ShippedMap.Load();
    private static readonly SystemId Jita = Id("Jita"), Tama = Id("Tama"), Delve = Id("1DQ1-A"), Next = Id("HED-GP");

    /// <summary>By gate to Tama, through Thera to 1DQ1-A, then over a bridge to HED-GP. 1DQ1-A is a waypoint with a bridge, and SMT leaves out its line.</summary>
    private static readonly Route Way = new RouteFinder(Map).Plan(Jita, [Tama, Delve, Next], RouteRules.Default with
    {
        Links =
        [
            new(Tama, RouteFinder.Thera, LinkKind.Thera), new(RouteFinder.Thera, Delve, LinkKind.Thera), new(Delve, Next, LinkKind.Ansiblex, Bridge),
        ],
    });

    [Fact]
    public void Writes_links_for_the_game() => Assert.Equal(
        """
        Waypoints
        ==============
        <url=showinfo:5//30002813>Tama</url>
        Wormhole: <url=showinfo:5//30002813>Tama » Thera</url>
        Wormhole: <url=showinfo:5//31000005>Thera » 1DQ1-A</url>
        <url=showinfo:5//30004759>1DQ1-A</url>
        Ansiblex: <url=showinfo:35841//1040000000001>1DQ1-A » HED-GP</url>
        <url=showinfo:5//30001161>HED-GP</url>

        """.ReplaceLineEndings("\n"), RouteText.InGame(Way, Map));

    [Fact]
    public void Sets_stops_and_what_the_autopilot_does_not_know()
    {
        Assert.Equal([Tama.Value, Delve.Value, Bridge, Next.Value], RouteText.GameWaypoints(Way));
        var all = RouteText.GameWaypoints(Way, everySystem: true);
        Assert.Equal(Way.Steps.Length - 1, all.Length); // without the start and Thera, but with the bridge, and nothing appears twice
        Assert.DoesNotContain(Jita.Value, all);
        Assert.DoesNotContain(RouteFinder.Thera.Value, all);
        Assert.Empty(RouteText.GameWaypoints(Route.None));
    }
}
