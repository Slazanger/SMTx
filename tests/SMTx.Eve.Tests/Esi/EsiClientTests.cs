using System.Net;
using SMTx.Core.Sources;
using SMTx.Eve.Esi;
using SMTx.Eve.Web;
using SMTx.Tests.Shared;

namespace SMTx.Eve.Tests.Esi;

public sealed class EsiClientTests
{
    private const string Status = """{"players":23456,"server_version":"3001","start_time":"2026-12-23T11:01:00Z"}""";

    private readonly ManualTime _time = new();
    private readonly FakeWeb _web = new();
    private readonly EsiClient _esi;

    public EsiClientTests() => _esi = new EsiClient(new WebSender(new HttpMessageInvoker(_web), "1.2.3", _time), _time);

    [Fact]
    public async Task Says_which_app_asks_and_which_version_of_ESI_it_knows()
    {
        _web.Put("/status", Status);
        await Ask();

        var headers = _web.Requests[0].Headers;
        Assert.Equal("SMTx/1.2.3 (+https://github.com/Slazanger/SMTx)", headers["User-Agent"]);
        Assert.Equal(EsiClient.CompatibilityDate, headers["X-Compatibility-Date"]);
    }

    [Fact]
    public async Task Asks_again_only_after_the_answer_expired_and_then_only_for_changes()
    {
        _web.Put("/status", Status, HttpStatusCode.OK, $"Expires: {In(30)}", "ETag: \"one\"", "Last-Modified: Wed, 23 Dec 2026 17:59:50 GMT");
        var first = await Ask();
        Assert.Equal((23456, _time.GetUtcNow().AddSeconds(-10)), (first.Value.Players, first.Time));
        await Ask();
        Assert.Single(_web.Requests);

        _time.Advance(31);
        _web.Put("/status", "", HttpStatusCode.NotModified, $"Expires: {In(30)}");
        Assert.Equal(23456, (await Ask()).Value.Players);
        Assert.Equal("\"one\"", _web.Requests[1].Headers["If-None-Match"]);
        await Ask();
        Assert.Equal(2, _web.Requests.Count);
    }

    [Fact]
    public async Task Holds_back_before_the_tokens_of_a_group_run_out()
    {
        _web.Put("/status", Status, HttpStatusCode.OK, "X-Ratelimit-Group: status", "X-Ratelimit-Limit: 600/15m", "X-Ratelimit-Remaining: 119");
        await Ask();
        _time.Advance(6);
        var pause = await Assert.ThrowsAsync<SourceException>(Ask);

        Assert.True(pause.IsPause);
        Assert.Single(_web.Requests);
        Assert.Equal([("status", "", 119, 600)], _esi.LimitsLeft);

        _time.Advance(60);
        await Ask();
        Assert.Equal(2, _web.Requests.Count);
    }

    [Fact]
    public async Task Waits_as_long_as_ESI_says_after_too_many_requests()
    {
        _web.Put("/status", "", HttpStatusCode.TooManyRequests, "X-Ratelimit-Group: status", "Retry-After: 120");
        var pause = await Assert.ThrowsAsync<SourceException>(Ask);
        Assert.Equal(_time.GetUtcNow().AddSeconds(120), pause.RetryAt);

        _time.Advance(119);
        await Assert.ThrowsAsync<SourceException>(Ask);
        Assert.Single(_web.Requests);
    }

    [Fact]
    public async Task Too_many_errors_stop_every_route()
    {
        _web.Put("/universe/system_kills", "[]", HttpStatusCode.OK, "X-Esi-Error-Limit-Remain: 29", "X-Esi-Error-Limit-Reset: 40");
        await AskKills();
        _time.Advance(6);
        await Assert.ThrowsAsync<SourceException>(AskKills); // near the error limit for routes without a group
        Assert.Single(_web.Requests);

        _time.Advance(41);
        _web.Put("/universe/system_kills", "", (HttpStatusCode)420, "X-Esi-Error-Limit-Reset: 30");
        await Assert.ThrowsAsync<SourceException>(AskKills);
        _web.Put("/status", Status, HttpStatusCode.OK, "X-Ratelimit-Group: status");
        Assert.True((await Assert.ThrowsAsync<SourceException>(Ask)).IsPause);
        Assert.Equal(2, _web.Requests.Count);

        _time.Advance(32);
        await Ask();
    }

