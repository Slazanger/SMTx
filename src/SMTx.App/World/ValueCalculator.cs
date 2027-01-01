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
public readonly record struct MapLook(ValueKind Value = ValueKind.Security, BackgroundKind Background = BackgroundKind.None)
{
    /// <summary>Owners are shown in their own colours, either on the systems or behind them.</summary>
    [JsonIgnore]
    public bool ShowsOwners => Value == ValueKind.Owner || Background == BackgroundKind.Owner;
}

/// <summary>Works out what a map shows for a value or background, from the data available now.</summary>
/// <param name="settings">Says whether NPC factions count as owners. Without it, they do.</param>
public sealed partial class ValueCalculator(MapWorkspace maps, WorldData world, LiveSituation situation, SettingsService? settings = null)
{
    /// <summary>Muted, so that names and markers on top stay readable.</summary>
    private const byte Weak = 55, Strong = 100;

    /// <summary>For the highlighted owner, and for all others while one is highlighted.</summary>
    private const byte Highlighted = 150, Faint = 25;

    private const double ManyUpgrades = 6;

    private bool HasKills => situation.HasKills;

    private bool HasUpgrades => world.Hubs.Systems.Count > 0;

    private bool KnowsNpcChange => world.NpcChange is not null;

    private IEnumerable<SystemClaim> Claims => world.Sovereignty?.Claims.Values ?? [];

    /// <summary>The data that a look requires.</summary>
    public WorldParts Needs(MapLook look) => InfoOf(look.Value).Needs(this) | InfoOf(look.Background).Needs;

    /// <summary>Data that improves a map but is not essential: the colours of the owners it names.</summary>
    public static WorldParts Adds(MapLook look) => look.Value == ValueKind.Sovereignty || look.ShowsOwners ? WorldParts.Standings : WorldParts.None;

    /// <summary>Why part of the chosen look is missing. Null if nothing is. Values are checked before the background, because they say more.</summary>
    public string? Problem(MapLook look)
    {
        var needs = Needs(look);
        return (needs & ~WorldParts.Hubs) != WorldParts.None && !world.HasInternet ? Strings.ValueNoInternet
            : world.WaitsFor(needs) ? Strings.ValueWaiting
            : InfoOf(look.Value).Problem?.Invoke(this) is { } problem ? problem
            : needs.HasFlag(WorldParts.Standings) && situation.Standings is null ? situation.StandingsOf(situation.StandingsCharacter) is not null ? Strings.ValueWaiting
                : situation.StandingsCharacter is { } judge ? Strings.Format(Strings.StandingsUnknown, judge) : Strings.ValueNeedsSignIn
            : InfoOf(look.Background).Problem?.Invoke(this);
    }

    public MapValues Make(MapLook look, MapValues before)
    {
        ImmutableArray<SystemValue> values = [.. InfoOf(look.Value).Values(this).OrderBy(value => value.System.Value)];
        ImmutableArray<ConstellationTotal> totals = [.. (InfoOf(look.Value).Totals?.Invoke(this) ?? []).OrderBy(total => total.Constellation.Value)];
        ImmutableArray<BackgroundMark> background = [.. InfoOf(look.Background).Marks(this).DistinctBy(mark => mark.System).OrderBy(mark => mark.System.Value)];

        // Anything that has not changed is not redrawn.
        var made = new MapValues(look.Value, before.Values.SequenceEqual(values) ? before.Values : values, before.Totals.SequenceEqual(totals) ? before.Totals : totals,
            before.Background.SequenceEqual(background) ? before.Background : background);
        return made == before ? before : made;
    }

    private SourceState StateOf(WorldSource source) => world.StatusOf(source).State;

    private static SystemValue Count(ValueKind kind, SystemId system, int count, int many, string? extra) =>
        new(system, WorldText.Short(count), ValueColours.Of(kind, Math.Log(count + 1) / Math.Log(many + 1)), extra);

