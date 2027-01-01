using System.Collections.Immutable;
using System.Globalization;
using SkiaSharp;
using SMTx.App.Alerts;
using System.Text.Json.Serialization;
using SMTx.App.Live;
using SMTx.App.Maps;
using SMTx.App.Resources;
using SMTx.App.Settings;
using SMTx.Core.Factions;
using SMTx.Core.Maps;
using SMTx.Core.Organisations;
using SMTx.Core.Sources;
using SMTx.Core.Sovereignty;
using SMTx.Map;

namespace SMTx.App.World;

/// <summary>What the player chose to see on one map.</summary>
public readonly record struct MapLook(LensKind Lens = LensKind.Security, GroundKind Ground = GroundKind.None)
{
    /// <summary>Owners have their own colours on it, on the systems or behind them.</summary>
    [JsonIgnore]
    public bool ShowsOwners => Lens == LensKind.Owner || Ground == GroundKind.Owner;
}

/// <summary>Works out what a map shows for a subject, from what is known now.</summary>
/// <param name="settings">Says whether NPC factions count as owners. They do without it.</param>
public sealed class Lenses(MapWorkspace maps, WorldData world, Situation situation, SettingsService? settings = null)
{
    /// <summary>Muted, so that names and marks stay readable on it.</summary>
    private const byte Weak = 55, Strong = 100;

    /// <summary>For the owner that is highlighted, and for the others then.</summary>
    private const byte Highlighted = 150, Faint = 25;

    private const double ManyUpgrades = 6;

    /// <summary>Every subject, by its name in the player's language.</summary>
    public static IReadOnlyList<Choice<LensKind>> Kinds =>
    [
        new(LensKind.Security, Strings.LensSecurity), new(LensKind.Intel, Strings.LensIntel), new(LensKind.Ratting, Strings.LensRatting), new(LensKind.Travel, Strings.LensTravel),
        new(LensKind.Sovereignty, Strings.LensSovereignty), new(LensKind.Owner, Strings.GroundOwner), new(LensKind.Standings, Strings.GroundStandings), new(LensKind.War, Strings.LensWar), new(LensKind.Insurgency, Strings.LensInsurgency),
        new(LensKind.Upgrades, Strings.LensUpgrades),
    ];

    /// <summary>What has to be known for a look.</summary>
    public WorldParts Needs(MapLook look) => look.Lens switch
    {
        LensKind.Intel when !situation.HasKills => WorldParts.Activity,
        LensKind.Ratting or LensKind.Travel => WorldParts.Activity,
        LensKind.Sovereignty or LensKind.Owner => WorldParts.Sovereignty,
        LensKind.War => WorldParts.War,
        LensKind.Insurgency => WorldParts.Insurgencies,
        LensKind.Upgrades => WorldParts.Hubs,
        LensKind.Standings => WorldParts.Sovereignty | WorldParts.Standings,
        _ => WorldParts.None,
    } | look.Ground switch
    {
        GroundKind.Owner => WorldParts.Sovereignty,
        GroundKind.Standings => WorldParts.Sovereignty | WorldParts.Standings,
        GroundKind.Timers => WorldParts.Sovereignty | WorldParts.Campaigns,
        GroundKind.Incursions => WorldParts.Incursions,
        GroundKind.NpcChange => WorldParts.Activity,
        GroundKind.Occupier => WorldParts.War,
        GroundKind.Storms => WorldParts.Storms,
        _ => WorldParts.None,
    };

    /// <summary>What makes a map better but is not missed: the colours of the owners it names.</summary>
    public static WorldParts Adds(MapLook look) => look.Lens == LensKind.Sovereignty || look.ShowsOwners ? WorldParts.Standings : WorldParts.None;

    /// <summary>Why something that was chosen is not there. Null if everything is.</summary>
    public string? Problem(MapLook look)
    {
        var needs = Needs(look);
        return (needs & ~WorldParts.Hubs) != WorldParts.None && !world.HasInternet ? Strings.LensNoInternet
            : (needs.HasFlag(WorldParts.Activity) && world.Activity is null) || (needs.HasFlag(WorldParts.Sovereignty) && world.Sovereignty is null)
            || (needs.HasFlag(WorldParts.Campaigns) && world.Campaigns is null) || (needs.HasFlag(WorldParts.War) && world.War is null)
            || (needs.HasFlag(WorldParts.Incursions) && world.Incursions is null) || (needs.HasFlag(WorldParts.Insurgencies) && world.Insurgencies is null)
            || (needs.HasFlag(WorldParts.Storms) && world.Storms is null) ? Strings.LensWaiting
            : look.Lens == LensKind.Upgrades && world.Hubs.Systems.Count == 0 ? Strings.LensNoUpgrades
            : needs.HasFlag(WorldParts.Standings) && situation.Standings is null ? situation.OpinionOf(situation.Judge) is not null ? Strings.LensWaiting
                : situation.Judge is { } judge ? Strings.Format(Strings.StandingsUnknown, judge) : Strings.LensNeedsSignIn
            : look.Ground == GroundKind.NpcChange && world.NpcChange is null ? Strings.LensNeedsHour
            : look.Lens == LensKind.Intel && situation.HasKills && world.KillStatus.State == SourceState.Unavailable ? Strings.LensKillsMissing
            : null;
    }