    [Fact]
    public async Task Tells_what_is_wrong()
    {
        _web.Put("/status", """{"error":"The datasource tranquility is not available"}""", HttpStatusCode.ServiceUnavailable);
        Assert.Contains("not available", (await Assert.ThrowsAsync<SourceException>(Ask)).Message, StringComparison.Ordinal);
        _web.Put("/status", "<html>", HttpStatusCode.BadGateway);
        Assert.False((await Assert.ThrowsAsync<SourceException>(Ask)).IsRefusal);
        _web.Put("/status", """{"count":1}""");
        Assert.Contains("cannot be read", (await Assert.ThrowsAsync<SourceException>(Ask)).Message, StringComparison.Ordinal);
        _web.IsDown = true;
        Assert.Contains("No connection", (await Assert.ThrowsAsync<SourceException>(Ask)).Message, StringComparison.Ordinal);
    }

    private Task<EsiAnswer<StatusRecord>> Ask() => _esi.GetAsync("/status", EsiJson.Default.StatusRecord, TestContext.Current.CancellationToken);

    private Task<EsiAnswer<SystemKillsRecord[]>> AskKills() => _esi.GetAsync("/universe/system_kills", EsiJson.Default.SystemKillsRecordArray, TestContext.Current.CancellationToken);

    private string In(double seconds) => _time.GetUtcNow().AddSeconds(seconds).ToString("R");
}

public sealed class PollTests
{
    private readonly ManualTime _time = new();
    private readonly Queue<Func<Loaded<string>>> _answers = [];
    private readonly Poll<string> _poll;
    private int _asked;

    public PollTests() => _poll = new Poll<string>(_ =>
    {
        _asked++;
        var answer = _answers.Count > 1 ? _answers.Dequeue() : _answers.Peek();
        try
        {
            return Task.FromResult(answer());
        }
        catch (SourceException error)
        {
            return Task.FromException<Loaded<string>>(error);
        }
    }, _time, TimeSpan.FromHours(1), () => 0.5);

    [Fact]
    public void Asks_only_while_wanted_and_when_there_can_be_news()
    {
        Answer("one", next: 60);
        _time.Advance(100);
        Assert.Equal((0, SourceState.Off), (_asked, _poll.Status.State));

        _poll.Want(true);
        _time.Advance(1);
        Assert.Equal((1, "one", SourceState.Live), (_asked, _poll.Value, _poll.Status.State));
        _time.Advance(58);
        Assert.Equal(1, _asked);
        _time.Advance(2);
        Assert.Equal(2, _asked);

        _poll.Want(false);
        _poll.Want(true); // closing and reopening a panel does not send a new request
        _time.Advance(1);
        Assert.Equal(2, _asked);
        _poll.Want(false);
        _time.Advance(1000);
        Assert.Equal((2, "one", SourceState.Off), (_asked, _poll.Value, _poll.Status.State));
    }

    [Fact]
    public void Waits_longer_after_each_failure_and_keeps_the_last_value()
    {
        Answer("one", next: 60);
        _poll.Want(true);
        _time.Advance(0);
        _answers.Dequeue();
        _answers.Enqueue(() => throw new SourceException("Broken."));

        _time.Advance(60);
        Assert.Equal((2, SourceState.Live), (_asked, _poll.Status.State)); // a single failure can happen
        _time.Advance(10);
        Assert.Equal((3, SourceState.Unavailable, "Broken.", "one"), (_asked, _poll.Status.State, _poll.Status.Problem, _poll.Value));
        _time.Advance(19);
        Assert.Equal(3, _asked);
        _time.Advance(1);
        Assert.Equal(4, _asked);
        _time.Advance(3600);
        int slow = _asked;
        _time.Advance(3600);
        Assert.Equal(6, _asked - slow); // every ten minutes

        _poll.RetryNow();
        _time.Advance(0);
        Assert.Equal(slow + 7, _asked);
    }

    [Fact]
    public void A_refusal_is_not_asked_again_soon()
    {
        _answers.Enqueue(() => throw new SourceException("Gone.", HttpStatusCode.NotFound));
        _poll.Want(true);
        _time.Advance(899);
        Assert.Equal((1, SourceState.Unavailable), (_asked, _poll.Status.State));
        _time.Advance(2);
        Assert.Equal(2, _asked);
    }

    [Fact]
    public void Holding_back_is_not_a_failure()
    {
        Answer("one", next: 60);
        _poll.Want(true);
        _time.Advance(0);
        _answers.Dequeue();
        _answers.Enqueue(() => throw new SourceException("Waiting.", retryAt: _time.GetUtcNow().AddSeconds(100), isPause: true));
        _time.Advance(60);
        Assert.Equal((2, SourceState.Live), (_asked, _poll.Status.State));
        _time.Advance(99);
        Assert.Equal(2, _asked);
        _time.Advance(1);
        Assert.Equal(3, _asked);
        _time.Advance(3600);
        Assert.Equal(SourceState.Stale, _poll.Status.State);
    }

    private void Answer(string value, double next) => _answers.Enqueue(() => new Loaded<string>(value, _time.GetUtcNow(), _time.GetUtcNow().AddSeconds(next)));
}
