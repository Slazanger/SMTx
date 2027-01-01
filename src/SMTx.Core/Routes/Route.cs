using System.Collections.Immutable;
using SMTx.Core.Maps;

namespace SMTx.Core.Routes;

/// <summary>How a ship gets from one system to another.</summary>
public enum LinkKind
{
    Stargate,

    /// <summary>An alliance's jump bridge.</summary>
    Ansiblex,

    /// <summary>A wormhole between Thera and another system.</summary>
    Thera,

    /// <summary>A wormhole between Turnur and another system.</summary>
    Turnur,
}

/// <summary>A connection from one system to another, in one direction.</summary>
/// <param name="Structure">The jump bridge to use in <paramref name="From"/>, if its ID is known.</param>
public readonly record struct TravelLink(SystemId From, SystemId To, LinkKind Kind, long? Structure = null);

public enum RouteMode
{
    Shortest,

    /// <summary>Stay in high security as much as possible.</summary>
    Safest,

    /// <summary>Stay out of high security as much as possible.</summary>
    PreferLow,
}

/// <param name="By">How the ship got here. Null for the start.</param>
/// <param name="IsStop">The player asked to go through this system.</param>
public readonly record struct RouteStep(SystemId System, TravelLink? By, bool IsStop = false);

/// <summary>A route through every requested stop.</summary>
/// <param name="Steps">Start first. Empty if there is no start.</param>
/// <param name="Unreachable">The first stop that cannot be reached. The steps end before it.</param>
public sealed record Route(ImmutableArray<RouteStep> Steps, SystemId? Unreachable = null)
{
    public static Route None { get; } = new([]);

    public int Jumps => Math.Max(Steps.Length - 1, 0);

    public bool IsSameAs(Route other) => Unreachable == other.Unreachable && Steps.SequenceEqual(other.Steps);
}

/// <summary>The player's requirements for a route.</summary>
/// <param name="Links">All connections other than stargates.</param>
/// <param name="Avoided">Only entered if there is no other route, or if one of them is a stop.</param>
/// <param name="Dangers">Dangers to go around. Null to ignore them.</param>
/// <param name="ThroughZarzakh">Anyone who enters Zarzakh can only leave through the same gate for six hours, so it usually does not lead anywhere else.</param>
public sealed record RouteRules(
    RouteMode Mode, IReadOnlyCollection<TravelLink> Links, IReadOnlySet<SystemId> Avoided, RouteDangers? Dangers = null, bool ThroughZarzakh = false)
{
    public static RouteRules Default { get; } = new(RouteMode.Shortest, [], ImmutableHashSet<SystemId>.Empty);
}
