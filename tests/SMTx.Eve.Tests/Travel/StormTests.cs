using System.Net;
using SMTx.Core.Maps;
using SMTx.Core.Sources;
using SMTx.Core.Universe;
using SMTx.Eve.EveScout;
using SMTx.Eve.Web;
using SMTx.Tests.Shared;

namespace SMTx.Eve.Tests.Travel;

public sealed class StormTests
{
    private const string Page = "/v2/public/observations", One = """
        {"id":"6357","created_at":"2026-12-22T16:46:14.000Z","created_by_id":1,"created_by_name":"Example Scout","observation_type":"electric_a","observation_category":"storm","system_id":30000142,"system_name":"Jita"}
        """;

    private readonly ManualTime _time = new();
    private readonly FakeWeb _web = new();
    private readonly Poll<StormList> _poll;

    public StormTests() => _poll = new StormSource(new WebSender(new HttpMessageInvoker(_web), "1.2.3", _time), new JumpMap(ShippedMap.Load()), _time).CreatePoll();

    [Fact]
    public void Odd_entries_do_not_stop_the_storms()
    {
        string elsewhere = One.Replace("30000142", "31999999", StringComparison.Ordinal);
        _web.Put(Page, $$"""[{"observation_category":"space_oddity"},null,{{elsewhere}},{{One}}]""");
        _poll.Want(true);
        _time.Advance(1);
        Assert.Contains(new SystemId(30000142), _poll.Value!.Effects.Keys);
    }

    [Fact]
    public void Storms_reach_three_jumps_and_are_strong_next_to_the_center()
    {
        _web.Put(Page, $"[{One},{One.Replace("electric_a", "gamma_b", StringComparison.Ordinal).Replace("30000142", "30000144", StringComparison.Ordinal)},{One.Replace("electric_a", "toms_shuttle", StringComparison.Ordinal)},{One.Replace("\"storm\"", "\"space_oddity\"", StringComparison.Ordinal)}]", HttpStatusCode.OK, "ETag: \"a\"");
        _poll.Want(true);
        _time.Advance(1);

        var list = _poll.Value!;
        Assert.Equal([(StormKind.Electric, 30000142), (StormKind.Gamma, 30000144)], list.Storms.Select(storm => (storm.Kind, storm.Center.Value)));
        Assert.Equal([(StormKind.Electric, 0, true), (StormKind.Gamma, 1, true)], list.Effects[new(30000142)].Select(effect => (effect.Storm.Kind, effect.Jumps, effect.IsStrong)));
        Assert.All(list.Effects.Values.SelectMany(effects => effects), effect => Assert.InRange(effect.Jumps, 0, 3));
        Assert.Contains(list.Effects.Values, effects => effects.All(effect => !effect.IsStrong));
        Assert.DoesNotContain("Example Scout", list.Storms[0].ToString(), StringComparison.Ordinal);

        _web.Put(Page, "", HttpStatusCode.NotModified);
        _time.Advance(3500);
        Assert.Single(_web.Requests);
        _time.Advance(200);
        Assert.Equal(("\"a\"", 2), (_web.Requests[1].Headers["If-None-Match"], _poll.Value!.Storms.Length));
    }

    [Theory]
    [InlineData("<html>", HttpStatusCode.OK)]
    [InlineData("", HttpStatusCode.BadGateway)]
    public void Says_when_it_does_not_work(string body, HttpStatusCode status)
    {
        _web.Put(Page, body, status);
        _poll.Want(true);
        _time.Advance(1);
        Assert.Equal(SourceState.Unavailable, _poll.Status.State);
    }
}
