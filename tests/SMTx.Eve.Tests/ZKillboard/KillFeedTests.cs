using System.Diagnostics;
using System.Net;
using SMTx.Core.Characters;
using SMTx.Core.Kills;
using SMTx.Core.Maps;
using SMTx.Core.Ships;
using SMTx.Core.Sources;
using SMTx.Eve.Web;
using SMTx.Eve.ZKillboard;
using SMTx.Tests.Shared;

namespace SMTx.Eve.Tests.ZKillboard;

public sealed class KillFeedTests : IDisposable
{
    private static readonly MapData Map = ShippedMap.Load();
    private static readonly ShipKinds Ships = new(ShippedMap.LoadShips());

    private readonly ManualTime _time = new();
    private readonly FakeWeb _web = new();
    private readonly List<Kill> _kills = [];
    private readonly KillFeed _feed;

    public KillFeedTests()
    {
        _feed = Create();
        _web.Put("sequence.json", """{"sequence":1000}""");
    }

    public void Dispose() => _feed.Dispose();

    [Fact]
    public void Starts_at_the_end_reads_the_last_half_hour_and_then_waits_for_more()
    {
        Kill(1000, minutesAgo: 0);
        Kill(999, minutesAgo: 20);
        Kill(998, minutesAgo: 31);
        Kill(997, minutesAgo: 40);
        _feed.Want(true);
        _time.Advance(3);

        Assert.Equal([1000L, 999, 998], _kills.Select(kill => kill.Id));
        Assert.Equal(1, _web.Count("sequence"));
        Assert.Equal(1, _web.Count("/1001.json"));
        Assert.Equal((SourceState.Live, 1000), (_feed.Status.State, _feed.Position!.Sequence));

        Kill(1001, minutesAgo: 0);
        _time.Advance(6);
        Assert.Equal(1001, _kills[^1].Id);
    }

    [Fact]
    public void Waits_longer_and_longer_at_the_end_and_never_less_than_six_seconds()
    {
        Kill(1000, minutesAgo: 0);
        _feed.Want(true);
        var asked = new List<DateTimeOffset>();
        for (int i = 0; i < 2000; i++)
        {
            int before = _web.Count("/1001.json");
            _time.Advance(0.1);
            asked.AddRange(Enumerable.Repeat(_time.GetUtcNow(), _web.Count("/1001.json") - before));
        }

        double[] waits = [.. asked.Zip(asked.Skip(1), (a, b) => (b - a).TotalSeconds)];
        Assert.All(waits, wait => Assert.InRange(wait, 5.95, 30.1));
        Assert.InRange(waits[^1], 29.9, 30.1);
    }

    [Fact]
    public void Goes_on_where_the_last_run_stopped_if_that_was_not_long_ago()
    {
        Kill(501, minutesAgo: 3);
        _feed.Resume(new(500, _time.GetUtcNow().AddMinutes(-10)));
        _feed.Want(true);
        _time.Advance(1);
        Assert.Equal([501L], _kills.Select(kill => kill.Id));
        Assert.Equal(0, _web.Count("sequence"));

        using var later = Create();
        later.Resume(new(500, _time.GetUtcNow().AddMinutes(-31)));
        later.Want(true);
        _time.Advance(1);
        Assert.Equal(1, _web.Count("sequence"));
    }

    [Fact]
    public void Logs_where_something_unexpected_happened_and_goes_on()
    {
        _web.Put("/1000.json", _ => throw new InvalidOperationException("A mistake in the app."));
        using var log = new StringWriter();
        using var listener = new TextWriterTraceListener(TextWriter.Synchronized(log));
        Trace.Listeners.Add(listener);
        try
        {
            _feed.Want(true);
            _time.Advance(1);
        }
        finally
        {
            Trace.Listeners.Remove(listener);
        }

        Assert.Contains("A mistake in the app.", log.ToString(), StringComparison.Ordinal);
        Assert.Contains("   at ", log.ToString(), StringComparison.Ordinal);

        Kill(1000, minutesAgo: 0);
        _time.Advance(600);
        Assert.Equal([1000L], _kills.Select(kill => kill.Id));
    }

    [Fact]
    public void Stops_when_zKillboard_says_so()
    {
        Kill(1000, minutesAgo: 0);
        _feed.Want(true);
        _time.Advance(1);
        _web.Put("/1001.json", """{"error":"temporarily_blocked"}""", HttpStatusCode.TooManyRequests, "Retry-After: 1200");
        _time.Advance(10);
        Assert.Equal(SourceState.Unavailable, _feed.Status.State);

        int asked = _web.Requests.Count;
        _time.Advance(1180);
        Assert.Equal(asked, _web.Requests.Count);
        Kill(1001, minutesAgo: 0);
        _time.Advance(30);
        Assert.Equal((SourceState.Live, 1001), (_feed.Status.State, _kills[^1].Id));
    }

    [Fact]
    public void Skips_a_file_that_makes_no_sense()
    {
        _web.Put("/1000.json", """{"killmail_id":"what"}""");
        Kill(1001, minutesAgo: 0);
        _feed.Want(true);
        _time.Advance(1);
        Assert.Equal([1001L], _kills.Select(kill => kill.Id));
    }

