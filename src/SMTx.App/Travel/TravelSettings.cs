using System.Collections.Immutable;
using SMTx.App.Live;
using SMTx.Core.Maps;
using SMTx.Core.Routes;

namespace SMTx.App.Travel;

/// <summary>A jump bridge as it is saved.</summary>
public sealed record SavedBridge(int A, int B, long? AtA = null, long? AtB = null, bool Off = false);

/// <summary>How the player travels.</summary>
/// <param name="Bridges">Routes use the jump bridges.</param>
/// <param name="Thera">Routes use the wormholes of Thera.</param>
/// <param name="Turnur">The same for Turnur.</param>
/// <param name="Zarzakh">Routes go through Zarzakh, although its gates then stay locked for hours.</param>
/// <param name="Ship">What has to fit through a wormhole.</param>
/// <param name="AroundDanger">Go around what is known to be dangerous.</param>
/// <param name="Avoided">IDs of systems, constellations and regions. EVE gives each kind numbers of its own.</param>
/// <param name="InGame">Set each change of the route in the game too, for characters that allowed it.</param>
/// <param name="EverySystem">Set every system on the way in the game, and not only the stops.</param>
/// <param name="AnimateBridges">Off, because bridges are always in view and the map could then never rest.</param>
public sealed record TravelSettings(
    RouteMode Mode = RouteMode.Shortest, bool Bridges = true, bool Thera = false, bool Turnur = false, bool Zarzakh = false, HoleSize Ship = HoleSize.Medium, bool AroundDanger = false,
    IReadOnlyList<int>? Avoided = null, bool InGame = true, bool EverySystem = false, bool AnimateRoute = true, bool AnimateBridges = false, bool ShowBridges = true, bool ShowHoles = true,
    IReadOnlyList<SavedBridge>? Network = null, IReadOnlyList<int>? Beacons = null, JumpSettings? Jumps = null, bool ShowBeacons = true)
{
    /// <summary>The part that a character can have for themselves.</summary>
    internal OwnWay Own => new(Mode, Bridges, Thera, Turnur, Zarzakh, Ship, AroundDanger);

    internal TravelSettings With(OwnWay? own) => own is null ? this : this with
    {
        Mode = own.Mode,
        Bridges = own.Bridges,
        Thera = own.Thera,
        Turnur = own.Turnur,
        Zarzakh = own.Zarzakh,
        Ship = own.Ship,
        AroundDanger = own.AroundDanger,
    };

    /// <summary>The same without what only changes the look, so that two can be compared for the way they give.</summary>
    internal TravelSettings Way => this with { InGame = true, AnimateRoute = true, AnimateBridges = false, ShowBridges = true, ShowHoles = true, ShowBeacons = true, Beacons = null, Jumps = null };
}

/// <param name="Skill">The level of Jump Drive Calibration.</param>
/// <param name="ShowRange">Mark what the ship reaches from where the active character is.</param>
/// <param name="Fuel">Null for what nobody changed yet.</param>
public sealed record JumpSettings(JumpClass Ship = JumpClass.Capital, int Skill = JumpDrive.BestSkill, bool ShowRange = false, JumpFuel? Fuel = null);

/// <summary>Turns what is saved into what the rest of the app works with.</summary>
internal static class SavedTravel
{
    public static ImmutableArray<JumpBridge> Read(this IReadOnlyList<SavedBridge>? saved, MapData map) =>
        [.. (saved ?? []).Where(bridge => map.Find(new SystemId(bridge.A)) is not null && map.Find(new SystemId(bridge.B)) is not null).Select(bridge => new JumpBridge(new(bridge.A), new(bridge.B), bridge.AtA, bridge.AtB, bridge.Off))];

    public static SavedBridge[] Save(this IEnumerable<JumpBridge> bridges) => [.. bridges.Select(bridge => new SavedBridge(bridge.A.Value, bridge.B.Value, bridge.AtA, bridge.AtB, bridge.IsOff))];
}
