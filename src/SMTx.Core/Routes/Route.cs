using System.Collections.Immutable;
using SMTx.Core.Maps;

namespace SMTx.Core.Routes;

/// <summary>How a ship gets from one system into another.</summary>
public enum LinkKind
{
    Stargate,

    /// <summary>A jump bridge of an alliance.</summary>
    Ansiblex,

    /// <summary>A wormhole between Thera and another system.</summary>
    Thera,

    /// <summary>A wormhole between Turnur and another system.</summary>
    Turnur,
}

/// <summary>A way from one system into another, in one direction.</summary>
/// <param name="Structure">The jump bridge to use in <paramref name="From"/>, if its ID is known.</param>
public readonly record struct TravelLink(SystemId From, SystemId To, LinkKind Kind, long? Structure = null);

public enum RouteMode
{
    Shortest,

    /// <summary>Stay in high security as far as possible.</summary>
    Safest,

    /// <summary>Stay out of high security as far as possible.</summary>
    PreferLow,
}

/// <param name="By">How the ship got here. Null for the start.</param>
/// <param name="IsStop">The player asked to come through here.</param>
public readonly record struct RouteStep(SystemId System, TravelLink? By, bool IsStop = false);

/// <summary>A way through every stop that was asked for.</summary>
/// <param name="Steps">The start first. Empty without a start.</param>
/// <param name="Unreachable">The first stop that there is no way to. The steps end before it.</param>
public sealed record Route(ImmutableArray<RouteStep> Steps, SystemId? Unreachable = null)
{
    public static Route None { get; } = new([]);

    public int Jumps => Math.Max(Steps.Length - 1, 0);

    public bool IsSameAs(Route other) => Unreachable == other.Unreachable && Steps.SequenceEqual(other.Steps);
}

/// <summary>What the player wants of a route.</summary>
/// <param name="Links">Everything there is besides stargates.</param>
/// <param name="Avoided">Only entered if there is no other way, or if one of them is a stop.</param>
/// <param name="Dangers">Go around these. Null to take no notice of them.</param>
/// <param name="ThroughZarzakh">Whoever enters Zarzakh can for six hours only leave through the same gate, so it is usually no way to anywhere else.</param>
public sealed record RouteRules(
    RouteMode Mode, IReadOnlyCollection<TravelLink> Links, IReadOnlySet<SystemId> Avoided, RouteDangers? Dangers = null, bool ThroughZarzakh = false)
{
    public static RouteRules Usual { get; } = new(RouteMode.Shortest, [], ImmutableHashSet<SystemId>.Empty);
}
