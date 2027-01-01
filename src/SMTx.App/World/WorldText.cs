using System.Globalization;
using SMTx.App.Live;
using SMTx.App.Maps;
using SMTx.App.Resources;
using SMTx.Core.Factions;
using SMTx.Core.Kills;
using SMTx.Core.Maps;
using SMTx.Core.Organisations;
using SMTx.Core.Routes;
using SMTx.Core.Sovereignty;
using SMTx.Core.Universe;

namespace SMTx.App.World;

/// <summary>Describes things in New Eden in the player's language.</summary>
public static class WorldText
{
    /// <summary>Why data from the internet is not available yet.</summary>
    public static string WhyUnknown(WorldData world) => world.HasInternet ? Strings.ValueWaiting : Strings.ValueNoInternet;

    private const string Clock = "HH:mm";

    /// <summary>Short enough for a system's symbol on the map: at most four characters.</summary>
    public static string Short(int number) => number < 1000 ? number.ToString(CultureInfo.InvariantCulture)
        : number < 9950 ? (number / 1000.0).ToString("0.0", CultureInfo.InvariantCulture) + "k"
        : number < 999_500 ? Math.Round(number / 1000.0).ToString(CultureInfo.InvariantCulture) + "k"
        : Math.Round(number / 1_000_000.0).ToString(CultureInfo.InvariantCulture) + "M";

    /// <summary>With a sign, so that increases and decreases can be told apart without colour.</summary>
    public static string Signed(int number) => number.ToString("+#,0;−#,0;0", Strings.Culture);

    public static string Isk(double value) => value >= 1e9 ? Strings.Format(Strings.IskBillions, (value / 1e9).ToString("N1", Strings.Culture))
        : Strings.Format(Strings.IskMillions, (value / 1e6).ToString(value >= 1e7 ? "N0" : "N1", Strings.Culture));

    /// <summary>A time in EVE time, which players all over the world share.</summary>
    public static string Eve(DateTimeOffset time) => time.UtcDateTime.ToString(Clock, CultureInfo.InvariantCulture);

    /// <summary>A duration, in hours and minutes.</summary>
    public static string Length(TimeSpan time) => time.TotalHours >= 24 ? Strings.Format(Strings.DaysHours, (int)time.TotalDays, time.Hours)
        : time.TotalHours >= 1 ? Strings.Format(Strings.HoursMinutes, (int)time.TotalHours, time.Minutes)
        : Strings.Format(Strings.Minutes, (int)Math.Ceiling(time.TotalMinutes));

    public static string Percent(double part) => part.ToString("P0", Strings.Culture);

    public static string Name(this MapWorkspace maps, SystemId system) => maps.Data.Find(system)?.Name.In(maps.Language) ?? (system == RouteFinder.Thera ? "Thera" : system.ToString());

    public static string Name(this MapWorkspace maps, FactionId faction) => maps.Data.Find(faction)?.Name.In(maps.Language) ?? Strings.UnknownName;

    /// <summary>The name of a faction where a player alliance could also appear: as the owner of a system, or in a kill. It says that these are NPCs.</summary>
    public static string NpcName(this MapWorkspace maps, FactionId faction) => Strings.Format(Strings.NpcOwner, maps.Name(faction));

    /// <summary>Who holds a system. Null if nobody does.</summary>
    public static string? Owner(SystemClaim? claim, MapWorkspace maps, WorldData world) =>
        claim?.Alliance is { } alliance ? world.NameOf(alliance) ?? Strings.UnknownName
        : claim?.Faction is { } faction ? maps.NpcName(faction)
        : null;

    public static string? Timer(SystemClaim claim, DateTimeOffset now) => claim is not { VulnerableFrom: { } from, VulnerableUntil: { } until } || now >= until ? null
        : claim.VulnerabilityAt(now) == Vulnerability.Now ? Strings.Format(Strings.VulnerableNow, Eve(until), Length(until - now))
        : Strings.Format(Strings.VulnerableLater, Eve(from), Eve(until), Length(from - now));

    public static string Of(SecurityClass security) => security switch
    {
        SecurityClass.High => Strings.SecurityHigh,
        SecurityClass.Low => Strings.SecurityLow,
        _ => Strings.SecurityNull,
    };

    public static string Of(CampaignKind kind) => kind switch
    {
        CampaignKind.SovereigntyHub => Strings.CampaignHub,
        CampaignKind.TerritorialClaimUnit => Strings.CampaignClaim,
        CampaignKind.Station => Strings.CampaignStation,
        CampaignKind.StationFreeport => Strings.CampaignFreeport,
        _ => Strings.CampaignOther,
    };