    public LensView Make(MapLook look, LensView before)
    {
        ImmutableArray<LensValue> values = [.. ValuesOf(look.Lens).OrderBy(value => value.System.Value)];
        ImmutableArray<ConstellationTotal> totals = [.. TotalsOf(look.Lens).OrderBy(total => total.Constellation.Value)];
        ImmutableArray<GroundMark> ground = [.. GroundOf(look.Ground).DistinctBy(mark => mark.System).OrderBy(mark => mark.System.Value)];

        // What is still the same is not drawn again.
        var made = new LensView(look.Lens, before.Values.SequenceEqual(values) ? before.Values : values, before.Totals.SequenceEqual(totals) ? before.Totals : totals,
            before.Ground.SequenceEqual(ground) ? before.Ground : ground);
        return made == before ? before : made;
    }

    private static LensValue Count(LensKind kind, SystemId system, int count, int many, string? extra) =>
        new(system, WorldText.Short(count), LensColours.Of(kind, Math.Log(count + 1) / Math.Log(many + 1)), extra);

    private static string Percent(double percent) => percent >= 0.5 ? Math.Round(percent).ToString(CultureInfo.InvariantCulture) : "";

    private IEnumerable<LensValue> ValuesOf(LensKind kind) => kind switch
    {
        LensKind.Intel => situation.HasKills
            ? situation.Kills.Systems.Select(system => Count(kind, system.Key, system.Value.All, 20, KillsOf(system.Value.All)))
            : Active(system => system.ShipKills + system.PodKills).Select(system => Count(kind, system.Id, system.Count, 20, Losses(system.Id))),
        LensKind.Ratting => Active(system => system.NpcKills).Select(system => Count(kind, system.Id, system.Count, 1500, ChangeOf(system.Id))),
        LensKind.Travel => Active(system => system.Jumps).Select(system => Count(kind, system.Id, system.Count, 3000, Losses(system.Id))),
        LensKind.Sovereignty => (world.Sovereignty?.Claims.Values ?? []).Where(claim => claim.Defence is not null).Select(claim => new LensValue(
            claim.System, claim.Defence!.Value.ToString("0.0", CultureInfo.InvariantCulture), LensColours.Of(kind, (claim.Defence.Value - 1) / 5), OwnerAndTimer(claim), TickerOf(claim.Alliance))),
        LensKind.War => (world.War?.Systems.Values ?? []).Select(system => new LensValue(
            system.System, Percent(system.Progress * 100), LensColours.OfFaction(system.Occupier), system.Contest == Contest.Vulnerable ? Strings.WarVulnerable : WorldText.Of(system.Position))),
        LensKind.Insurgency => (world.Insurgencies?.Insurgencies ?? []).SelectMany(insurgency => insurgency.Systems).DistinctBy(system => system.System).Select(system => new LensValue(
            system.System, Percent(system.Corruption), LensColours.Of(kind, system.Corruption / 100), Strings.Format(Strings.SuppressionShort, Percent(system.Suppression) is { Length: > 0 } part ? part : "0"))),
        LensKind.Upgrades => world.Hubs.Systems.Select(system => (system.Key, Online: system.Value.Where(upgrade => upgrade.IsOnline != false).ToList())).Where(system => system.Online.Count > 0).Select(system => new LensValue(
            system.Key, system.Online.Count.ToString(CultureInfo.InvariantCulture), LensColours.Of(kind, system.Online.Count / ManyUpgrades), system.Online[0].FullName + (system.Online.Count > 1 ? $" +{system.Online.Count - 1}" : ""))),
        // A colour and the logo. The key of the map has the names.
        LensKind.Owner => Owned().Select(claim => new LensValue(
            claim.System, "", maps.PickedOwner is null && maps.HighlightedOwner is { } highlighted && claim.Owner != highlighted ? LensColours.Quiet(world.ColourOf(claim)) : world.ColourOf(claim),
            claim.Alliance is { } alliance ? world.TickerOf(alliance) : null, TickerOf(claim.Alliance),
            claim.Alliance is { } holder ? world.LogoOf(holder) : world.LogoOf(claim.Faction!.Value))),

        // Only a colour. The number is in the details.
        LensKind.Standings => Judged().Select(judged => new LensValue(
            judged.Claim.System, "", LensColours.OfStanding(Standings.LevelOf(judged.Standing) - StandingLevel.Neutral),
            world.TickerOf(judged.Claim.Alliance!.Value), TickerOf(judged.Claim.Alliance))),
        _ => [],
    };

