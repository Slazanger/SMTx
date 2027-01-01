using System.Collections.Immutable;
using SMTx.App.Characters;
using SMTx.App.Live;
using SMTx.App.Maps;
using SMTx.App.Settings;
using SMTx.Core.Maps;
using SMTx.Core.Routes;
using SMTx.Map;

namespace SMTx.App.Travel;

/// <summary>Everything about travelling from one system to another, and how the maps show it. It outlives the shell. Use it on the UI thread.</summary>
public sealed class TravelService : IDisposable
{
    private readonly MapWorkspace _maps;
    private readonly SettingsService _settings;
    private TravelMarks _marks = TravelMarks.None;

    /// <param name="onUiThread">Queues an action to run on the UI thread.</param>
    public TravelService(MapWorkspace maps, LiveData live, WorldData world, LiveSituation situation, SignInService signIn, SettingsService settings, TimeProvider time, Action<Action> onUiThread)
    {
        (_maps, _settings) = (maps, settings);
        Routes = new RouteService(maps.Data, live, world, situation, settings);
        Jumps = new JumpService(maps.Data, live, Routes, settings);
        Game = new GameRoutes(maps.Data, world, Routes, signIn, time, onUiThread);
        Routes.Changed += Show;
        Jumps.Changed += Show;
        Show();
    }

    /// <summary>A route or something else related to travel has changed.</summary>
    public event Action? Changed;

    public RouteService Routes { get; }

    public JumpService Jumps { get; }

    public GameRoutes Game { get; }

    public Recipients Recipients { get; } = new();

    /// <summary>Systems with a beacon that the player's ships can jump to.</summary>
    public ImmutableArray<SystemId> Beacons => [.. (_settings.Current.Travel.Beacons ?? []).Select(id => new SystemId(id)).Where(id => _maps.Data.Find(id) is not null)];

    /// <summary>What a map for one character shows: their route, and the things shown for everybody. Nothing on it is animated, so that the map can rest.</summary>
    /// <param name="character">Null for the active character.</param>
    /// <param name="before">What was shown before. Parts that have not changed are reused.</param>
    public TravelMarks MarksOf(string? character, TravelMarks before)
    {
        var route = RouteOf(character);
        return _marks with
        {
            Route = Keep(before.Route, Lines(route)),
            Stops = Keep(before.Stops, StopsOf(route)),
            Bridges = Keep(before.Bridges, BridgesFor(character ?? Routes.Traveller)),
            Reach = [],
            Origins = [],
            Jumps = [],
            Others = [],
            MovesRoute = false,
            MovesBridges = false,
        };
    }

    /// <summary>The route of a character. Null for the active character.</summary>
    public Route RouteOf(string? character) => character is null || character == Routes.Traveller ? Routes.Route : Routes.Find(character);

    public void SetBeacons(IEnumerable<SystemId> systems)
    {
        int[] ids = [.. systems.Select(system => system.Value).Distinct()];
        Routes.ChangeSettings(s => s with { Beacons = ids.Length > 0 ? ids : null });
    }

    public void Dispose()
    {
        Game.Dispose();
        Jumps.Dispose();
        Routes.Dispose();
    }

    private void Show()
    {
        var (s, layers, now) = (Routes.Settings, Routes.Layers, _marks);
        var marks = new TravelMarks
        {
            Route = Keep(now.Route, Lines(Routes.Route)),
            Stops = Keep(now.Stops, StopsOf(Routes.Route)),
            Bridges = Keep(now.Bridges, BridgesFor(Routes.Traveller)),
            Gateways = Keep(now.Gateways,
            [
                .. (layers.Holes ? Routes.Holes : []).Select(hole => new GatewayMark(hole.System, hole.Hub == RouteFinder.Thera ? GatewayKind.Thera : GatewayKind.Turnur)).Distinct()
                    .Where(mark => _maps.Data.Find(mark.System) is not null),
                .. (layers.Beacons ? Beacons : []).Select(system => new GatewayMark(system, GatewayKind.Cyno)),
            ]),
            Reach = Keep(now.Reach, [.. Jumps.Reach.Select(found => new ReachMark(found.System, found.Count >= Math.Min(Jumps.AllOrigins.Length, 2)))]),
            Origins = Keep(now.Origins, Jumps.AllOrigins),
            Jumps = Keep(now.Jumps, Jumps.Route.Jumps > 0 ? [.. Jumps.Route.Steps.Select(step => step.System)] : []),
            Others = Keep(now.Others, Jumps.Others),
            MovesRoute = s.AnimateRoute,
            MovesBridges = s.AnimateBridges,
        };
        if (marks != now)
        {
            _marks = marks;
            _maps.Show(marks);
        }

        Changed?.Invoke();
    }

    private ImmutableArray<BridgeMark> BridgesFor(string? character)
    {
        var rights = Routes.RightsOf(character);
        return Routes.Layers.Bridges ? [.. Routes.Bridges.Select(bridge => new BridgeMark(bridge.A, bridge.B, bridge.IsOff || rights.Refuses(bridge)))] : [];
    }

    private static ImmutableArray<SystemId> StopsOf(Route route) => [.. route.Steps.Skip(1).Where(step => step.IsStop).Select(step => step.System)];

    /// <summary>The route as lines on the map. Thera is not on the map, so its two wormholes are drawn as one line.</summary>
    private ImmutableArray<RouteLine> Lines(Route route)
    {
        var lines = ImmutableArray.CreateBuilder<RouteLine>();
        SystemId? from = null;
        bool isGate = true;
        foreach (var step in route.Steps)
        {
            isGate &= step.By is null or { Kind: LinkKind.Stargate };
            if (_maps.Data.Find(step.System) is not null)
            {
                if (from is { } before)
                {
                    lines.Add(new RouteLine(before, step.System, isGate));
                }

                (from, isGate) = (step.System, true);
            }
        }

        return lines.ToImmutable();
    }

    // The map only rebuilds a layer when it gets a different array.
    private static ImmutableArray<T> Keep<T>(ImmutableArray<T> before, ImmutableArray<T> now) => before.SequenceEqual(now) ? before : now;
}
