using System.Net;
using SMTx.Core.Organisations;
using SMTx.Core.Scans;
using SMTx.Eve.Esi;
using SMTx.Eve.Pilots;
using SMTx.Eve.Web;
using SMTx.Tests.Shared;

namespace SMTx.Eve.Tests.Pilots;

public sealed class PilotTests
{
    private readonly FakeWeb _web = new();
    private readonly ManualTime _time = new();
    private readonly WebSender _sender;

    public PilotTests() => _sender = new WebSender(new HttpMessageInvoker(_web), "1.2.3", _time);

    [Fact]
    public async Task Names_become_pilots_with_their_corporation_and_alliance()
    {
        _web.Put("/universe/ids", """{"characters":[{"id":90000001,"name":"Example Pilot"},{"id":90000002,"name":"Other Pilot"}],"corporations":[{"id":98000009,"name":"Nobody Known"}]}""");
        _web.Put("/characters/affiliation", """[{"character_id":90000001,"corporation_id":98000001,"alliance_id":99000001},{"character_id":90000002,"corporation_id":98000002}]""");

        var found = await new PilotSearch(new EsiClient(_sender, _time)).FindAsync(["example pilot", "Other Pilot", "Nobody Known"], TestContext.Current.CancellationToken);

        Assert.Equal([new(new(90000001), "Example Pilot", new Affiliation(new(98000001), new(99000001))), new Pilot(new(90000002), "Other Pilot", new Affiliation(new(98000002), null))], found.Pilots);
        Assert.Equal(["Nobody Known"], found.Unknown);
        Assert.Equal("[90000001,90000002]", _web.Requests[1].Body);
    }

    [Fact]
    public async Task A_long_list_goes_in_parts_and_a_list_of_strangers_needs_no_second_question()
    {
        _web.Put("/universe/ids", "{}");
        var found = await new PilotSearch(new EsiClient(_sender, _time)).FindAsync([.. Enumerable.Range(0, 501).Select(i => $"Example {i}")], TestContext.Current.CancellationToken);
        Assert.Equal((0, 501, 2), (found.Pilots.Length, found.Unknown.Length, _web.Requests.Count));
    }

    [Fact]
    public async Task Pilots_are_asked_for_one_by_one_with_pauses_and_only_once()
    {
        _web.Put("characterID/1/kills/", Stats);
        _web.Put("characterID/2/kills/", """{"type":"characterID","id":2,"groups":[],"topAllTime":[]}""");
        var records = new PilotRecords(_sender, _time);
        int told = 0;

        var load = records.LoadAsync([new(1), new(2)], () => told++, TestContext.Current.CancellationToken);
        Assert.Equal((1, false), (told, load.IsCompleted));
        _time.Advance(1.4);
        Assert.Equal(1, told);
        _time.Advance(0.2);
        await load;

        var one = records.Find(new(1))!;
        Assert.Equal((120, 10, 5, 15000000000.25, 86, 12), (one.Kills, one.Losses, one.SoloKills, one.Destroyed, one.Gang, one.Alone));
        Assert.Equal((4, true, true), (one.CynoLosses, one.MayLightCyno, one.FliesMonitor));
        Assert.Equal((24, 3, 5, 19), (one.Hours.Length, one.Hours[1], one.Hours[19], one.BusiestHour!.Value));
        Assert.Equal([new(new(11176), 40), new UsualShip(new(587), 12)], one.Ships);
        Assert.Equal((0, null), (records.Find(new(2))!.Fights, records.Find(new(2))!.BusiestHour));
        await records.LoadAsync([new(1), new(2)], () => { }, TestContext.Current.CancellationToken);
        Assert.Equal(2, _web.Requests.Count);
        Assert.All(_web.Requests, request => Assert.Equal("SMTx/1.2.3 (+https://github.com/Slazanger/SMTx-releases)", request.Headers["User-Agent"]));
    }

    [Fact]
    public async Task It_stops_when_zkillboard_wants_fewer_requests()
    {
        _web.Put("characterID/1/kills/", "", HttpStatusCode.TooManyRequests, "Retry-After: 60");
        var error = await Assert.ThrowsAsync<SourceException>(() => new PilotRecords(_sender, _time).LoadAsync([new(1), new(2)], () => { }, TestContext.Current.CancellationToken));
        Assert.Equal((true, _time.GetUtcNow().AddMinutes(1)), (error.IsPause, error.RetryAt!.Value));
        Assert.Single(_web.Requests);
    }

    [Theory]
    [InlineData("""{"error":"Invalid character"}""")]
    [InlineData("<html>")]
    public void An_error_inside_an_answer_is_one(string body) => Assert.Throws<SourceException>(() => PilotRecords.Read(System.Text.Encoding.UTF8.GetBytes(body)));

    [Fact]
    public void Without_recent_ships_those_of_all_time_count_but_no_capsules()
    {
        var record = PilotRecords.Read("""{"shipsDestroyed":5,"topShips":[],"topAllTime":[{"type":"character","data":[]},{"type":"ship","data":[{"kills":9,"isk":1.5,"shipTypeID":670},{"kills":3,"isk":1.5,"shipTypeID":587}]}]}"""u8.ToArray());
        Assert.Equal([new UsualShip(new(587), 3)], record.Ships);
        Assert.Empty(record.Hours);
    }

    private const string Stats = """
        {"type":"characterID","id":1,"shipsDestroyed":120,"shipsLost":10,"soloKills":5,"iskDestroyed":15000000000.25,"dangerRatio":89,"gangRatio":86,"soloRatio":12.4,
         "groups":{"25":{"groupID":25,"shipsLost":6,"shipsDestroyed":90},"833":{"groupID":833,"shipsLost":3},"834":{"groupID":834,"shipsLost":1},"898":{"groupID":898,"shipsDestroyed":4}},
         "topAllTime":[{"type":"ship","data":[{"kills":1,"shipTypeID":45534}]}],"activity":{"max":4,"0":{"1":2,"19":4},"6":{"1":1,"19":1},"days":["Sun"]},
         "topShips":[{"shipTypeID":587,"groupID":25,"appearances":12,"kills":10,"losses":2},{"shipTypeID":11176,"groupID":831,"appearances":40,"kills":40,"losses":0},{"shipTypeID":670,"groupID":29,"appearances":99}]}
        """;
}