    public static string State(Campaign campaign, DateTimeOffset now) => !campaign.HasStarted(now) ? Strings.Format(Strings.StartsIn, Length(campaign.Start - now), Eve(campaign.Start))
        : campaign.DefenderScore is { } score ? $"{Strings.Format(Strings.CampaignScore, Percent(score))}\n{Strings.Format(Strings.CampaignNodes, campaign.NodesToWin, campaign.NodesToDefend)}"
        : Strings.CampaignRunning;

    public static string Of(IncursionState state) => state switch
    {
        IncursionState.Established => Strings.IncursionEstablished,
        IncursionState.Mobilizing => Strings.IncursionMobilizing,
        _ => Strings.IncursionWithdrawing,
    };

    public static string Of(WarPosition position) => position switch
    {
        WarPosition.Frontline => Strings.WarFrontline,
        WarPosition.CommandOperations => Strings.WarCommand,
        _ => Strings.WarRearguard,
    };

    /// <summary>The kind of storm, and its effect.</summary>
    public static string Of(StormKind kind) => kind switch
    {
        StormKind.Electric => Strings.StormElectric,
        StormKind.Exotic => Strings.StormExotic,
        StormKind.Gamma => Strings.StormGamma,
        _ => Strings.StormPlasma,
    };

    public static string NameOf(StormKind kind) => kind switch
    {
        StormKind.Electric => Strings.StormNameElectric,
        StormKind.Exotic => Strings.StormNameExotic,
        StormKind.Gamma => Strings.StormNameGamma,
        _ => Strings.StormNamePlasma,
    };

    public static string Of(HubUpgrade upgrade) => upgrade.IsOnline switch
    {
        true => Strings.Format(Strings.UpgradeOnline, upgrade.FullName),
        false => Strings.Format(Strings.UpgradeOffline, upgrade.FullName),
        _ => upgrade.FullName,
    };

    public static string Of(StandingLevel level) => level switch
    {
        StandingLevel.Terrible => Strings.StandingTerrible,
        StandingLevel.Bad => Strings.StandingBad,
        StandingLevel.Good => Strings.StandingGood,
        StandingLevel.Excellent => Strings.StandingExcellent,
        _ => Strings.StandingNeutral,
    };

    /// <summary>Whose standings are shown. Null if there is only one character, or if none is active.</summary>
    public static string? Whose(LiveSituation situation) => situation.StandingsCharacter is not { } judge || !situation.HasSeveral ? null
        : Strings.Format(situation.StandingsOf(judge) is null ? Strings.StandingsUnknown : Strings.StandingsOf, judge);

    /// <summary>The standings of each character who disagrees with the active one about somebody. Empty if nobody does.</summary>
    public static string Disagreeing(LiveSituation situation, AllianceId? alliance, CorporationId? corporation) =>
        string.Join(" · ", situation.Disagreeing(alliance, corporation).Select(other => $"{other.Name}: {Of(Standings.LevelOf(other.Standing))}"));

    /// <summary>Describes somebody in a kill: the pilot and their alliance or corporation, as far as they are known.</summary>
    public static string Of(KillParty? party, MapWorkspace maps, WorldData world)
    {
        string? pilot = party?.Character is { } character ? world.NameOf(character.Value) ?? Strings.UnknownName : null;
        string? group = party?.Alliance is { } alliance ? world.NameOf(alliance) : party?.Corporation is { } corporation ? world.NameOf(corporation.Value) : party?.Faction is { } faction ? maps.NpcName(faction) : null;
        return (pilot, group) switch
        {
            ({ } one, { } other) => $"{one} ({other})",
            _ => pilot ?? group ?? Strings.UnknownName,
        };
    }

    public static string Ship(Kill kill, MapWorkspace maps, WorldData world) => ShipOf(kill.Victim, maps, world) ?? (kill.IsPod ? Strings.Pod : Strings.UnknownShip);

    /// <summary>The icon of the lost ship in the game's overview. Null if the app does not know it.</summary>
    public static string? OverviewOf(Kill kill, WorldData world) => kill.Victim.Ship is { } id ? world.Ships.Find(id)?.Icon : null;

    /// <summary>What makes a gatecamp more dangerous, in words. Empty if nothing does.</summary>
    public static string Dangers(GateCamp camp) =>
        string.Join(", ", new[] { camp.HasSmartbombs ? Strings.Smartbombs : null, camp.HasBubbles ? Strings.Bubbles : null }.OfType<string>());

    private static string? ShipOf(KillParty party, MapWorkspace maps, WorldData world) => party.Ship is { } id ? world.Ships.Find(id)?.Name.In(maps.Language) : null;
}
