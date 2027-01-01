using SkiaSharp;
using SMTx.App.Details;
using SMTx.App.Live;
using SMTx.App.Maps;
using SMTx.App.Resources;
using SMTx.App.World;
using SMTx.Core.Intel;
using SMTx.Core.Maps;
using SMTx.Core.Organisations;
using SMTx.Core.Sources;
using SMTx.Core.Universe;
using SMTx.Map;

namespace SMTx.App.Regions;

/// <summary>What a region's box shows for the current subject.</summary>
/// <param name="Text">The line under the name. Null for none.</param>
/// <param name="Value">A number at the end of that line.</param>
/// <param name="Edge">The colour on the left edge. The text gives the same information.</param>
/// <param name="Share">A count as a share of the largest one of all regions, from 0 to 1. Null for anything that is not a count.</param>
public readonly record struct RegionReading(string? Text = null, string? Value = null, SKColor? Edge = null, double? Share = null, NameMark? Mark = null);

/// <summary>Sums up what is known about the systems in each region. It does not request any data: whoever displays something requests the data for it.</summary>
public sealed class RegionFacts(MapWorkspace maps, LiveData live, WorldData world, LiveSituation situation, RegionOwners owners)
{
    /// <summary>A standing closer to zero than this does not get a colour.</summary>
    private const double MinStanding = 0.55;

    private readonly ValueCalculator _calculator = new(maps, world, situation);
    private Dictionary<RegionId, SystemActivity> _activity = [];
    private ActivitySnapshot? _counted;

    /// <summary>The data needed for a subject.</summary>
    public WorldParts Needs(RegionOverlay overlay) => _calculator.Needs(LookOf(overlay));

    /// <summary>Why the current subject has nothing to show. Null if it does.</summary>
    public string? Problem(RegionOverlay overlay) => overlay == RegionOverlay.Intel ? live.Status.State switch
    {
        SourceState.Off => Strings.LogsOff,
        SourceState.Unavailable => Strings.LogsUnavailable,
        _ => Reported().Any() ? null : live.Status.State == SourceState.Stale ? Strings.LogsStale : Strings.IntelNothingYet,
    }
    : _calculator.Problem(LookOf(overlay)) ?? (overlay switch
    {
        RegionOverlay.Incursions => world.Incursions!.Incursions.IsEmpty,
        RegionOverlay.Insurgencies => world.Insurgencies!.Insurgencies.IsEmpty,
        RegionOverlay.Storms => world.Storms!.Storms.IsEmpty,
        _ => false,
    } ? Strings.NothingNow : null);

    /// <summary>When the numbers for the current subject were counted. Null for anything that describes the present.</summary>
    public string? TimeOf(RegionOverlay overlay) => overlay is RegionOverlay.NpcKills or RegionOverlay.PlayerKills or RegionOverlay.Jumps ? ActivityTime : null;

    /// <summary>The last hour reported by EVE. Null while nothing is known.</summary>
    public string? ActivityTime => world.Activity is { } activity ? Strings.Format(Strings.CountedAt, WorldText.Eve(activity.Time)) : null;

    /// <summary>The active character's average standing towards the owners in each region. Systems held by strangers count as neutral. Regions without a clear standing are left out.</summary>
    public IReadOnlyDictionary<RegionId, double> Standings()
    {
        var sums = new Dictionary<RegionId, double>();
        if (situation.Standings is { } standings)
        {
            foreach (var claim in world.Sovereignty?.Claims.Values ?? [])
            {
                if (standings.Of(claim.Alliance, claim.Corporation) is { } standing && maps.Data.Find(claim.System) is { } system)
                {
                    sums[system.Region] = sums.GetValueOrDefault(system.Region) + standing;
                }
            }
        }

        return sums.Select(region => (region.Key, Average: region.Value / owners.SystemsIn(region.Key))).Where(region => Math.Abs(region.Average) > MinStanding).ToDictionary(region => region.Key, region => region.Average);
    }

    public static string TextOf(double standing) => $"{WorldText.Of(Core.Organisations.Standings.LevelOf(standing))} ({standing.ToString("+0.#;−0.#", Strings.Culture)})";

