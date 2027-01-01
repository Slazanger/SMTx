using System.Collections.Immutable;
using SMTx.Core.Maps;

namespace SMTx.Map;

/// <summary>One jump of the route, in the direction of travel.</summary>
/// <param name="IsGate">Through a stargate. Otherwise by jump bridge or through a wormhole.</param>
public readonly record struct RouteLine(SystemId From, SystemId To, bool IsGate);

/// <summary>Two systems connected by jump bridges.</summary>
/// <param name="IsOff">No route uses it, because the player does not want to or the character is not allowed to.</param>
public readonly record struct BridgeMark(SystemId A, SystemId B, bool IsOff);

/// <summary>A system with something that a pilot can use to travel.</summary>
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

/// <summary>A system within jump range.</summary>
/// <param name="IsShared">Within range of two or more of the systems that the player chose, or of the only one.</param>
public readonly record struct ReachMark(SystemId System, bool IsShared);

/// <summary>
/// What maps show about travel. Like <see cref="LiveMarks"/>, it is immutable, and each part is compared by its array.
/// </summary>
public sealed record TravelMarks
{
    public static TravelMarks None { get; } = new();

    public ImmutableArray<RouteLine> Route { get; init; } = [];

    /// <summary>The stops along the route, in order. Shown as numbers.</summary>
    public ImmutableArray<SystemId> Stops { get; init; } = [];

    public ImmutableArray<BridgeMark> Bridges { get; init; } = [];

    public ImmutableArray<GatewayMark> Gateways { get; init; } = [];

    public ImmutableArray<ReachMark> Reach { get; init; } = [];

    /// <summary>The systems that <see cref="Reach"/> is measured from.</summary>
    public ImmutableArray<SystemId> Origins { get; init; } = [];

    /// <summary>The jump route of a ship with a jump drive, including its start.</summary>
    public ImmutableArray<SystemId> Jumps { get; init; } = [];

    /// <summary>Systems that could replace one of the <see cref="Jumps"/>.</summary>
    public ImmutableArray<SystemId> Others { get; init; } = [];

    /// <summary>Whether dots run along the route.</summary>
    public bool MovesRoute { get; init; }

    /// <summary>Whether dots run along the jump bridges.</summary>
    public bool MovesBridges { get; init; }

    /// <summary>Whether anything is moving, so that the map has to be redrawn continuously.</summary>
    public bool Moves => (MovesRoute && !Route.IsEmpty) || (MovesBridges && Bridges.Any(bridge => !bridge.IsOff));
}
