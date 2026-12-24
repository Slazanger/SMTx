using System.Net;
using SMTx.Core.Routes;
using SMTx.Core.Sources;
using SMTx.Eve.EveScout;
using SMTx.Eve.Web;
using SMTx.Tests.Shared;

namespace SMTx.Eve.Tests.Travel;

public sealed class EveScoutTests
{
    private const string Page = "/v2/public/signatures", Hole = """
        {"id":"7","created_by_name":"Example Scout","signature_type":"wormhole","wh_exits_outward":true,"wh_type":"Q063","max_ship_size":"xlarge","expires_at":"2026-12-24T06:00:00.000Z","remaining_hours":11,
         "out_system_id":31000005,"out_system_name":"Thera","out_signature":"AAA-100","in_system_id":30002813,"in_system_class":"ls","in_system_name":"Tama","in_region_id":10000033,"in_region_name":"The Citadel","in_signature":"BBB-200"}
        """;

    private readonly ManualTime _time = new();
    private readonly FakeWeb _web = new();
    private readonly Poll<WormholeList> _poll;

    public EveScoutTests() => _poll = new EveScoutSource(new WebSender(new HttpMessageInvoker(_web), "1.2.3", _time), _time).CreatePoll();

    [Fact]
    public void Reads_both_sides_and_asks_only_for_changes()
    {
        _web.Put(Page, $"""[{Hole},{Hole.Replace("\"wormhole\"", "\"unknown\"", StringComparison.Ordinal)},{Hole.Replace("31000005", "31000006", StringComparison.Ordinal)},{Hole.Replace("30002813", "null", StringComparison.Ordinal)},{Hole.Replace("\"2026-12-24T06:00:00.000Z\"", "null", StringComparison.Ordinal)}]""", HttpStatusCode.OK, "ETag: \"a\"");
        _poll.Want(true);
        _time.Advance(1);
        var hole = Assert.Single(_poll.Value!.Links);
        Assert.Equal((RouteFinder.Thera, "AAA-100", 30002813, "Tama", "BBB-200", HoleSize.ExtraLarge), (hole.Hub, hole.HubSignature, hole.System.Value, hole.SystemName, hole.Signature, hole.Size));
        Assert.DoesNotContain("Example Scout", hole.ToString(), StringComparison.Ordinal);
        Assert.Equal("SMTx/1.2.3 (+https://github.com/Slazanger/SMTx-releases)", _web.Requests[0].Headers["User-Agent"]);

        _web.Put(Page, "", HttpStatusCode.NotModified);
        _time.Advance(290);
        Assert.Single(_web.Requests);
        _time.Advance(60);
        Assert.Equal((2, "\"a\"", SourceState.Live), (_web.Requests.Count, _web.Requests[1].Headers["If-None-Match"], _poll.Status.State));
        Assert.Single(_poll.Value!.Links);
    }

    [Theory]
    [InlineData("<html>", HttpStatusCode.OK)]
    [InlineData("""[{"id":"1"}]""", HttpStatusCode.OK)]
    [InlineData("", HttpStatusCode.BadGateway)]
    public void Says_when_it_does_not_work(string body, HttpStatusCode status)
    {
        _web.Put(Page, body, status);
        _poll.Want(true);
        _time.Advance(1);
        Assert.Equal(SourceState.Unavailable, _poll.Status.State);
        Assert.Contains("api.eve-scout.com", _poll.Status.Problem, StringComparison.Ordinal);
    }

    [Fact]
    public void Only_open_holes_that_the_ship_fits_through_are_a_way()
    {
        var now = _time.GetUtcNow();
        var list = new WormholeList(now,
        [
            new("1", RouteFinder.Thera, "", new(30002813), "Tama", "", "", HoleSize.Medium, now.AddHours(1)),
            new("2", RouteFinder.Turnur, "", new(30000142), "Jita", "", "", null, now.AddHours(1)),
            new("3", RouteFinder.Thera, "", new(30004759), "1DQ1-A", "", "", HoleSize.Capital, now),
        ]);
        Assert.Equal([LinkKind.Thera, LinkKind.Thera], list.Travel(now, HoleSize.Medium, thera: true, turnur: true).Select(link => link.Kind));
        Assert.Equal(4, list.Travel(now, HoleSize.Small, thera: true, turnur: true).Count());
        Assert.Empty(list.Travel(now, HoleSize.Large, thera: true, turnur: true));
        Assert.Empty(list.Travel(now, HoleSize.Small, thera: false, turnur: false));
    }
}
