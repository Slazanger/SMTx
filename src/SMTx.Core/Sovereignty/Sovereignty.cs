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

/// <summary>Who holds a system: an alliance, or one of EVE's own factions.</summary>
/// <param name="Defence">The activity defence multiplier (ADM), from 1 to 6. The higher, the longer an attack takes.</param>
/// <param name="VulnerableFrom">When the sovereignty hub can be attacked next.</param>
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
    public static readonly TimeSpan SoonIs = TimeSpan.FromMinutes(30);

    /// <summary>Whether it can be attacked at a time. A window that is over counts as no, until the server names the next one.</summary>
    public Vulnerability VulnerabilityAt(DateTimeOffset now) =>
        VulnerableFrom is not { } from || VulnerableUntil is not { } until || now >= until ? Vulnerability.No
        : now >= from ? Vulnerability.Now
        : from - now <= SoonIs ? Vulnerability.Soon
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

/// <summary>A fight over a structure: both sides capture nodes in the constellation until one has the whole score.</summary>
/// <param name="AttackerScore">From 0 to 1. Null while the server does not say.</param>
public sealed record Campaign(
    long Id, SystemId System, ConstellationId Constellation, CampaignKind Kind, DateTimeOffset Start, AllianceId? Defender, double? DefenderScore, double? AttackerScore)
{
    public bool HasStarted(DateTimeOffset now) => now >= Start;
}

public sealed record CampaignList(DateTimeOffset Time, ImmutableArray<Campaign> Campaigns);
