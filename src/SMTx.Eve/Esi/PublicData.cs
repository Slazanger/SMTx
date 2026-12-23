using System.Collections.Frozen;
using System.Collections.Immutable;
using SMTx.Core.Factions;
using SMTx.Core.Maps;
using SMTx.Core.Organisations;
using SMTx.Core.Sovereignty;
using SMTx.Core.Universe;
using SMTx.Eve.Web;

namespace SMTx.Eve.Esi;

/// <summary>What ESI tells everybody about New Eden. Each kind is asked for only while something wants it.</summary>
public sealed class PublicData : IDisposable
{
    private static readonly TimeSpan BetweenCampaigns = TimeSpan.FromSeconds(30);

    private readonly EsiClient _esi;
    private readonly MapData _map;
    private readonly TimeProvider _time;

    public PublicData(EsiClient esi, MapData map, TimeProvider time)
    {
        (_esi, _map, _time) = (esi, map, time);
        Server = new(LoadServerAsync, time, TimeSpan.FromMinutes(5));
        Activity = new(LoadActivityAsync, time, TimeSpan.FromHours(3));
        Sovereignty = new(LoadSovereigntyAsync, time, TimeSpan.FromHours(1));
        Campaigns = new(LoadCampaignsAsync, time, TimeSpan.FromMinutes(10));
        War = new(LoadWarAsync, time, TimeSpan.FromHours(2));
        Incursions = new(LoadIncursionsAsync, time, TimeSpan.FromHours(1));
    }

    public Poll<ServerStatus> Server { get; }

    public Poll<ActivitySnapshot> Activity { get; }

    public Poll<SovereigntyMap> Sovereignty { get; }

    public Poll<CampaignList> Campaigns { get; }

    public Poll<FactionWar> War { get; }

    public Poll<IncursionList> Incursions { get; }

    public void Dispose()
    {
        Server.Dispose();
        Activity.Dispose();
        Sovereignty.Dispose();
        Campaigns.Dispose();
        War.Dispose();
        Incursions.Dispose();
    }

    private async Task<Loaded<ServerStatus>> LoadServerAsync(CancellationToken cancel)
    {
        var answer = await _esi.GetAsync("/status", EsiJson.Default.StatusRecord, cancel).ConfigureAwait(false);
        var status = answer.Value;
        return new(new ServerStatus(status.Players, status.ServerVersion ?? "", status.StartTime, status.Vip), answer.Time, answer.Expires);
    }

    private async Task<Loaded<ActivitySnapshot>> LoadActivityAsync(CancellationToken cancel)
    {
        var kills = await _esi.GetAsync("/universe/system_kills", EsiJson.Default.SystemKillsRecordArray, cancel).ConfigureAwait(false);
        var jumps = await _esi.GetAsync("/universe/system_jumps", EsiJson.Default.SystemJumpsRecordArray, cancel).ConfigureAwait(false);

        // Made from the answers alone: a system that is no longer in them is quiet again.
        var all = new Dictionary<SystemId, SystemActivity>();
        foreach (var system in kills.Value)
        {
            all[new(system.SystemId)] = new SystemActivity(system.ShipKills, system.PodKills, system.NpcKills);
        }

        foreach (var system in jumps.Value)
        {
            all[new(system.SystemId)] = all.GetValueOrDefault(new(system.SystemId)) with { Jumps = system.ShipJumps };
        }

        return new(new ActivitySnapshot(kills.Time, all.ToFrozenDictionary()), kills.Time, kills.Expires < jumps.Expires ? kills.Expires : jumps.Expires);
    }

