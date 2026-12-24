using System.Collections.Immutable;
using SMTx.Core.Characters;
using SMTx.Core.Organisations;
using SMTx.Core.Ships;

namespace SMTx.Core.Scans;

/// <summary>A pilot from a pasted list.</summary>
public sealed record Pilot(CharacterId Id, string Name, Affiliation Affiliation);

/// <summary>What the player noted about a pilot. Saved by name, so never rename one.</summary>
[Flags]
public enum PilotTags
{
    None = 0,
    FleetCommander = 1,
    CloakyCamper = 2,
    JumpFreighterHunter = 4,
    Ganker = 8,
}

public enum ThreatLevel
{
    Low,
    Medium,
    High,
}

/// <summary>How a pilot likes to fight.</summary>
public enum FightStyle
{
    /// <summary>Too few fights to say.</summary>
    Unknown,
    Fleet,
    Alone,
    Mixed,
}

/// <param name="Uses">In how many kills the pilot flew it.</param>
public readonly record struct UsualShip(ShipId Ship, int Uses);

/// <summary>What is known of a pilot's fights. The rules for what it means are those of SLH, Slazanger's tool for local lists.</summary>
/// <param name="SoloKills">Kills made alone.</param>
/// <param name="Destroyed">The worth of the ships that the pilot helped to destroy, in ISK.</param>
/// <param name="Gang">From 0 to 100: how many of the kills were made with others.</param>
/// <param name="Alone">From 0 to 100: how many of the kills were made alone.</param>
/// <param name="Ships">The most used first.</param>
/// <param name="CynoLosses">How many of the losses were force recons, stealth bombers and black ops: the ships that usually light a cynosural field for a fleet.</param>
/// <param name="FliesMonitor">The pilot is seen in the ship that is made for fleet commanders.</param>
/// <param name="Hours">Kills in each hour of the day in UTC, over all time. 24 numbers, or none if it is not known.</param>
public sealed record PilotRecord(int Kills, int Losses, int SoloKills, double Destroyed, int Gang, int Alone, ImmutableArray<UsualShip> Ships, int CynoLosses, bool FliesMonitor, ImmutableArray<int> Hours)
{
    public const int HoursOfDay = 24;

    private const int High = 70, Medium = 40, MostThreat = 99;
    private const int FewestFights = 10, FleetGang = 70, FleetAlone = 20, SoloAlone = 40, ManySoloKills = 10;
    private const int FewestCynoLosses = 5, CynoGang = 75, MostCynoSoloKills = 5;
    private const double CynoShare = 0.25, BusyShare = 0.55;

    public static PilotRecord None { get; } = new(0, 0, 0, 0, 0, 0, [], 0, false, []);

    public int Fights => Kills + Losses;

    /// <summary>From 0 to 99. It counts how much a pilot destroyed as well as how seldom they lose, so that somebody with one lucky kill is no threat.</summary>
    public int Threat => (int)Math.Clamp(
        (int)(SoloKills * 0.75) + (Kills / 5) + (int)(Math.Log10(Math.Max(Destroyed, 0) + 1) * 0.18) + Math.Truncate((Losses > 0 ? (double)Kills / Losses : Kills) * 8), 0, MostThreat);

    public ThreatLevel Level => Threat switch { >= High => ThreatLevel.High, >= Medium => ThreatLevel.Medium, _ => ThreatLevel.Low };

    public FightStyle Style => Fights < FewestFights ? FightStyle.Unknown
        : Gang >= FleetGang && Alone <= FleetAlone ? FightStyle.Fleet
        : Alone >= SoloAlone || SoloKills >= ManySoloKills ? FightStyle.Alone
        : FightStyle.Mixed;

    /// <summary>A guess: one who flies with fleets, and loses such ships again and again. Whether there was a cyno on them would take a request for each loss.</summary>
    public bool MayLightCyno => Losses >= FewestCynoLosses && CynoLosses >= Losses * CynoShare && Gang >= CynoGang && SoloKills <= MostCynoSoloKills;

    /// <summary>The hour of the day with the most kills. Null without any.</summary>
    public int? BusiestHour => Hours.IsDefaultOrEmpty || Hours.Max() is 0 ? null : Hours.IndexOf(Hours.Max());

    /// <summary>The pilot kills about as much in this hour of the day as in their best one.</summary>
    public bool IsBusyAt(DateTimeOffset time) => BusiestHour is { } best && Hours[time.UtcDateTime.Hour] >= Hours[best] * BusyShare;
}
