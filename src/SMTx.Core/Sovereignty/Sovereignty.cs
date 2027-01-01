using System.Collections.Frozen;
using System.Collections.Immutable;
using SMTx.Core.Maps;
using SMTx.Core.Organisations;

namespace SMTx.Core.Sovereignty;

public enum Vulnerability
{
    No,

    /// <summary>Within the next half hour.</summary>
    Soon,

    Now,
}

/// <summary>The owner of a system: an alliance, or one of EVE's own factions.</summary>
/// <param name="Defence">The activity defence multiplier (ADM), from 1 to 6. The higher it is, the longer an attack takes.</param>
/// <param name="VulnerableFrom">When the Sovereignty Hub can next be attacked.</param>
public sealed record SystemClaim(
    SystemId System,
    AllianceId? Alliance = null,
    CorporationId? Corporation = null,
    FactionId? Faction = null,
    double? Defence = null,
    int Strategic = 0,
    int Military = 0,
    int Industrial = 0,
    bool IsCapital = false,
    DateTimeOffset? Since = null,
    DateTimeOffset? VulnerableFrom = null,
    DateTimeOffset? VulnerableUntil = null)
{
    public static readonly TimeSpan SoonThreshold = TimeSpan.FromMinutes(30);

    /// <summary>The ID of the alliance, or else of the faction. Null if nobody holds the system.</summary>
    public long? Owner => Alliance?.Value ?? Faction?.Value;

    /// <summary>Whether the system can be attacked at a given time. A window that has ended counts as no, until the server announces the next one.</summary>
    public Vulnerability VulnerabilityAt(DateTimeOffset now) =>
        VulnerableFrom is not { } from || VulnerableUntil is not { } until || now >= until ? Vulnerability.No
        : now >= from ? Vulnerability.Now
        : from - now <= SoonThreshold ? Vulnerability.Soon
        : Vulnerability.No;
}

public sealed record SovereigntyMap(DateTimeOffset Time, FrozenDictionary<SystemId, SystemClaim> Claims)
{
    public SystemClaim? Find(SystemId system) => Claims.GetValueOrDefault(system);
}

public enum CampaignKind
{
    SovereigntyHub,
    TerritorialClaimUnit,
    Station,
    StationFreeport,
    Other,
}

/// <summary>A fight over a structure: both sides capture nodes in the constellation until one side has the whole score.</summary>
/// <param name="AttackerScore">From 0 to 1. Null while the server does not report it.</param>
public sealed record Campaign(
    long Id, SystemId System, ConstellationId Constellation, CampaignKind Kind, DateTimeOffset Start, AllianceId? Defender, double? DefenderScore, double? AttackerScore)
{
    /// <summary>How much the score moves for each captured node.</summary>
    private const double Node = 0.07;

    public bool HasStarted(DateTimeOffset now) => now >= Start;

    /// <summary>About how many more nodes the attackers need if the defender captures none. Null while the score is unknown.</summary>
    public int? NodesToWin => Nodes(DefenderScore ?? 1 - AttackerScore);

    /// <summary>The same for the defender.</summary>
    public int? NodesToDefend => Nodes(AttackerScore ?? 1 - DefenderScore);

    // Rounded first, because seven nodes are not exactly 0.49.
    private static int? Nodes(double? score) => score is { } left ? (int)Math.Ceiling(Math.Round(left / Node, 6)) : null;
}

public sealed record CampaignList(DateTimeOffset Time, ImmutableArray<Campaign> Campaigns);