    private async Task<Loaded<SovereigntyMap>> LoadSovereigntyAsync(CancellationToken cancel)
    {
        var answer = await _esi.GetAsync("/sovereignty/systems", EsiJson.Default.SovereigntyRecord, cancel).ConfigureAwait(false);
        var claims = new Dictionary<SystemId, SystemClaim>();
        foreach (var system in answer.Value.SolarSystems)
        {
            var id = new SystemId(system.SolarSystemId);
            if (system.Claim?.Alliance is { } alliance)
            {
                claims[id] = new SystemClaim(
                    id, new(alliance.AllianceId), new(alliance.CorporationId), null, alliance.Development?.ActivityDefenseMultiplier,
                    alliance.Development?.StrategicLevel ?? 0, alliance.Development?.MilitaryLevel ?? 0, alliance.Development?.IndustrialLevel ?? 0,
                    alliance.IsCapitalSystem, alliance.ClaimedSince, alliance.SovereigntyHub?.VulnerabilityWindow?.Start, alliance.SovereigntyHub?.VulnerabilityWindow?.End);
            }
            else if (system.Claim?.Faction is { } faction)
            {
                claims[id] = new SystemClaim(id, Faction: new(faction.FactionId));
            }
        }

        return new(new SovereigntyMap(answer.Time, claims.ToFrozenDictionary()), answer.Time, answer.Expires);
    }

    private async Task<Loaded<CampaignList>> LoadCampaignsAsync(CancellationToken cancel)
    {
        var answer = await _esi.GetAsync("/sovereignty/campaigns", EsiJson.Default.CampaignRecordArray, cancel).ConfigureAwait(false);
        ImmutableArray<Campaign> campaigns =
        [
            .. answer.Value.OrderBy(campaign => campaign.StartTime).ThenBy(campaign => campaign.CampaignId).Select(campaign => new Campaign(
                campaign.CampaignId, new(campaign.SolarSystemId), new(campaign.ConstellationId), KindOf(campaign.EventType), campaign.StartTime,
                campaign.DefenderId is { } defender ? new(defender) : null, campaign.DefenderScore, campaign.AttackersScore)),
        ];

        // It may be asked every five seconds, but nobody can read that fast.
        var next = _time.GetUtcNow() + BetweenCampaigns;
        return new(new CampaignList(answer.Time, campaigns), answer.Time, next > answer.Expires ? next : answer.Expires);
    }

    private async Task<Loaded<FactionWar>> LoadWarAsync(CancellationToken cancel)
    {
        var answer = await _esi.GetAsync("/fw/systems", EsiJson.Default.WarSystemRecordArray, cancel).ConfigureAwait(false);
        if (answer.Value.Length == 0)
        {
            throw new SourceException("ESI /fw/systems: the list is empty.");
        }

        var systems = answer.Value.Select(system => new WarSystem(
            new(system.SolarSystemId), new(system.OwnerFactionId), new(system.OccupierFactionId), system.Contested switch
            {
                "contested" => Contest.Contested,
                "vulnerable" => Contest.Vulnerable,
                "captured" => Contest.Captured,
                _ => Contest.Uncontested,
            },
            system.VictoryPoints, system.VictoryPointsThreshold, WarPosition.Rearguard)).ToList();
        return new(FactionWar.Create(answer.Time, systems, _map), answer.Time, answer.Expires);
    }

    private async Task<Loaded<IncursionList>> LoadIncursionsAsync(CancellationToken cancel)
    {
        var answer = await _esi.GetAsync("/incursions", EsiJson.Default.IncursionRecordArray, cancel).ConfigureAwait(false);
        return new(new IncursionList(answer.Time,
        [
            .. answer.Value.Select(incursion => new Incursion(
                new(incursion.ConstellationId), new(incursion.StagingSolarSystemId), [.. (incursion.InfestedSolarSystems ?? []).Select(system => new SystemId(system))],
                incursion.State switch
                {
                    "mobilizing" => IncursionState.Mobilizing,
                    "withdrawing" => IncursionState.Withdrawing,
                    _ => IncursionState.Established,
                },
                incursion.Influence, incursion.HasBoss, new(incursion.FactionId))),
        ]), answer.Time, answer.Expires);
    }

    private static CampaignKind KindOf(string? type) => type switch
    {
        "ihub_defense" => CampaignKind.SovereigntyHub,
        "tcu_defense" => CampaignKind.TerritorialClaimUnit,
        "station_defense" => CampaignKind.Station,
        "station_freeport" => CampaignKind.StationFreeport,
        _ => CampaignKind.Other,
    };
}