    /// <summary>What a subject shows for each region. Regions it has nothing to show for are left out.</summary>
    /// <param name="standings">From <see cref="Standings"/>.</param>
    public IReadOnlyDictionary<RegionId, RegionReading> Read(RegionOverlay overlay, IReadOnlyDictionary<RegionId, double> standings) => overlay switch
    {
        RegionOverlay.Standings => standings.ToDictionary(region => region.Key, region => new RegionReading(TextOf(region.Value), null, ValueColours.OfStanding(Core.Organisations.Standings.LevelOf(region.Value) - StandingLevel.Neutral))),
        RegionOverlay.Sovereignty => maps.Data.Regions.Where(region => owners.ClaimsIn(region.Id).Count > 0).ToDictionary(region => region.Id, region =>
        {
            var claims = owners.ClaimsIn(region.Id)[0];
            return new RegionReading(WorldText.Owner(claims[0], maps, world), ShareOf(region.Id), world.ColourOf(claims[0]), Mark: MarkOf(claims[0].Alliance));
        }),
        RegionOverlay.NpcKills => Counts(ValueKind.Ratting, activity => activity.NpcKills),
        RegionOverlay.PlayerKills => Counts(ValueKind.Intel, activity => activity.ShipKills + activity.PodKills),
        RegionOverlay.Jumps => Counts(ValueKind.Travel, activity => activity.Jumps),
        RegionOverlay.Intel => ReadIntel(),
        RegionOverlay.Incursions => ByRegion((world.Incursions?.Incursions ?? []).OrderByDescending(incursion => incursion.Influence), incursion => incursion.Staging,
            here => new(string.Join(" · ", here.Select(incursion => WorldText.Of(incursion.State)).Distinct()), WorldText.Percent(here[0].Influence), ValueColours.Incursion)),
        RegionOverlay.Insurgencies => ByRegion(
            (world.Insurgencies?.Insurgencies ?? []).SelectMany(insurgency => insurgency.Systems.Select(system => (insurgency.Pirates, Place: system))), place => place.Place.System,
            here => new(string.Join(" · ", here.Select(place => maps.Name(place.Pirates)).Distinct()), Count(here.Select(place => place.Place.System)), ValueColours.Of(ValueKind.Insurgency, here.Max(place => place.Place.Corruption) / 100))),
        RegionOverlay.Storms => ByRegion(
            (world.Storms?.Effects ?? System.Collections.Frozen.FrozenDictionary<SystemId, System.Collections.Immutable.ImmutableArray<StormEffect>>.Empty).SelectMany(system => system.Value.Select(effect => (System: system.Key, Effect: effect))).OrderBy(place => place.Effect.Jumps),
            place => place.System,
            here => new(string.Join(" · ", here.Select(place => WorldText.NameOf(place.Effect.Storm.Kind)).Distinct()), Count(here.Select(place => place.System)), ValueColours.OfStorm(here[0].Effect.Storm.Kind))),
        _ => new Dictionary<RegionId, RegionReading>(),
    };

    /// <summary>The combined activity of all systems in a region in the last hour reported by EVE. Null while unknown.</summary>
    public SystemActivity? ActivityIn(RegionId region)
    {
        if (world.Activity is not { } activity)
        {
            return null;
        }

        if (!ReferenceEquals(activity, _counted))
        {
            _counted = activity;
            _activity = activity.Systems.GroupBy(system => maps.Data.Find(system.Key)?.Region).Where(region => region.Key is not null).ToDictionary(
                here => here.Key!.Value, here => here.Aggregate(new SystemActivity(), (sum, system) => new(
                    sum.ShipKills + system.Value.ShipKills, sum.PodKills + system.Value.PodKills, sum.NpcKills + system.Value.NpcKills, sum.Jumps + system.Value.Jumps)));
        }

        return _activity.GetValueOrDefault(region);
    }

    /// <summary>The key facts about a region at a glance. Only uses data that is already known.</summary>
    public IEnumerable<Fact> Glance(RegionId region, double? standing)
    {
        yield return new(Strings.ColumnSystems, FormatNumber(owners.SystemsIn(region)));
        if (maps.Data[region].Faction is { } faction)
        {
            yield return new(Strings.Faction, faction.In(maps.Language));
        }

        if (standing is { } known)
        {
            yield return new(Strings.BackgroundStandings, TextOf(known));
        }

        if (LargestOwner(region, asks: false) is { } owner)
        {
            yield return new(Strings.LargestOwner, owner) { Mark = LargestOwnerMark(region) };
        }

        if (ActivityIn(region) is { } activity)
        {
            yield return new(Strings.PlayerKills, FormatNumber(activity.ShipKills + activity.PodKills));
            yield return new(Strings.ValueRatting, FormatNumber(activity.NpcKills));
            yield return new(Strings.ValueTravel, FormatNumber(activity.Jumps));
        }

        if (Reported().Count(system => maps.Data.Find(system.System)?.Region == region) is > 0 and var reported)
        {
            yield return new(Strings.PanelIntel, Strings.Format(Strings.SystemsReported, reported));
        }
    }

