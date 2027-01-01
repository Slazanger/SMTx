using System.Runtime.CompilerServices;
using SMTx.App.Characters;
using SMTx.App.Live;
using SMTx.App.Maps;
using SMTx.App.Resources;
using SMTx.App.Scans;
using SMTx.App.Travel;
using SMTx.App.World;
using SMTx.Core.Maps;
using SMTx.Core.Organisations;
using SMTx.Core.Scans;
using SMTx.Core.Sovereignty;
using SMTx.Core.Universe;

namespace SMTx.App.Details;

/// <summary>What a piece of news is about, for the parts of the panel that have only some of it.</summary>
internal enum NewsKind
{
    Other,

    /// <summary>Kills and camps.</summary>
    Recent,

    /// <summary>Goes on now, for a while.</summary>
    Event,

    /// <summary>A way out that is no gate.</summary>
    Way,

    /// <summary>The player's characters have something there.</summary>
    Own,
}

/// <summary>What goes on in the system, as far as it is known.</summary>
public sealed class SystemNews(MapWorkspace maps, LiveData live, WorldData world, Situation situation, TravelService travel, ScanService scans, Navigation navigation) : DetailsPart(maps, navigation)
{
    // Made once and used for every list below, until something is different.
    private IReadOnlyList<(NewsKind Kind, Fact Fact)>? _news;

    /// <summary>All of it.</summary>
    public IReadOnlyList<Fact> All => Keep(News.Select(news => news.Fact));

    /// <summary>The part about kills and camps.</summary>
    public IReadOnlyList<Fact> Recent => Only(NewsKind.Recent);

    /// <summary>What a pilot who flies there wants to know first: kills, camps, and what goes on for a while.</summary>
    public IReadOnlyList<Fact> Events => Only(NewsKind.Recent, NewsKind.Event);

    /// <summary>Home stations and jump clones, as far as the map shows them.</summary>
    public IReadOnlyList<Fact> Own => Only(NewsKind.Own);

    /// <summary>Jump bridges and wormholes.</summary>
    public IReadOnlyList<Fact> Ways => Only(NewsKind.Way);

    /// <summary>Kills are read one by one, so there is a list of them.</summary>
    public bool HasKills => situation.HasKills;

    private IReadOnlyList<(NewsKind Kind, Fact Fact)> News => _news ??= System is { } system ? [.. NewsOf(system)] : [];

    protected override void Forget() => _news = null;

    private IReadOnlyList<Fact> Only(NewsKind kind, NewsKind? other = null, [CallerMemberName] string name = "") =>
        Keep(News.Where(news => news.Kind == kind || news.Kind == other).Select(news => news.Fact), name);

    /// <summary>What the active character thinks of the owner, and a line for each character who thinks otherwise. Empty if nobody is known to think anything.</summary>
    private string StandingsOf(SystemClaim claim)
    {
        var lines = new List<string>();
        if (situation.Standings is { } own)
        {
            string text = Say(own.Of(claim.Alliance, claim.Corporation));
            lines.Add(situation.HasSeveral ? $"{situation.Judge}: {text}" : text);
        }

        lines.AddRange(situation.Disagreeing(claim.Alliance, claim.Corporation).Select(other => $"{other.Name}: {Say(other.Standing)}"));
        return string.Join('\n', lines);

        static string Say(double? standing) => $"{WorldText.Of(Standings.LevelOf(standing))}{(standing is { } value ? $" ({value.ToString("+0.#;−0.#;0", Strings.Culture)})" : "")}";
    }

