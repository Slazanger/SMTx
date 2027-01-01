using System.Net;
using SMTx.Core.Factions;
using SMTx.Core.Maps;
using SMTx.Core.Sources;
using SMTx.Core.Sovereignty;
using SMTx.Core.Universe;
using SMTx.Eve.Esi;
using SMTx.Eve.Insurgencies;
using SMTx.Eve.Web;
using SMTx.Tests.Shared;

namespace SMTx.Eve.Tests.Esi;

/// <summary>Uses answers in the format that ESI gave on 23 December 2026, shortened.</summary>
public sealed class PublicDataTests : IDisposable
{
    private readonly ManualTime _time = new();
    private readonly FakeWeb _web = new();
    private readonly WebSender _sender;
    private readonly EsiClient _esi;
    private readonly PublicData _data;

    public PublicDataTests()
    {
        _sender = new WebSender(new HttpMessageInvoker(_web), "1.2.3", _time);
        _esi = new EsiClient(_sender, _time);
        _data = new PublicData(_esi, ShippedMap.Load(), _time);
    }

    public void Dispose() => _data.Dispose();

    [Fact]
    public void Server()
    {
        _web.Put("/status", """{"players":23456,"server_version":"3001","start_time":"2026-12-23T11:01:00Z","vip":true}""");
        Assert.Equal(new ServerStatus(23456, "3001", new(2026, 12, 23, 11, 1, 0, TimeSpan.Zero), true), Load(_data.Server));
    }

    [Fact]
    public void Activity_puts_kills_and_jumps_together_and_forgets_quiet_systems()
    {
        _web.Put("/universe/system_kills", """[{"system_id":30000142,"ship_kills":12,"pod_kills":3,"npc_kills":40},{"system_id":30000144,"ship_kills":1,"pod_kills":0,"npc_kills":0}]""", HttpStatusCode.OK, $"Expires: {In(3600)}");
        _web.Put("/universe/system_jumps", """[{"system_id":30000142,"ship_jumps":2000},{"system_id":30002187,"ship_jumps":900}]""", HttpStatusCode.OK, $"Expires: {In(1800)}");
        var activity = Load(_data.Activity);
        Assert.Equal([new(12, 3, 40, 2000), new(1), new(Jumps: 900), default], Systems());

        _web.Put("/universe/system_kills", "[]", HttpStatusCode.OK, $"Expires: {In(7200)}");
        _time.Advance(1801); // the jumps are due, the kills are not
        Assert.Equal(3, _web.Requests.Count);
        _time.Advance(1801);
        activity = _data.Activity.Value!;
        Assert.Equal(0, activity[new(30000142)].ShipKills);

        SystemActivity[] Systems() => [.. new[] { 30000142, 30000144, 30002187, 30002053 }.Select(id => activity[new(id)])];
    }

    [Fact]
    public void Sovereignty_knows_owner_defence_and_the_next_window()
    {
        _web.Put("/sovereignty/systems", """
            {"solar_systems":[
              {"solar_system_id":30000142,"claim":{"faction":{"faction_id":500001}}},
              {"solar_system_id":30004759,"claim":{"alliance":{"alliance_id":99000001,"claimed_since":"2024-03-01T12:00:00Z","corporation_id":98000001,
                "development":{"activity_defense_multiplier":5.8,"industrial_level":2,"military_level":5,"strategic_level":4},"is_capital_system":true,
                "sovereignty_hub":{"id":1040000000001,"vulnerability_window":{"start":"2026-12-23T18:20:00Z","end":"2026-12-23T21:30:00Z"}}}}},
              {"solar_system_id":30004760,"claim":{"alliance":{"alliance_id":99000001,"corporation_id":98000001,"is_capital_system":false}}},
              {"solar_system_id":30004761,"claim":{"unclaimed":true}}]}
            """);
        var map = Load(_data.Sovereignty);

        Assert.Equal(FactionWar.Caldari, map.Find(new(30000142))!.Faction);
        var claim = map.Find(new(30004759))!;
        Assert.Equal((99000001, 98000001, 5.8, 4, 5, 2, true), (claim.Alliance!.Value.Value, claim.Corporation!.Value.Value, claim.Defence!.Value, claim.Strategic, claim.Military, claim.Industrial, claim.IsCapital));
        Assert.Equal(Vulnerability.Soon, claim.VulnerabilityAt(_time.GetUtcNow()));
        Assert.Null(map.Find(new(30004760))!.Defence);
        Assert.Null(map.Find(new(30004761)));
    }

