using System.Collections.Immutable;
using SMTx.App.Characters;
using SMTx.App.Live;
using SMTx.App.Maps;
using SMTx.App.Settings;
using SMTx.Core.Maps;
using SMTx.Core.Routes;
using SMTx.Map;

namespace SMTx.App.Travel;

/// <summary>Everything about getting from one place to another, and what maps show of it. It outlives the shell. Use it on the UI thread.</summary>
public sealed class TravelService : IDisposable
{
    private readonly MapWorkspace _maps;
    private readonly SettingsService _settings;
    private TravelMarks _marks = TravelMarks.None;

    /// <param name="onUiThread">Runs something on the UI thread, soon.</param>
    public TravelService(MapWorkspace maps, LiveData live, WorldData world, Situation situation, SignInService signIn, SettingsService settings, TimeProvider time, Action<Action> onUiThread)
    {
        (_maps, _settings) = (maps, settings);
        Routes = new RouteService(maps.Data, live, world, situation, settings);
        Jumps = new JumpService(maps.Data, live, Routes, settings);
        Game = new GameRoutes(maps.Data, world, Routes, signIn, time, onUiThread);
        Routes.Changed += Show;
        Jumps.Changed += Show;
        Show();
    }

    public RouteService Routes { get; }

    public JumpService Jumps { get; }

    public GameRoutes Game { get; }

    /// <summary>Systems with a beacon that the player's ships can jump to.</summary>
    public ImmutableArray<SystemId> Beacons => [.. (_settings.Current.Travel?.Beacons ?? []).Select(id => new SystemId(id)).Where(id => _maps.Data.Find(id) is not null)];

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
        var (s, now) = (Routes.Settings, _marks);
        var marks = new TravelMarks
        {
            Route = Keep(now.Route, Lines()),
            Stops = Keep(now.Stops, [.. Routes.Route.Steps.Skip(1).Where(step => step.IsStop).Select(step => step.System)]),
            Bridges = Keep(now.Bridges, s.ShowBridges ? [.. Routes.Bridges.Select(bridge => new BridgeMark(bridge.A, bridge.B, bridge.IsOff))] : []),
            Gateways = Keep(now.Gateways,
            [
                .. (s.ShowHoles ? Routes.Holes : []).Select(hole => new GatewayMark(hole.System, hole.Hub == RouteFinder.Thera ? GatewayKind.Thera : GatewayKind.Turnur)).Distinct()
                    .Where(mark => _maps.Data.Find(mark.System) is not null),
                .. (s.ShowBeacons ? Beacons : []).Select(system => new GatewayMark(system, GatewayKind.Cyno)),
            ]),
            Reach = Keep(now.Reach, [.. Jumps.Reach.Select(found => new ReachMark(found.System, found.Count >= Math.Min(Jumps.AllOrigins.Length, 2)))]),
            Origins = Keep(now.Origins, Jumps.AllOrigins),
            Jumps = Keep(now.Jumps, Jumps.Route.Jumps > 0 ? [.. Jumps.Route.Steps.Select(step => step.System)] : []),
            MovesRoute = s.AnimateRoute,
            MovesBridges = s.AnimateBridges,
        };
        if (marks != now)
        {
            _marks = marks;
            _maps.Show(marks);
        }
    }

    /// <summary>The route as lines on the map. Thera is not there, so its two wormholes are one line.</summary>
    private ImmutableArray<RouteLine> Lines()
    {
        var lines = ImmutableArray.CreateBuilder<RouteLine>();
        SystemId? from = null;
        bool isGate = true;
        foreach (var step in Routes.Route.Steps)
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

    // The map makes a layer again only when its array is another.
    private static ImmutableArray<T> Keep<T>(ImmutableArray<T> before, ImmutableArray<T> now) => before.SequenceEqual(now) ? before : now;
}