    /// <summary>What the active character thinks of the alliances that hold systems. An owner who is no contact is left out. One who is set to neutral is not.</summary>
    private IEnumerable<(SystemClaim Claim, double Standing)> Judged()
    {
        if (situation.Standings is not { } standings)
        {
            yield break;
        }

        foreach (var claim in world.Sovereignty?.Claims.Values ?? [])
        {
            if (claim.Alliance is not null && standings.Of(claim.Alliance, claim.Corporation) is { } standing)
            {
                yield return (claim, standing);
            }
        }
    }

    private IEnumerable<(SystemId Id, int Count)> Active(Func<Core.Universe.SystemActivity, int> count) =>
        (world.Activity?.Systems ?? System.Collections.Frozen.FrozenDictionary<SystemId, Core.Universe.SystemActivity>.Empty).Select(system => (system.Key, count(system.Value))).Where(system => system.Item2 > 0);

    private string? ChangeOf(SystemId system) => world.NpcChange?.GetValueOrDefault(system) is { } change and not 0 ? Strings.Format(Strings.ChangeShort, WorldText.Signed(change)) : null;

    private string? Losses(SystemId system) => world.Activity?[system] is { } activity && activity.ShipKills + activity.PodKills > 0 ? KillsOf(activity.ShipKills + activity.PodKills) : null;

    /// <summary>Ships and pods together, because a card on the map has no room for both. The details tell them apart.</summary>
    private static string KillsOf(int count) => Strings.Format(Strings.KillsShort, WorldText.Short(count));

    /// <summary>With the standing of the active character, which gives it its colour. Null without a ticker or a standing.</summary>
    private TickerMark? TickerOf(AllianceId? alliance) => alliance is { } id && NameMark.Of(situation, id, world.TickerOf(id)) is { } mark ? new(mark.Name, mark.Level) : null;

    private string? OwnerAndTimer(SystemClaim claim)
    {
        string? ticker = claim.Alliance is { } alliance ? world.TickerOf(alliance) : null;
        string? timer = claim.VulnerableFrom is { } from && claim.VulnerableUntil > situation.Moment ? WorldText.Eve(from) : null;
        string text = string.Join(" · ", new[] { ticker, timer }.OfType<string>());
        return text.Length > 0 ? text : null;
    }

    /// <summary>One total for each constellation. For sovereignty, who holds most of it.</summary>
    private IEnumerable<ConstellationTotal> TotalsOf(LensKind kind) => kind switch
    {
        LensKind.Intel => situation.HasKills ? Sum(situation.Kills.Systems.Select(system => (system.Key, system.Value.All))) : Sum(Active(system => system.ShipKills + system.PodKills)),
        LensKind.Ratting => Sum(Active(system => system.NpcKills)),
        LensKind.Travel => Sum(Active(system => system.Jumps)),
        LensKind.Sovereignty or LensKind.Owner => (kind == LensKind.Owner ? Owned() : world.Sovereignty?.Claims.Values ?? []).Where(claim => claim.Alliance is not null).GroupBy(claim => maps.Data.Find(claim.System)?.Constellation).Where(group => group.Key is not null)
            .Select(group => (Constellation: group.Key!.Value, Owner: group.GroupBy(claim => claim.Alliance!.Value).OrderByDescending(claims => claims.Count()).ThenBy(claims => claims.Key.Value).First().Key))
            .Select(total => (total.Constellation, Ticker: world.TickerOf(total.Owner), Level: TickerOf(total.Owner)?.Level ?? StandingLevel.Neutral))
            .Where(total => total.Ticker is not null).Select(total => new ConstellationTotal(total.Constellation, total.Ticker!, total.Level)),
        _ => [],
    };

    private IEnumerable<ConstellationTotal> Sum(IEnumerable<(SystemId System, int Count)> counts) => counts.GroupBy(system => maps.Data.Find(system.System)?.Constellation).Where(group => group.Key is not null)
        .Select(group => new ConstellationTotal(group.Key!.Value, WorldText.Short(group.Sum(system => system.Count))));

