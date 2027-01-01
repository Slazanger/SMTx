using CommunityToolkit.Mvvm.Input;
using SMTx.App.Live;
using SMTx.App.Maps;
using SMTx.App.Resources;
using SMTx.Core.Maps;
using SMTx.Core.Organisations;
using SMTx.Core.Sovereignty;

namespace SMTx.App.World;

/// <summary>Who holds the systems of each region. Counted only once per server response, however many callers ask.</summary>
public sealed class RegionOwners(WorldData world, MapWorkspace maps, LiveSituation situation, Navigation navigation, ISystemServices services)
{
    private readonly Dictionary<RegionId, int> _systems = maps.Data.Systems.CountBy(system => system.Region).ToDictionary();
    private Dictionary<RegionId, IReadOnlyList<IReadOnlyList<SystemClaim>>> _claims = [];
    private SovereigntyMap? _counted;

    /// <summary>The number of systems in a region, including those that nobody holds.</summary>
    public int SystemsIn(RegionId region) => _systems.GetValueOrDefault(region);

    /// <summary>Each owner's claims in a region, most systems first. Empty while nothing is known.</summary>
    public IReadOnlyList<IReadOnlyList<SystemClaim>> ClaimsIn(RegionId region)
    {
        if (!ReferenceEquals(_counted, world.Sovereignty))
        {
            _counted = world.Sovereignty;
            _claims = (_counted?.Claims.Values ?? []).Where(claim => claim.Alliance is not null || claim.Faction is not null)
                .Select(claim => (Claim: claim, maps.Data.Find(claim.System)?.Region)).Where(claim => claim.Region is not null)
                .GroupBy(claim => claim.Region!.Value, claim => claim.Claim).ToDictionary(
                    here => here.Key,
                    IReadOnlyList<IReadOnlyList<SystemClaim>> (here) =>
                    [
                        .. here.GroupBy(claim => (claim.Alliance, claim.Faction)).OrderByDescending(owner => owner.Count()).ThenBy(owner => owner.Key.Alliance?.Value ?? 0).Select(owner => owner.ToList()),
                    ]);
        }

        return _claims.GetValueOrDefault(region) ?? [];
    }

    /// <summary>The number of systems in a region with a known owner, as text.</summary>
    public string HeldText(RegionId region) => Strings.Format(Strings.SystemsHeld, Held(region), SystemsIn(region));

    /// <summary>The number of systems without a known owner: nobody holds them, or the server does not say. Null if there are none, or if nothing is known.</summary>
    public string? Unclaimed(RegionId region)
    {
        int systems = SystemsIn(region), free = systems - Held(region);
        return world.Sovereignty is not null && free > 0 ? Strings.Format(Strings.SystemsUnclaimed, free, WorldText.Percent((double)free / systems)) : null;
    }

    /// <summary>Everybody who holds systems in a region, most systems first.</summary>
    /// <param name="before">The previous list. Items whose content is the same are reused, so that they are not redrawn.</param>
    /// <param name="highlight">The action of the highlight button.</param>
    public IReadOnlyList<OwnerItem> Make(RegionId region, IEnumerable<OwnerItem> before, Action<long> highlight)
    {
        var known = before.ToDictionary(owner => owner.Facts);
        return [.. ClaimsIn(region).Select(owner => Make(owner, SystemsIn(region), known, highlight))];
    }

    private int Held(RegionId region) => ClaimsIn(region).Sum(owner => owner.Count);

    private OwnerItem Make(IReadOnlyList<SystemClaim> claims, int systems, Dictionary<OwnerFacts, OwnerItem> before, Action<long> highlight)
    {
        // The capital, or otherwise the first system by name.
        var first = claims.FirstOrDefault(claim => claim.IsCapital) ?? claims.MinBy(claim => maps.Name(claim.System), StringComparer.Ordinal)!;
        long owner = first.Owner!.Value;
        var standings = first.Alliance is null ? null : situation.Standings;
        double? standing = standings?.Of(first.Alliance, null);
        string others = first.Alliance is null ? "" : WorldText.Disagreeing(situation, first.Alliance, null);
        string name = WorldText.Owner(first, maps, world) ?? Strings.UnknownName;
        string? ticker = first.Alliance is { } id ? world.TickerOf(id) : null;
        var facts = new OwnerFacts(
            owner, name, ticker, claims.Count, (double)claims.Count / systems,
            standing, standings is null ? null : Standings.LevelOf(standing), others.Length > 0 ? others : null,
            NameMark.Of(situation, first.Alliance, OwnerItem.NameOf(ticker, name)));

        // The capital can move while everything else stays the same.
        var item = before.GetValueOrDefault(facts) is { } same && same.System == first.System ? same : new OwnerItem(facts, first.System)
        {
            Show = new RelayCommand(() => navigation.ShowSystem(first.System)),
            Highlight = new RelayCommand(() => highlight(owner)),
            Pick = new RelayCommand(() => maps.PickOwner(owner)),
            Open = first.Alliance is { } alliance ? new AsyncRelayCommand(() => services.OpenAsync(new Uri($"https://zkillboard.com/alliance/{alliance.Value}/"))) : null,
        };
        item.Colour = world.ColourOf(first);
        item.Logo = first.Alliance is { } holder ? world.LogoOf(holder) : world.LogoOf(first.Faction!.Value);
        return item;
    }
}