    private IEnumerable<(NewsKind Kind, Fact Fact)> NewsOf(SolarSystem system)
    {
        var now = situation.Moment;
        if (scans.Signatures.Of(system.Id).Signatures is { IsEmpty: false } signatures)
        {
            yield return (NewsKind.Other, new(Strings.PanelSignatures, Strings.Format(Strings.SignaturesCount, signatures.Length, signatures.Count(signature => signature.Kind == SignatureKind.Wormhole))));
        }

        foreach (var clones in situation.Clones.Where(clone => clone.System == system.Id).GroupBy(clone => clone.IsHome).OrderByDescending(clones => clones.Key))
        {
            yield return (NewsKind.Own, new(clones.Key ? Strings.HomeStation : Strings.JumpClones, string.Join('\n', clones.Select(clone =>
                string.Join(" · ", new[] { clone.Character, clone.Name, Maps.NameOf(clone.Place, world) }.OfType<string>())))));
        }

        foreach (var (label, text) in travel.Routes.Ways(system.Id, Maps, live.Now, travel.Routes.Traveller))
        {
            yield return (NewsKind.Way, new(label, text));
        }

        if (situation.Kills.Systems.TryGetValue(system.Id, out var kills))
        {
            yield return (NewsKind.Recent, new(Strings.LensIntel, $"{Strings.Format(Strings.ShipsAndPods, kills.Ships, kills.Pods)} · {kills.Last.ToLocalTime().ToString("t", Strings.Culture)}"));
        }

        foreach (var camp in situation.Kills.Camps.Where(camp => camp.System == system.Id))
        {
            string dangers = WorldText.Dangers(camp);
            yield return (NewsKind.Recent, new(Strings.PossibleCamp, $"{Maps.Name(camp.Gate)}: {Strings.Format(Strings.CampSays, camp.Victims, camp.Pilots)}{(dangers.Length > 0 ? $" · {dangers}" : "")}"));
        }

        if (world.Sovereignty?.Find(system.Id) is { } claim)
        {
            if (claim.Alliance is not null && StandingsOf(claim) is { Length: > 0 } standings)
            {
                yield return (NewsKind.Other, new(Strings.GroundStandings, standings));
            }

            if (claim.Defence is { } defence)
            {
                yield return (NewsKind.Other, new(Strings.Defence, $"{defence.ToString("0.0", Strings.Culture)}\n{Strings.Format(Strings.DefenceLevels, claim.Strategic, claim.Military, claim.Industrial)}"));
            }

            if (WorldText.Timer(claim, now) is { } timer)
            {
                yield return (NewsKind.Event, new(Strings.Vulnerable, timer));
            }
        }

        foreach (var campaign in (world.Campaigns?.Campaigns ?? []).Where(campaign => campaign.System == system.Id))
        {
            yield return (NewsKind.Event, new(Strings.Campaign, $"{WorldText.Of(campaign.Kind)}\n{WorldText.State(campaign, now)}"));
        }

        if (world.War?.Systems.GetValueOrDefault(system.Id) is { } war)
        {
            yield return (NewsKind.Event, new(Strings.LensWar, $"{Maps.Name(war.Occupier)} · {(war.Contest == Core.Factions.Contest.Vulnerable ? Strings.WarVulnerable : WorldText.Of(war.Position))}\n{Strings.Format(Strings.WarProgress, WorldText.Percent(war.Progress))}"));
        }

        foreach (var incursion in (world.Incursions?.Incursions ?? []).Where(incursion => incursion.Systems.Contains(system.Id)))
        {
            yield return (NewsKind.Event, new(Strings.Incursions, $"{WorldText.Of(incursion.State)} · {Strings.Format(Strings.IncursionInfluence, WorldText.Percent(incursion.Influence))}\n{Strings.Format(Strings.IncursionStaging, Maps.Name(incursion.Staging))}"));
        }

        foreach (var effect in world.Storms?.Effects.GetValueOrDefault(system.Id, []) ?? [])
        {
            yield return (NewsKind.Event, new(Strings.Storm, $"{WorldText.Of(effect.Storm.Kind)}\n{(effect.Jumps == 0 ? Strings.StormCenter : Strings.Format(effect.IsStrong ? Strings.StormStrong : Strings.StormWeak, Maps.Name(effect.Storm.Center), effect.Jumps))}"));
        }

        if (world.Hubs.Of(system.Id) is { IsEmpty: false } upgrades)
        {
            yield return (NewsKind.Other, new(Strings.LensUpgrades, string.Join('\n', upgrades.Select(WorldText.Of))));
        }

        foreach (var insurgency in (world.Insurgencies?.Insurgencies ?? []).SelectMany(insurgency => insurgency.Systems.Where(place => place.System == system.Id).Select(place => (insurgency.Pirates, Place: place))))
        {
            yield return (NewsKind.Event, new(Strings.Insurgencies, $"{Maps.Name(insurgency.Pirates)}\n{Strings.Format(Strings.CorruptionAndSuppression, WorldText.Percent(insurgency.Place.Corruption / 100), insurgency.Place.CorruptionStage, WorldText.Percent(insurgency.Place.Suppression / 100), insurgency.Place.SuppressionStage)}"));
        }
    }
}