    private IEnumerable<GroundMark> GroundOf(GroundKind kind)
    {
        var claims = world.Sovereignty?.Claims.Values ?? [];
        var now = situation.Moment;
        return kind switch
        {
            GroundKind.Owner => Owned().Select(claim => new GroundMark(claim.System, world.ColourOf(claim).WithAlpha(OwnerAlpha(claim.Owner!.Value)), claim.Owner == maps.HighlightedOwner)),
            GroundKind.Standings => Judged().Select(judged => (judged.Claim.System, Level: Standings.LevelOf(judged.Standing)))
                .Select(claim => new GroundMark(claim.System, LensColours.OfStanding(claim.Level - StandingLevel.Neutral).WithAlpha(claim.Level is StandingLevel.Terrible or StandingLevel.Excellent ? Strong : Weak))),
            // The first one counts where several are about one system: a fight, then a timer, then the constellation of a fight, and those of later days last.
            GroundKind.Timers => Fights(now)
                .Concat(claims.Select(claim => (claim.System, State: claim.VulnerabilityAt(now))).Where(claim => claim.State != Vulnerability.No)
                    .Select(claim => new GroundMark(claim.System, (claim.State == Vulnerability.Now ? LensColours.Now : LensColours.Soon).WithAlpha(Strong))))
                .Concat(AroundFights(now)).Concat(LaterFights(now)),
            GroundKind.Incursions => (world.Incursions?.Incursions ?? []).SelectMany(incursion => incursion.Systems.Select(system =>
                new GroundMark(system, LensColours.Incursion.WithAlpha(system == incursion.Staging ? (byte)150 : Weak)))),
            GroundKind.NpcChange => (world.NpcChange ?? System.Collections.Frozen.FrozenDictionary<SystemId, int>.Empty)
                .Select(change => new GroundMark(change.Key, (change.Value > 0 ? LensColours.More : LensColours.Fewer).WithAlpha((byte)Math.Clamp(25 + (Math.Abs(change.Value) / 4), 25, 130)))),
            GroundKind.Occupier => (world.War?.Systems.Values ?? [])
                .Select(system => new GroundMark(system.System, LensColours.OfFaction(system.Occupier).WithAlpha(system.Position switch { WarPosition.Frontline => 130, WarPosition.CommandOperations => 85, _ => Weak }))),
            GroundKind.Storms => (world.Storms?.Effects ?? System.Collections.Frozen.FrozenDictionary<SystemId, ImmutableArray<Core.Universe.StormEffect>>.Empty).Select(system =>
                new GroundMark(system.Key, LensColours.OfStorm(system.Value[0].Storm.Kind).WithAlpha(system.Value[0].Jumps == 0 ? (byte)160 : system.Value[0].IsStrong ? Strong : Weak))),
            _ => [],
        };
    }

    /// <summary>Every system that has a colour where the map is about owners. A faction that the player asked to see is there even if factions are hidden.</summary>
    public IEnumerable<SystemClaim> Owned() => (world.Sovereignty?.Claims.Values ?? []).Where(claim => claim.Owner is { } owner && (maps.PickedOwner is null || owner == maps.PickedOwner)
        && (claim.Alliance is not null || settings?.Current.Sovereignty?.HidesNpcOwners != true || owner == maps.PickedOwner || owner == maps.HighlightedOwner));

    /// <summary>The filter comes first: with only one owner on the map there is nobody to stand out from.</summary>
    private byte OwnerAlpha(long owner) => maps.PickedOwner is not null ? Strong : maps.HighlightedOwner is not { } highlighted ? Weak : owner == highlighted ? Highlighted : Faint;

    private IEnumerable<GroundMark> Fights(DateTimeOffset now) => (world.Campaigns?.Campaigns ?? []).Where(campaign => campaign.Start - now <= SystemClaim.SoonIs)
        .Select(campaign => new GroundMark(campaign.System, LensColours.Campaign.WithAlpha(campaign.HasStarted(now) ? (byte)160 : Strong)));

    private IEnumerable<GroundMark> LaterFights(DateTimeOffset now) => (world.Campaigns?.Campaigns ?? []).Where(campaign => campaign.Start - now > SystemClaim.SoonIs)
        .Select(campaign => new GroundMark(campaign.System, LensColours.Campaign.WithAlpha(Weak)));

    /// <summary>The nodes of a fight can be anywhere in its constellation.</summary>
    private IEnumerable<GroundMark> AroundFights(DateTimeOffset now)
    {
        var constellations = (world.Campaigns?.Campaigns ?? []).Where(campaign => campaign.HasStarted(now)).Select(campaign => campaign.Constellation).ToHashSet();
        return constellations.Count == 0 ? [] : maps.Data.Systems.Where(system => constellations.Contains(system.Constellation)).Select(system => new GroundMark(system.Id, LensColours.Campaign.WithAlpha(Weak)));
    }
}
