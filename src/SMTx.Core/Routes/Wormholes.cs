using System.Collections.Immutable;
using SMTx.Core.Maps;

namespace SMTx.Core.Routes;

/// <summary>The largest ship that fits through a wormhole, in the words EVE-Scout uses.</summary>
public enum HoleSize
{
    /// <summary>Frigates and destroyers.</summary>
    Small,

    /// <summary>Up to battlecruisers.</summary>
    Medium,

    /// <summary>Up to battleships.</summary>
    Large,

    /// <summary>Freighters too.</summary>
    ExtraLarge,

    /// <summary>Capital ships too.</summary>
    Capital,
}

/// <summary>A wormhole between Thera or Turnur and another system, as a scout found it.</summary>
/// <param name="Hub">Thera or Turnur.</param>
/// <param name="System">Can be a wormhole system, which is not on the map.</param>
/// <param name="Region">In English, and only for display.</param>
/// <param name="Size">Null if nobody said.</param>
public sealed record WormholeLink(string Id, SystemId Hub, string HubSignature, SystemId System, string SystemName, string Region, string Signature, HoleSize? Size, DateTimeOffset Expires);

/// <summary>All that EVE-Scout knows at one time.</summary>
public sealed record WormholeList(DateTimeOffset Time, ImmutableArray<WormholeLink> Links)
{
    /// <summary>Both directions of those that are still open and wide enough.</summary>
    /// <param name="size">The ship has to fit. One whose size nobody knows counts as too small.</param>
    public IEnumerable<TravelLink> Travel(DateTimeOffset now, HoleSize size, bool thera, bool turnur) =>
        Links.Where(link => link.Expires > now && (link.Size ?? HoleSize.Small) >= size && (link.Hub == RouteFinder.Thera ? thera : turnur)).SelectMany(link =>
        {
            var kind = link.Hub == RouteFinder.Thera ? LinkKind.Thera : LinkKind.Turnur;
            return new[] { new TravelLink(link.Hub, link.System, kind), new TravelLink(link.System, link.Hub, kind) };
        });
}