    [Fact]
    public void Finds_its_place_again_after_a_long_silence()
    {
        Kill(1000, minutesAgo: 0);
        _feed.Want(true);
        _time.Advance(1);
        _web.Put("sequence.json", """{"sequence":1200}""");
        Kill(1200, minutesAgo: 0);
        _time.Advance(590);
        Assert.Equal(1, _web.Count("sequence"));
        _time.Advance(45);
        Assert.Equal(2, _web.Count("sequence"));
        Assert.Equal(1200, _kills[^1].Id);
    }

    [Fact]
    public void Reads_what_was_missed_while_there_was_no_connection()
    {
        Kill(1000, minutesAgo: 0);
        _feed.Want(true);
        _time.Advance(1);
        _web.IsDown = true;
        _time.Advance(720);
        for (int i = 1001; i <= 1130; i++)
        {
            Kill(i, minutesAgo: (1130 - i) / 11.0);
        }

        _web.Put("sequence.json", """{"sequence":1130}""");
        _web.IsDown = false;
        _time.Advance(600); // the pause after so many failures, followed by the reading
        Assert.Equal(Enumerable.Range(1000, 131).Select(i => (long)i), _kills.Select(kill => kill.Id).Order());
        Assert.Equal((SourceState.Live, 1130), (_feed.Status.State, _feed.Position!.Sequence));
    }

    [Fact]
    public void Reads_the_last_half_hour_again_after_it_was_off_or_closed_too_soon()
    {
        for (int i = 990; i <= 1000; i++)
        {
            Kill(i, minutesAgo: 1000 - i);
        }

        _feed.Want(true);
        _time.Advance(0.7);
        Assert.NotNull(_feed.Position);
        Assert.Null(_feed.Safe);
        _time.Advance(10);
        Assert.Equal(1000, _feed.Safe!.Sequence);
        _feed.Want(false);
        _feed.Forget();
        _kills.Clear();
        _feed.Want(true);
        _time.Advance(10);
        Assert.Equal(11, _kills.Count);
    }

    [Fact]
    public void Off_means_off()
    {
        Kill(1000, minutesAgo: 0);
        _feed.Want(true);
        _time.Advance(1);
        _feed.Want(false);
        int asked = _web.Requests.Count;
        _time.Advance(600);
        Assert.Equal((asked, SourceState.Off), (_web.Requests.Count, _feed.Status.State));
    }

    [Fact]
    public void Knows_the_gate_the_bubble_and_the_smartbomb()
    {
        var tama = Map.Systems.Single(system => system.Name.English == "Tama").Id;
        var gate = Map.StargatesIn(tama).First();
        int sabre = Ships.Find(new(22456)) is { Name.English: "Sabre" } ship ? ship.Id.Value : throw new InvalidOperationException("The Sabre has another ID.");
        string near = FormattableString.Invariant($$"""{"x":{{gate.Position.X + 100_000}},"y":{{gate.Position.Y}},"z":{{gate.Position.Z}} }""");
        string far = FormattableString.Invariant($$"""{"x":{{gate.Position.X + 10_000_000}},"y":{{gate.Position.Y}},"z":{{gate.Position.Z}} }""");
        Kill(1000, 0, near, sabre, 3977, tama.Value);
        Kill(999, 0, far, 587, 1, tama.Value, pilot: null);
        _feed.Want(true);
        _time.Advance(1);

        var (first, second) = (_kills[0], _kills[1]);
        Assert.Equal((gate.Destination, KillTraits.Bubbles | KillTraits.Smartbombs | KillTraits.Pod, 1234.5), (first.Gate!.Value, first.Traits, first.Value));
        Assert.Equal([new CharacterId(90000002)], first.Pilots);
        Assert.Equal((null, true, 99000001L), (second.Gate, second.IsNpc, second.Victim.Alliance!.Value.Value));
    }

    private KillFeed Create()
    {
        var feed = new KillFeed(new WebSender(new HttpMessageInvoker(_web), "1.2.3", _time), Map, Ships, _time);
        feed.Arrived += _kills.AddRange;
        return feed;
    }

    private void Kill(long sequence, double minutesAgo, string position = """{"x":0,"y":0,"z":0}""", int ship = 587, int weapon = 1, int system = 30000142, long? pilot = 90000002)
    {
        var time = _time.GetUtcNow().AddMinutes(-minutesAgo);
        _web.Put($"/{sequence}.json", $$"""
            {"killmail_id":{{sequence}},"hash":"0","esi":{"killmail_time":"{{time:yyyy-MM-ddTHH:mm:ssZ}}","solar_system_id":{{system}},
              "attackers":[{ {{(pilot is null ? "" : $"\"character_id\":{pilot},")}}"corporation_id":98000002,"damage_done":10,"final_blow":true,"ship_type_id":{{ship}},"weapon_type_id":{{weapon}}}],
              "victim":{"alliance_id":99000001,"character_id":90000001,"corporation_id":98000001,"ship_type_id":670,"items":[],"position":{{position}} } },
             "zkb":{"locationID":50000001,"totalValue":1234.5,"npc":false,"labels":["loc:lowsec"]},"uploaded_at":{{time.ToUnixTimeSeconds()}},"sequence_id":{{sequence}}}
            """);
    }
}
