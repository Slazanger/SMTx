using System.Text.Json.Serialization;

namespace SMTx.Eve.Esi;

// The format of ESI's answers, as of EsiClient.CompatibilityDate. Anything the app does not need is left out.
internal sealed record ErrorRecord(string? Error);

internal sealed record StatusRecord([property: JsonRequired] int Players, string? ServerVersion, DateTimeOffset StartTime, bool Vip);

internal sealed record SystemKillsRecord([property: JsonRequired] int SystemId, int ShipKills, int PodKills, int NpcKills);

internal sealed record SystemJumpsRecord([property: JsonRequired] int SystemId, int ShipJumps);

internal sealed record SovereigntyRecord([property: JsonRequired] SovereigntySystemRecord[] SolarSystems);

internal sealed record SovereigntySystemRecord([property: JsonRequired] int SolarSystemId, ClaimRecord? Claim);

/// <summary>Has one of the two, or neither if nobody holds the system.</summary>
internal sealed record ClaimRecord(FactionClaimRecord? Faction, AllianceClaimRecord? Alliance);

internal sealed record FactionClaimRecord(int FactionId);

internal sealed record AllianceClaimRecord(
    long AllianceId, long CorporationId, DateTimeOffset? ClaimedSince, bool IsCapitalSystem, DevelopmentRecord? Development, HubRecord? SovereigntyHub);

internal sealed record DevelopmentRecord(double ActivityDefenseMultiplier, int IndustrialLevel, int MilitaryLevel, int StrategicLevel);

internal sealed record HubRecord(long Id, WindowRecord? VulnerabilityWindow);

internal sealed record WindowRecord(DateTimeOffset Start, DateTimeOffset End);

internal sealed record CampaignRecord(
    [property: JsonRequired] long CampaignId, int SolarSystemId, int ConstellationId, string? EventType, DateTimeOffset StartTime,
    long? DefenderId, double? DefenderScore, double? AttackersScore);

internal sealed record WarSystemRecord(
    [property: JsonRequired] int SolarSystemId, int OwnerFactionId, int OccupierFactionId, string? Contested, int VictoryPoints, int VictoryPointsThreshold);

internal sealed record IncursionRecord(
    [property: JsonRequired] int ConstellationId, int StagingSolarSystemId, int[]? InfestedSolarSystems, string? State, double Influence, bool HasBoss, int FactionId);

internal sealed record NameRecord([property: JsonRequired] long Id, [property: JsonRequired] string Name, string? Category);

internal sealed record AllianceRecord([property: JsonRequired] string Name, [property: JsonRequired] string Ticker);

internal sealed record LocationRecord([property: JsonRequired] int SolarSystemId);

internal sealed record OnlineRecord([property: JsonRequired] bool Online);

internal sealed record FleetRecord([property: JsonRequired] long FleetId, [property: JsonRequired] long FleetBossId);

internal sealed record FleetMemberRecord([property: JsonRequired] long CharacterId, [property: JsonRequired] int SolarSystemId, int ShipTypeId);

internal sealed record ClonesRecord(ClonePlaceRecord? HomeLocation, [property: JsonRequired] JumpCloneRecord[] JumpClones, DateTimeOffset? LastCloneJumpDate);

/// <param name="LocationType">"station" or "structure".</param>
internal sealed record ClonePlaceRecord(long LocationId, string? LocationType);

internal sealed record JumpCloneRecord(
    [property: JsonRequired] long JumpCloneId, [property: JsonRequired] long LocationId, [property: JsonRequired] string LocationType, [property: JsonRequired] int[] Implants, string? Name);

internal sealed record AffiliationRecord([property: JsonRequired] long CorporationId, long? AllianceId, long CharacterId = 0);

internal sealed record ContactRecord([property: JsonRequired] long ContactId, string? ContactType, double Standing);

[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.SnakeCaseLower)]
[JsonSerializable(typeof(ErrorRecord))]
[JsonSerializable(typeof(StatusRecord))]
[JsonSerializable(typeof(SystemKillsRecord[]))]
[JsonSerializable(typeof(SystemJumpsRecord[]))]
[JsonSerializable(typeof(SovereigntyRecord))]
[JsonSerializable(typeof(CampaignRecord[]))]
[JsonSerializable(typeof(WarSystemRecord[]))]
[JsonSerializable(typeof(IncursionRecord[]))]
[JsonSerializable(typeof(NameRecord[]))]
[JsonSerializable(typeof(AllianceRecord))]
[JsonSerializable(typeof(LocationRecord))]
[JsonSerializable(typeof(OnlineRecord))]
[JsonSerializable(typeof(FleetRecord))]
[JsonSerializable(typeof(FleetMemberRecord[]))]
[JsonSerializable(typeof(AffiliationRecord[]))]
[JsonSerializable(typeof(ContactRecord[]))]
[JsonSerializable(typeof(ClonesRecord))]
[JsonSerializable(typeof(int[]))]
[JsonSerializable(typeof(long[]))]
internal sealed partial class EsiJson : JsonSerializerContext;