    [Fact]
    public void Campaigns_are_in_the_order_of_their_start_and_not_asked_too_often()
    {
        _web.Put("/sovereignty/campaigns", """
            [{"campaign_id":2,"solar_system_id":30004759,"constellation_id":20000694,"event_type":"station_freeport","start_time":"2026-12-24T18:00:00Z"},
             {"campaign_id":1,"solar_system_id":30004760,"constellation_id":20000694,"event_type":"ihub_defense","start_time":"2026-12-23T17:00:00Z","defender_id":99000001,"defender_score":0.6,"attackers_score":0.4}]
            """);
        var campaigns = Load(_data.Campaigns).Campaigns;

        Assert.Equal([(1L, CampaignKind.SovereigntyHub, true), (2L, CampaignKind.StationFreeport, false)], campaigns.Select(campaign => (campaign.Id, campaign.Kind, campaign.HasStarted(_time.GetUtcNow()))));
        Assert.Equal((0.6, 0.4), (campaigns[0].DefenderScore, campaigns[0].AttackerScore));
        _time.Advance(28);
        Assert.Single(_web.Requests);
        _time.Advance(2);
        Assert.Equal(2, _web.Requests.Count);
    }

    [Fact]
    public void An_empty_faction_war_is_a_mistake_and_does_not_replace_the_last_one()
    {
        _web.Put("/fw/systems", """[{"solar_system_id":30002813,"owner_faction_id":500004,"occupier_faction_id":500001,"contested":"vulnerable","victory_points":3000,"victory_points_threshold":3000}]""", HttpStatusCode.OK, $"Expires: {In(1800)}");
        Assert.Equal((FactionWar.Caldari, Contest.Vulnerable, 1), (Load(_data.War).Systems[new(30002813)].Occupier, _data.War.Value!.Systems[new(30002813)].Contest, _data.War.Value.Systems[new(30002813)].Progress));

        _web.Put("/fw/systems", "[]");
        _time.Advance(1900);
        Assert.Equal(SourceState.Unavailable, _data.War.Status.State);
        Assert.Single(_data.War.Value.Systems);
    }

    [Fact]
    public void Incursions_that_ended_go_away()
    {
        _web.Put("/incursions", """[{"constellation_id":20000001,"faction_id":500019,"has_boss":true,"infested_solar_systems":[30000001,30000002],"influence":0.35,"staging_solar_system_id":30000002,"state":"mobilizing","type":"Incursion"}]""", HttpStatusCode.OK, $"Expires: {In(300)}");
        var incursion = Assert.Single(Load(_data.Incursions).Incursions);
        Assert.Equal((IncursionState.Mobilizing, 0.35, true, 2), (incursion.State, incursion.Influence, incursion.HasBoss, incursion.Systems.Length));

        _web.Put("/incursions", "[]");
        _time.Advance(301);
        Assert.Empty(_data.Incursions.Value!.Incursions);
    }

