using System.Collections.Immutable;
using SMTx.App.Live;
using SMTx.Core.Maps;
using SMTx.Core.Routes;

namespace SMTx.App.Travel;

/// <summary>A jump bridge in its saved form.</summary>
public sealed record SavedBridge(int A, int B, long? AtA = null, long? AtB = null, bool Off = false);

/// <summary>The player's travel settings.</summary>
/// <param name="Bridges">Routes use the jump bridges.</param>
/// <param name="Thera">Routes use Thera's wormholes.</param>
/// <param name="Turnur">The same for Turnur.</param>
/// <param name="Zarzakh">Routes go through Zarzakh, even though its gates then stay locked for hours.</param>
/// <param name="Ship">The ship size that has to fit through a wormhole.</param>
/// <param name="AroundDanger">Avoid known dangers.</param>
/// <param name="Avoided">IDs of systems, constellations and regions. EVE uses separate number ranges for each.</param>
/// <param name="InGame">Also set every route change in the game, for characters that gave permission.</param>
/// <param name="EverySystem">Set every system on the route in the game, not just the waypoints.</param>
/// <param name="AnimateBridges">Off, because bridges are always in view and the map could then never rest.</param>
public sealed record TravelSettings(
    RouteMode Mode = RouteMode.Shortest, bool Bridges = true, bool Thera = false, bool Turnur = false, bool Zarzakh = false, HoleSize Ship = HoleSize.Medium, bool AroundDanger = false,
    IReadOnlyList<int>? Avoided = null, bool InGame = true, bool EverySystem = false, bool AnimateRoute = true, bool AnimateBridges = false,
    IReadOnlyList<SavedBridge>? Network = null, IReadOnlyList<int>? Beacons = null, JumpSettings? Jumps = null)
{
    public JumpSettings Jumps { get; init; } = Jumps ?? new();

    /// <summary>The settings that a character can have for themselves.</summary>
    internal RouteOptions Own => new(Mode, Bridges, Thera, Turnur, Zarzakh, Ship, AroundDanger);

    internal TravelSettings With(RouteOptions? own) => own is null ? this : this with
    {
        Mode = own.Mode,
        Bridges = own.Bridges,
        Thera = own.Thera,
        Turnur = own.Turnur,
        Zarzakh = own.Zarzakh,
        Ship = own.Ship,
        AroundDanger = own.AroundDanger,
    };

    /// <summary>The same without settings that only affect appearance, so that two can be compared by the routes they produce.</summary>
    internal TravelSettings WithoutAppearance => this with { InGame = true, AnimateRoute = true, AnimateBridges = false, Beacons = null, Jumps = new() };
}

/// <param name="Skill">The level of Jump Drive Calibration.</param>
/// <param name="Fuel">Null if it was never changed.</param>
public sealed record JumpSettings(JumpClass Ship = JumpClass.Capital, int Skill = JumpDrive.BestSkill, JumpFuel? Fuel = null);

/// <summary>Converts saved settings into the types used by the rest of the app.</summary>
internal static class SavedTravel
{
    public static ImmutableArray<JumpBridge> Read(this IReadOnlyList<SavedBridge>? saved, MapData map) =>
        [.. (saved ?? []).Where(bridge => map.Find(new SystemId(bridge.A)) is not null && map.Find(new SystemId(bridge.B)) is not null).Select(bridge => new JumpBridge(new(bridge.A), new(bridge.B), bridge.AtA, bridge.AtB, bridge.Off))];

    public static SavedBridge[] Save(this IEnumerable<JumpBridge> bridges) => [.. bridges.Select(bridge => new SavedBridge(bridge.A.Value, bridge.B.Value, bridge.AtA, bridge.AtB, bridge.IsOff))];
}
