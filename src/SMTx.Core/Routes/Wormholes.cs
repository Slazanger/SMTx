using System.Collections.Immutable;
using SMTx.Core.Maps;

namespace SMTx.Core.Routes;

/// <summary>The largest ship that fits through a wormhole, in EVE-Scout's terms.</summary>
public enum HoleSize
{
    /// <summary>Frigates and destroyers.</summary>
    Small,

    /// <summary>Up to battlecruisers.</summary>
    Medium,

    /// <summary>Up to battleships.</summary>
    Large,

    /// <summary>Up to freighters.</summary>
    ExtraLarge,

    /// <summary>Up to capital ships.</summary>
    Capital,
}

/// <summary>A wormhole between Thera or Turnur and another system, as found by a scout.</summary>
/// <param name="Hub">Thera or Turnur.</param>
/// <param name="System">Can be a wormhole system, which is not on the map.</param>
/// <param name="Region">In English, and only for display.</param>
/// <param name="Size">Null if it was not given.</param>
public sealed record WormholeLink(string Id, SystemId Hub, string HubSignature, SystemId System, string SystemName, string Region, string Signature, HoleSize? Size, DateTimeOffset Expires);

/// <summary>Everything EVE-Scout knows at a given time.</summary>
public sealed record WormholeList(DateTimeOffset Time, ImmutableArray<WormholeLink> Links)
{
    /// <summary>Both directions of every wormhole that is still open and large enough.</summary>
    /// <param name="size">The size that has to fit. Wormholes of unknown size count as too small.</param>
    public IEnumerable<TravelLink> Travel(DateTimeOffset now, HoleSize size, bool thera, bool turnur) =>
        Links.Where(link => link.Expires > now && (link.Size ?? HoleSize.Small) >= size && (link.Hub == RouteFinder.Thera ? thera : turnur)).SelectMany(link =>
        {
            var kind = link.Hub == RouteFinder.Thera ? LinkKind.Thera : LinkKind.Turnur;
            return new[] { new TravelLink(link.Hub, link.System, kind), new TravelLink(link.System, link.Hub, kind) };
        });
}