    [Fact]
    public void Insurgencies_come_from_the_website()
    {
        _web.Put("https://www.eveonline.com/api/warzone/insurgency", """
            [{"campaignId":70,"corruptionThresHold":3,"suppressionThresHold":4,"startDateTime":"2026-12-20T11:00:00Z","endDateTime":null,"pirateFactionId":500011,
              "originSolarSystem":{"id":30002813,"name":"Tama","security":0.3},
              "insurgencies":[{"corruptionPercentage":42.5,"corruptionState":2,"suppressionPercentage":10,"suppressionState":0,"solarSystem":{"id":30002813,"name":"Tama"}}]}]
            """);
        using var poll = new InsurgencySource(_sender, _time).CreatePoll();
        var insurgency = Assert.Single(Load(poll).Insurgencies);

        Assert.Equal((new FactionId(500011), new SystemId(30002813), 3, 4), (insurgency.Pirates, insurgency.Origin, insurgency.CorruptionGoal, insurgency.SuppressionGoal));
        Assert.Equal(new InsurgencySystem(new(30002813), 42.5, 2, 10, 0), Assert.Single(insurgency.Systems));

        _web.Put("https://www.eveonline.com/api/warzone/insurgency", "<!DOCTYPE html>");
        _time.Advance(901 + 15);
        Assert.Equal(SourceState.Unavailable, poll.Status.State);
        Assert.Single(poll.Value!.Insurgencies);
    }

    [Fact]
    public void Names_are_asked_for_together_and_remembered()
    {
        using var names = new NameService(_esi, _time);
        int changed = 0;
        names.Changed += () => changed++;
        _web.Put("/universe/names", """[{"id":99000001,"name":"Example Alliance","category":"alliance"},{"id":90000001,"name":"Example Pilot","category":"character"}]""");
        Assert.Null(names.Find(99000001));
        Assert.Null(names.Find(90000001));
        Assert.Null(names.Find(90000002));
        _time.Advance(1);

        Assert.Equal(("POST", "[99000001,90000001,90000002]"), (_web.Requests.Single().Method, _web.Requests[0].Body));
        Assert.Equal(("Example Alliance", "Example Pilot", null, 1), (names.Find(99000001), names.Find(90000001), names.Find(90000002), changed));

        _web.Put("/alliances/99000001", """{"name":"Example Alliance","ticker":"EXMPL","creator_id":1}""");
        Assert.Null(names.FindTicker(99000001));
        _time.Advance(5);
        Assert.Equal("EXMPL", names.FindTicker(99000001));
        Assert.Equal(2, _web.Requests.Count); // the alliance without a name is not requested again

        using var next = new NameService(_esi, _time);
        next.Remember(names.Known);
        Assert.Equal(("Example Pilot", "EXMPL"), (next.Find(90000001), next.FindTicker(99000001)));
    }

    [Fact]
    public void One_wrong_number_does_not_hide_the_other_names()
    {
        using var names = new NameService(_esi, _time);
        _web.Put("/universe/names", _ =>
        {
            long[] ids = System.Text.Json.JsonSerializer.Deserialize<long[]>(_web.Requests[^1].Body)!;
            return ids.Contains(90000037) ? FakeWeb.Answer("""{"error":"Ensure all IDs are valid before resolving."}""", System.Net.HttpStatusCode.NotFound)
                : FakeWeb.Answer($"[{string.Join(',', ids.Select(id => $$"""{"id":{{id}},"name":"Example {{id}}","category":"character"}"""))}]");
        });
        long[] all = [.. Enumerable.Range(90000001, 100).Select(i => (long)i)];
        Assert.All(all, id => Assert.Null(names.Find(id)));
        _time.Advance(30);
        Assert.Equal([90000037L], all.Where(id => names.Find(id) is null));
        int asked = _web.Requests.Count;
        Assert.InRange(asked, 5, 25);
        _time.Advance(30);
        Assert.Equal(asked, _web.Requests.Count);
    }

    private T Load<T>(Poll<T> poll)
        where T : class
    {
        poll.Want(true);
        _time.Advance(1);
        Assert.Equal((SourceState.Live, null), (poll.Status.State, poll.Status.Problem));
        return poll.Value!;
    }

    private string In(double seconds) => _time.GetUtcNow().AddSeconds(seconds).ToString("R");
}