    private static string Percent(double percent) => percent >= 0.5 ? Math.Round(percent).ToString(CultureInfo.InvariantCulture) : "";

    private IEnumerable<SystemValue> KillValues() => situation.HasKills
        ? situation.Kills.Systems.Select(system => Count(ValueKind.Intel, system.Key, system.Value.All, 20, KillsOf(system.Value.All)))
        : Active(system => system.ShipKills + system.PodKills).Select(system => Count(ValueKind.Intel, system.Id, system.Count, 20, Losses(system.Id)));

    private IEnumerable<SystemValue> RattingValues() => Active(system => system.NpcKills).Select(system => Count(ValueKind.Ratting, system.Id, system.Count, 1500, ChangeOf(system.Id)));

    private IEnumerable<SystemValue> JumpValues() => Active(system => system.Jumps).Select(system => Count(ValueKind.Travel, system.Id, system.Count, 3000, Losses(system.Id)));

    private IEnumerable<SystemValue> DefenceValues() => Claims.Where(claim => claim.Defence is not null).Select(claim => new SystemValue(
        claim.System, claim.Defence!.Value.ToString("0.0", CultureInfo.InvariantCulture), ValueColours.Of(ValueKind.Sovereignty, (claim.Defence.Value - 1) / 5), OwnerAndTimer(claim), TickerOf(claim.Alliance)));

    private IEnumerable<SystemValue> WarValues() => (world.War?.Systems.Values ?? []).Select(system => new SystemValue(
        system.System, Percent(system.Progress * 100), ValueColours.OfFaction(system.Occupier), system.Contest == Contest.Vulnerable ? Strings.WarVulnerable : WorldText.Of(system.Position)));

    private IEnumerable<SystemValue> CorruptionValues() => (world.Insurgencies?.Insurgencies ?? []).SelectMany(insurgency => insurgency.Systems).DistinctBy(system => system.System).Select(system => new SystemValue(
        system.System, Percent(system.Corruption), ValueColours.Of(ValueKind.Insurgency, system.Corruption / 100),
        Strings.Format(Strings.SuppressionShort, Percent(system.Suppression) is { Length: > 0 } part ? part : "0")));

    private IEnumerable<SystemValue> UpgradeValues() => world.Hubs.Systems
        .Select(system => (system.Key, Online: system.Value.Where(upgrade => upgrade.IsOnline != false).ToList())).Where(system => system.Online.Count > 0).Select(system => new SystemValue(
            system.Key, system.Online.Count.ToString(CultureInfo.InvariantCulture), ValueColours.Of(ValueKind.Upgrades, system.Online.Count / ManyUpgrades),
            system.Online[0].FullName + (system.Online.Count > 1 ? $" +{system.Online.Count - 1}" : "")));

    /// <summary>A colour and the logo. The names are in the map's legend.</summary>
    private IEnumerable<SystemValue> OwnerValues() => Owned().Select(claim => new SystemValue(
        claim.System, "", maps.PickedOwner is null && maps.HighlightedOwner is { } highlighted && claim.Owner != highlighted ? ValueColours.Quiet(world.ColourOf(claim)) : world.ColourOf(claim),
        claim.Alliance is { } alliance ? world.TickerOf(alliance) : null, TickerOf(claim.Alliance),
        claim.Alliance is { } holder ? world.LogoOf(holder) : world.LogoOf(claim.Faction!.Value)));

    /// <summary>Only a colour. The number is in the details.</summary>
    private IEnumerable<SystemValue> StandingValues() => Judged().Select(judged => new SystemValue(
        judged.Claim.System, "", ValueColours.OfStanding(Standings.LevelOf(judged.Standing) - StandingLevel.Neutral),
        world.TickerOf(judged.Claim.Alliance!.Value), TickerOf(judged.Claim.Alliance)));

