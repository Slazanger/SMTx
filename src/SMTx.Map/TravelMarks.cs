using System.Collections.Immutable;
using SMTx.Core.Maps;

namespace SMTx.Map;

/// <summary>One jump of the route, in the direction of travel.</summary>
/// <param name="IsGate">Through a stargate. Otherwise over a jump bridge or through a wormhole.</param>
public readonly record struct RouteLine(SystemId From, SystemId To, bool IsGate);

/// <summary>Two systems joined by jump bridges.</summary>
/// <param name="IsOff">No route uses it, because the player does not want to or the character may not.</param>
public readonly record struct BridgeMark(SystemId A, SystemId B, bool IsOff);

/// <summary>A system with something that a pilot can travel by.</summary>
public readonly record struct GatewayMark(SystemId System, GatewayKind Kind);

public enum GatewayKind
{
    /// <summary>A wormhole to Thera.</summary>
    Thera,

    /// <summary>A wormhole to Turnur.</summary>
    Turnur,

    /// <summary>A beacon that ships with jump drives can jump to.</summary>
    Cyno,
}

/// <summary>A system within reach of a jump drive.</summary>
/// <param name="IsShared">In reach of two or more of the systems that the player chose, or of the only one.</param>
public readonly record struct ReachMark(SystemId System, bool IsShared);

/// <summary>
/// What maps show about travelling. Like <see cref="LiveMarks"/>, it never changes once made, and each part is compared by the array it is in.
/// </summary>
public sealed record TravelMarks
{
    public static TravelMarks None { get; } = new();

    public ImmutableArray<RouteLine> Route { get; init; } = [];

    /// <summary>Where the route comes through, in order. Shown as numbers.</summary>
    public ImmutableArray<SystemId> Stops { get; init; } = [];

    public ImmutableArray<BridgeMark> Bridges { get; init; } = [];

    public ImmutableArray<GatewayMark> Gateways { get; init; } = [];

    public ImmutableArray<ReachMark> Reach { get; init; } = [];

    /// <summary>The systems that <see cref="Reach"/> is counted from.</summary>
    public ImmutableArray<SystemId> Origins { get; init; } = [];

    /// <summary>The way of a ship with a jump drive, from its start on.</summary>
    public ImmutableArray<SystemId> Jumps { get; init; } = [];

    /// <summary>Systems that could take the place of one of <see cref="Jumps"/>.</summary>
    public ImmutableArray<SystemId> Others { get; init; } = [];

    /// <summary>Dots run along the route.</summary>
    public bool MovesRoute { get; init; }

    /// <summary>Dots run along the jump bridges.</summary>
    public bool MovesBridges { get; init; }

    /// <summary>Something runs, so the map has to be drawn again and again.</summary>
    public bool Moves => (MovesRoute && !Route.IsEmpty) || (MovesBridges && Bridges.Any(bridge => !bridge.IsOff));
}