    /// <summary>The owner that holds most of a region, and its share. Null if no owner is known.</summary>
    /// <param name="asks">Requests the name if it is not known. Otherwise an owner without a known name is left out.</param>
    public string? LargestOwner(RegionId region, bool asks)
    {
        if (owners.ClaimsIn(region) is not [[var first, ..], ..])
        {
            return null;
        }

        string? name = asks || first.Alliance is not { } alliance ? WorldText.Owner(first, maps, world) : world.KnownNameOf(alliance);
        return name is null ? null : $"{name} ({ShareOf(region)})";
    }

    /// <summary>The active character's standing towards that owner.</summary>
    public NameMark? LargestOwnerMark(RegionId region) => owners.ClaimsIn(region) is [[var first, ..], ..] ? MarkOf(first.Alliance) : null;

    private NameMark? MarkOf(AllianceId? alliance) => alliance is { } id ? NameMark.Of(situation, id, world.KnownNameOf(id)) : null;

    public static string FormatNumber(int number) => number.ToString("N0", Strings.Culture);

    /// <summary>What the maps show for the same subject. It decides which data to request and which problems can occur.</summary>
    private static MapLook LookOf(RegionOverlay overlay) => overlay switch
    {
        RegionOverlay.Standings => new(ValueKind.Standings),
        RegionOverlay.Sovereignty => new(ValueKind.Sovereignty),
        RegionOverlay.NpcKills => new(ValueKind.Ratting),

        // The same hourly count contains both.
        RegionOverlay.PlayerKills or RegionOverlay.Jumps => new(ValueKind.Travel),
        RegionOverlay.Incursions => new(Background: BackgroundKind.Incursions),
        RegionOverlay.Insurgencies => new(ValueKind.Insurgency),
        RegionOverlay.Storms => new(Background: BackgroundKind.Storms),
        _ => new(),
    };

    private static string Count(IEnumerable<SystemId> systems) => Strings.Format(Strings.SystemCount, systems.Distinct().Count());

    private string ShareOf(RegionId region) => WorldText.Percent((double)owners.ClaimsIn(region)[0].Count / owners.SystemsIn(region));

    /// <summary>Systems that have been reported and not called clear since, at the moment the player is looking at.</summary>
    private IEnumerable<SystemIntel> Reported() => (situation.Past is { } past ? live.Intel.At(past) : live.Intel).Systems.Where(system => !system.IsClear);

    private Dictionary<RegionId, RegionReading> ReadIntel()
    {
        var reported = Reported().ToList();
        return ByRegion(reported, system => system.System, here => new(Strings.Format(Strings.SystemsReported, here.Count), null, ValueColours.Of(ValueKind.Intel, here.Count / 5.0)));
    }

    /// <summary>One number for each region. The higher it is compared with the others, the stronger the colour.
    /// The bar's length is proportional, so twice as long means twice as much.</summary>
    private Dictionary<RegionId, RegionReading> Counts(ValueKind kind, Func<SystemActivity, int> count)
    {
        var counts = maps.Data.Regions.Select(region => (region.Id, Activity: ActivityIn(region.Id))).Where(region => region.Activity is not null).ToDictionary(region => region.Id, region => count(region.Activity!.Value));
        int largest = Math.Max(counts.Values.DefaultIfEmpty().Max(), 1);
        double most = Math.Log(largest + 1);
        return counts.ToDictionary(region => region.Key, region => new RegionReading(FormatNumber(region.Value), null, region.Value > 0 ? ValueColours.Of(kind, Math.Log(region.Value + 1) / most) : null, (double)region.Value / largest));
    }

    private Dictionary<RegionId, RegionReading> ByRegion<T>(IEnumerable<T> items, Func<T, SystemId> place, Func<IReadOnlyList<T>, RegionReading> read) =>
        items.GroupBy(item => maps.Data.Find(place(item))?.Region).Where(here => here.Key is not null).ToDictionary(here => here.Key!.Value, here => read([.. here]));
}
