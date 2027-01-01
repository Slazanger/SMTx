using SMTx.Core.Kills;
using SMTx.Core.Maps;
using SMTx.Core.Organisations;
using SMTx.Tests.Shared;

namespace SMTx.App.Tests.World;

/// <summary>A small New Eden on a made-up internet, with a bit of everything, in the format that the real servers use.</summary>
internal static class FakeNewEden
{
    public static readonly SystemId Jita = new(30000142), Perimeter = new(30000144), Tama = new(30002813), Claimed = new(30004759), Next = new(30004760);

    public static FakeWeb Make()
    {
        var web = new FakeWeb();
        web.Put("/status", """{"players":23456,"server_version":"3001","start_time":"2026-12-23T11:01:00Z"}""");
        web.Put("/universe/system_kills", """[{"system_id":30000142,"ship_kills":12,"pod_kills":3,"npc_kills":40},{"system_id":30004759,"ship_kills":0,"pod_kills":0,"npc_kills":1540}]""");
        web.Put("/universe/system_jumps", """[{"system_id":30000142,"ship_jumps":2000},{"system_id":30000144,"ship_jumps":12400}]""");
        web.Put("/sovereignty/systems", """
            {"solar_systems":[
              {"solar_system_id":30000142,"claim":{"faction":{"faction_id":500001}}},
              {"solar_system_id":30004759,"claim":{"alliance":{"alliance_id":99000001,"corporation_id":98000001,
                "development":{"activity_defense_multiplier":5.8,"industrial_level":2,"military_level":5,"strategic_level":4},"is_capital_system":true,
                "sovereignty_hub":{"id":1040000000001,"vulnerability_window":{"start":"2026-12-23T18:20:00Z","end":"2026-12-23T21:30:00Z"}}}}},
              {"solar_system_id":30004760,"claim":{"alliance":{"alliance_id":99000002,"corporation_id":98000002,"is_capital_system":false}}}]}
            """);
        web.Put("/sovereignty/campaigns", """
            [{"campaign_id":2,"solar_system_id":30004759,"constellation_id":20000696,"event_type":"station_freeport","start_time":"2026-12-24T19:30:00Z"},
             {"campaign_id":1,"solar_system_id":30004760,"constellation_id":20000696,"event_type":"ihub_defense","start_time":"2026-12-23T17:00:00Z","defender_id":99000001,"defender_score":0.6,"attackers_score":0.4}]
            """);
        web.Put("/fw/systems", """
            [{"solar_system_id":30002813,"owner_faction_id":500004,"occupier_faction_id":500001,"contested":"contested","victory_points":1350,"victory_points_threshold":3000}]
            """);
        web.Put("/incursions", """
            [{"constellation_id":20000020,"faction_id":500019,"has_boss":true,"infested_solar_systems":[30000142,30000144],"influence":0.35,"staging_solar_system_id":30000144,"state":"mobilizing","type":"Incursion"}]
            """);
        web.Put("https://www.eveonline.com/api/warzone/insurgency", """
            [{"campaignId":70,"corruptionThresHold":3,"suppressionThresHold":4,"startDateTime":"2026-12-20T11:00:00Z","endDateTime":null,"pirateFactionId":500011,
              "originSolarSystem":{"id":30002813,"name":"Tama","security":0.3},
              "insurgencies":[{"corruptionPercentage":42.5,"corruptionState":2,"suppressionPercentage":10,"suppressionState":0,"solarSystem":{"id":30002813,"name":"Tama"}}]}]
            """);
        web.Put("/universe/names", """
            [{"id":99000001,"name":"Example Alliance","category":"alliance"},{"id":99000002,"name":"Other Alliance","category":"alliance"},{"id":98000001,"name":"Example Corporation","category":"corporation"},
             {"id":90000001,"name":"Example Victim","category":"character"},{"id":90000002,"name":"Example Attacker","category":"character"}]
            """);
        web.Put("/alliances/99000001", """{"name":"Example Alliance","ticker":"EXMPL"}""");
        web.Put("/alliances/99000002", """{"name":"Other Alliance","ticker":"OTHER"}""");
        web.Put("https://api.eve-scout.com/v2/public/signatures", """
            [{"id":"1","signature_type":"wormhole","wh_type":"Q063","max_ship_size":"medium","expires_at":"2026-12-24T06:00:00.000Z","out_system_id":31000005,"out_system_name":"Thera","out_signature":"AAA-100",
              "in_system_id":30002813,"in_system_name":"Tama","in_region_name":"The Citadel","in_signature":"BBB-200"},
             {"id":"2","signature_type":"wormhole","wh_type":"V898","max_ship_size":"large","expires_at":"2026-12-23T19:00:00.000Z","out_system_id":31000005,"out_system_name":"Thera","out_signature":"AAA-101",
              "in_system_id":30004759,"in_system_name":"1DQ1-A","in_region_name":"Delve","in_signature":"BBB-201"},
             {"id":"3","signature_type":"wormhole","wh_type":"X450","max_ship_size":null,"expires_at":"2026-12-24T06:00:00.000Z","out_system_id":30002086,"out_system_name":"Turnur","out_signature":"AAA-102",
              "in_system_id":31000001,"in_system_name":"J000001","in_region_name":"A-R00001","in_signature":"BBB-202"},
             {"id":"4","signature_type":"wormhole","wh_type":"X450","max_ship_size":"capital","expires_at":"2026-12-23T17:00:00.000Z","out_system_id":30002086,"out_system_name":"Turnur","out_signature":"AAA-103",
              "in_system_id":30000142,"in_system_name":"Jita","in_region_name":"The Forge","in_signature":"BBB-203"}]
            """);
        web.Put("sequence.json", """{"sequence":1000}""");
        return web;
    }

    /// <summary>A kill as zKillboard sends it.</summary>
    /// <param name="gate">The destination of the gate where it happened.</param>
    public static void Kill(this FakeWeb web, TestApp app, long number, SystemId system, double minutesAgo = 1, int ship = 587, int pilots = 1, SystemId? gate = null, long victim = 90000001, long alliance = 99000001)
    {
        var time = app.Time.GetUtcNow().AddMinutes(-minutesAgo);
        var place = gate is { } to ? app.Maps.Data.StargatesIn(system).Single(stargate => stargate.Destination == to).Position : new SpacePosition(1, 1, 1);
        string attackers = string.Join(',', Enumerable.Range(0, pilots).Select(i => $$"""{"character_id":{{90000002 + i}},"corporation_id":98000001,"alliance_id":99000002,"final_blow":{{(i == 0 ? "true" : "false")}},"ship_type_id":587}"""));
        web.Put($"/{number}.json", FormattableString.Invariant($$"""
            {"killmail_id":{{number}},"hash":"0","esi":{"killmail_time":"{{time:yyyy-MM-ddTHH:mm:ssZ}}","solar_system_id":{{system.Value}},"attackers":[{{attackers}}],
              "victim":{"alliance_id":{{alliance}},"character_id":{{victim}},"corporation_id":98000001,"ship_type_id":{{ship}},"items":[],"position":{"x":{{place.X}},"y":{{place.Y}},"z":{{place.Z}} } } },
             "zkb":{"locationID":1,"totalValue":125000000,"npc":false},"uploaded_at":{{time.ToUnixTimeSeconds()}},"sequence_id":{{number}}}
            """));
    }
}