    /// <summary>
    /// The active character's standings towards the alliances that hold systems. Owners who are not contacts are left out.
    /// Contacts set to neutral are not.
    /// </summary>
    private IEnumerable<(SystemClaim Claim, double Standing)> Judged()
    {
        if (situation.Standings is not { } standings)
        {
            yield break;
        }

        foreach (var claim in Claims)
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

    /// <summary>Ships and pods together, because a card on the map has no room for both. The details show them separately.</summary>
    private static string KillsOf(int count) => Strings.Format(Strings.KillsShort, WorldText.Short(count));

    /// <summary>The ticker, coloured by the active character's standing. Null without a ticker or a standing.</summary>
    private TickerMark? TickerOf(AllianceId? alliance) => alliance is { } id && NameMark.Of(situation, id, world.TickerOf(id)) is { } mark ? new(mark.Name, mark.Level) : null;

    private string? OwnerAndTimer(SystemClaim claim)
    {
        string? ticker = claim.Alliance is { } alliance ? world.TickerOf(alliance) : null;
        string? timer = claim.VulnerableFrom is { } from && claim.VulnerableUntil > situation.Moment ? WorldText.Eve(from) : null;
        string text = string.Join(" · ", new[] { ticker, timer }.OfType<string>());
        return text.Length > 0 ? text : null;
    }

    private IEnumerable<ConstellationTotal> KillTotals() =>
        Sum(situation.HasKills ? situation.Kills.Systems.Select(system => (system.Key, system.Value.All)) : Active(system => system.ShipKills + system.PodKills));

    /// <summary>The alliance that holds the most systems in each constellation.</summary>
    private IEnumerable<ConstellationTotal> LargestOwners(IEnumerable<SystemClaim> claims) => claims
        .Where(claim => claim.Alliance is not null).GroupBy(claim => maps.Data.Find(claim.System)?.Constellation).Where(group => group.Key is not null)
        .Select(group => (Constellation: group.Key!.Value, Owner: group.GroupBy(claim => claim.Alliance!.Value).OrderByDescending(claims => claims.Count()).ThenBy(claims => claims.Key.Value).First().Key))
        .Select(total => (total.Constellation, Ticker: world.TickerOf(total.Owner), Level: TickerOf(total.Owner)?.Level ?? StandingLevel.Neutral))
        .Where(total => total.Ticker is not null).Select(total => new ConstellationTotal(total.Constellation, total.Ticker!, total.Level));

    private IEnumerable<ConstellationTotal> Sum(IEnumerable<(SystemId System, int Count)> counts) => counts.GroupBy(system => maps.Data.Find(system.System)?.Constellation).Where(group => group.Key is not null)
        .Select(group => new ConstellationTotal(group.Key!.Value, WorldText.Short(group.Sum(system => system.Count))));

    private IEnumerable<BackgroundMark> OwnerBackground() =>
        Owned().Select(claim => new BackgroundMark(claim.System, world.ColourOf(claim).WithAlpha(OwnerAlpha(claim.Owner!.Value)), claim.Owner == maps.HighlightedOwner));

    private IEnumerable<BackgroundMark> StandingBackground() => Judged().Select(judged => (judged.Claim.System, Level: Standings.LevelOf(judged.Standing)))
        .Select(claim => new BackgroundMark(claim.System, ValueColours.OfStanding(claim.Level - StandingLevel.Neutral).WithAlpha(claim.Level is StandingLevel.Terrible or StandingLevel.Excellent ? Strong : Weak)));

    /// <summary>A sov campaign takes priority, then a timer, then the constellation around a campaign, and finally the campaigns of later days.</summary>
    private IEnumerable<BackgroundMark> TimerBackground()
    {
        var now = situation.Moment;
        return Fights(now)
            .Concat(Claims.Select(claim => (claim.System, State: claim.VulnerabilityAt(now))).Where(claim => claim.State != Vulnerability.No)
                .Select(claim => new BackgroundMark(claim.System, (claim.State == Vulnerability.Now ? ValueColours.Now : ValueColours.Soon).WithAlpha(Strong))))
            .Concat(AroundFights(now)).Concat(LaterFights(now));
    }

    private IEnumerable<BackgroundMark> IncursionBackground() => (world.Incursions?.Incursions ?? []).SelectMany(incursion => incursion.Systems.Select(system =>
        new BackgroundMark(system, ValueColours.Incursion.WithAlpha(system == incursion.Staging ? (byte)150 : Weak))));

    private IEnumerable<BackgroundMark> NpcChangeBackground() => (world.NpcChange ?? System.Collections.Frozen.FrozenDictionary<SystemId, int>.Empty)
        .Select(change => new BackgroundMark(change.Key, (change.Value > 0 ? ValueColours.More : ValueColours.Fewer).WithAlpha((byte)Math.Clamp(25 + (Math.Abs(change.Value) / 4), 25, 130))));

    private IEnumerable<BackgroundMark> OccupierBackground() => (world.War?.Systems.Values ?? []).Select(system => new BackgroundMark(
        system.System, ValueColours.OfFaction(system.Occupier).WithAlpha(system.Position switch { WarPosition.Frontline => 130, WarPosition.CommandOperations => 85, _ => Weak })));

    private IEnumerable<BackgroundMark> StormBackground() => (world.Storms?.Effects ?? System.Collections.Frozen.FrozenDictionary<SystemId, ImmutableArray<Core.Universe.StormEffect>>.Empty).Select(system =>
        new BackgroundMark(system.Key, ValueColours.OfStorm(system.Value[0].Storm.Kind).WithAlpha(system.Value[0].Jumps == 0 ? (byte)160 : system.Value[0].IsStrong ? Strong : Weak)));

    /// <summary>Every system that is coloured when the map shows owners. A faction that the player asked to see is included even if factions are hidden.</summary>
    public IEnumerable<SystemClaim> Owned() => Claims.Where(claim => claim.Owner is { } owner && (maps.PickedOwner is null || owner == maps.PickedOwner)
        && (claim.Alliance is not null || settings?.Current.Sovereignty?.HidesNpcOwners != true || owner == maps.PickedOwner || owner == maps.HighlightedOwner));

    /// <summary>The filter takes priority: with only one owner on the map, there is nobody to stand out from.</summary>
    private byte OwnerAlpha(long owner) => maps.PickedOwner is not null ? Strong : maps.HighlightedOwner is not { } highlighted ? Weak : owner == highlighted ? Highlighted : Faint;

    private IEnumerable<BackgroundMark> Fights(DateTimeOffset now) => (world.Campaigns?.Campaigns ?? []).Where(campaign => campaign.Start - now <= SystemClaim.SoonThreshold)
        .Select(campaign => new BackgroundMark(campaign.System, ValueColours.Campaign.WithAlpha(campaign.HasStarted(now) ? (byte)160 : Strong)));

    private IEnumerable<BackgroundMark> LaterFights(DateTimeOffset now) => (world.Campaigns?.Campaigns ?? []).Where(campaign => campaign.Start - now > SystemClaim.SoonThreshold)
        .Select(campaign => new BackgroundMark(campaign.System, ValueColours.Campaign.WithAlpha(Weak)));

    /// <summary>The nodes of a sov campaign can be anywhere in its constellation.</summary>
    private IEnumerable<BackgroundMark> AroundFights(DateTimeOffset now)
    {
        var constellations = (world.Campaigns?.Campaigns ?? []).Where(campaign => campaign.HasStarted(now)).Select(campaign => campaign.Constellation).ToHashSet();
        return constellations.Count == 0 ? [] : maps.Data.Systems.Where(system => constellations.Contains(system.Constellation)).Select(system => new BackgroundMark(system.Id, ValueColours.Campaign.WithAlpha(Weak)));
    }
}
