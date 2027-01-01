using System.Diagnostics;
using System.Globalization;
using System.Net;
using System.Text.Json;
using SMTx.Core.Kills;
using SMTx.Core.Maps;
using SMTx.Core.Ships;
using SMTx.Core.Sources;
using SMTx.Eve.Web;

namespace SMTx.Eve.ZKillboard;

/// <param name="Sequence">The last file that was read.</param>
/// <param name="Time">When it was read.</param>
public sealed record FeedPosition(long Sequence, DateTimeOffset Time);

/// <summary>
/// Every kill in New Eden, a few seconds after zKillboard receives it. zKillboard puts each kill into a numbered file; the feed reads the files in order and waits at
/// the end, as the documentation asks (R2Z2). One request at a time. Its events can come from any thread.
/// </summary>
public sealed class KillFeed : IDisposable
{
    private const string Address = "https://r2z2.zkillboard.com/ephemeral/";
    private const int MaxBacklog = 800;

    /// <summary>zKillboard allows 15 requests a second.</summary>
    private static readonly TimeSpan Between = TimeSpan.FromMilliseconds(200);

    private static readonly TimeSpan FirstWait = TimeSpan.FromSeconds(6), LastWait = TimeSpan.FromSeconds(30), FirstRetry = TimeSpan.FromSeconds(10), LastRetry = TimeSpan.FromMinutes(10),
        FirstBlock = TimeSpan.FromMinutes(10), LastBlock = TimeSpan.FromHours(1);

    /// <summary>There are several kills a minute at any time of day, so this long without one means that the position in the sequence has been lost.</summary>
    private static readonly TimeSpan Lost = TimeSpan.FromMinutes(10);

    /// <summary>How far back to read when starting.</summary>
    private static readonly TimeSpan Before = KillPicture.CampWindow;

    private readonly WebSender _web;
    private readonly KillReader _reader;
    private readonly TimeProvider _time;
    private readonly ITimer _timer;
    private readonly Lock _lock = new();
    private CancellationTokenSource? _wanted;
    private bool _busy;
    private long? _next, _back;
    private long _floor;
    private int _backRead, _misses, _failures, _blocks;
    private DateTimeOffset _started, _moved, _forwardAt, _allAt;

    public KillFeed(WebSender web, MapData map, ShipKinds ships, TimeProvider time)
    {
        (_web, _reader, _time) = (web, new KillReader(map, ships), time);
        _timer = time.CreateTimer(_ => Start(), null, Timeout.InfiniteTimeSpan, Timeout.InfiniteTimeSpan);
    }

    /// <summary>New kills. They include NPC kills, and some can be old.</summary>
    public event Action<IReadOnlyList<Kill>>? Arrived;

    public event Action? StatusChanged;

    public SourceStatus Status { get; private set; } = new(SourceState.Off);

    /// <summary>The feed's current position, used to continue from there after a restart. Null before the first kill.</summary>
    public FeedPosition? Position { get; private set; }

    /// <summary>The position to save. Null while older kills are still being read, because they have to be read again after a restart.</summary>
    public FeedPosition? Safe => _back is null ? Position : null;

    /// <summary>How many requests have been sent.</summary>
    public long Requests { get; private set; }

    /// <summary>Continues where an earlier run ended, if that was not long ago. Call this before the feed starts.</summary>
    public void Resume(FeedPosition position)
    {
        if (_time.GetUtcNow() - position.Time < Before)
        {
            (Position, _next, _moved) = (position, position.Sequence + 1, _time.GetUtcNow());
        }
    }

    /// <summary>What has been read is not kept, so the next start reads the last half hour again. Call this while the feed is off.</summary>
    public void Forget()
    {
        lock (_lock)
        {
            (_next, _back, Position) = (null, null, null);
        }
    }

    /// <summary>Starts or stops reading.</summary>
    public void Want(bool wanted)
    {
        lock (_lock)
        {
            if (wanted == (_wanted is not null))
            {
                return;
            }

            if (wanted)
            {
                _wanted = new CancellationTokenSource();
                _started = _time.GetUtcNow();
                if (Position is { } last && _started - last.Time >= Before)
                {
                    (_next, _back) = (null, null);
                }

                Status = new SourceStatus(SourceState.Stale, Status.LastNews);
                Schedule();
            }
            else
            {
                _wanted!.Cancel();
                _wanted.Dispose();
                _wanted = null;
                _timer.Change(Timeout.InfiniteTimeSpan, Timeout.InfiniteTimeSpan);
                Status = new SourceStatus(SourceState.Off, Status.LastNews);
            }
        }

        StatusChanged?.Invoke();
    }

    public void Dispose()
    {
        lock (_lock)
        {
            _wanted?.Cancel();
            _wanted?.Dispose();
            _wanted = null;
            _timer.Dispose();
        }
    }

    private void Start()
    {
        CancellationToken cancel;
        lock (_lock)
        {
            if (_busy || _wanted is null)
            {
                return;
            }

            _busy = true;
            cancel = _wanted.Token;
        }

        _ = RunAsync(cancel);
    }

    private async Task RunAsync(CancellationToken cancel)
    {
        Kill? kill = null;
        Exception? problem = null;
        var before = Status;
        try
        {
            kill = await StepAsync(cancel).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (cancel.IsCancellationRequested)
        {
        }
        catch (Exception error)
        {
            // Nothing may end the feed for good. The player sees the message in the status.
            problem = error;
            if (error is not SourceException)
            {
                Trace.TraceError($"Something unexpected while reading the kills: {error}");
            }
        }

        lock (_lock)
        {
            _busy = false;
            if (_wanted is null)
            {
                return;
            }

            if (!cancel.IsCancellationRequested)
            {
                UpdateStatus(problem);
            }

            Schedule();
        }

        if (kill is not null)
        {
            Arrived?.Invoke([kill]);
        }

        if (Status != before)
        {
            StatusChanged?.Invoke();
        }
    }

    /// <summary>Makes one request: for the next file, or for an older one if there is no next file yet.</summary>
    private async Task<Kill?> StepAsync(CancellationToken cancel)
    {
        var now = _time.GetUtcNow();
        if (_next is null || now - _moved > Lost)
        {
            long newest = Read((await AskAsync("sequence", cancel).ConfigureAwait(false))!.Body, KillJson.Default.SequenceRecord).Sequence;
            _moved = now;
            if (_next is null)
            {
                (_next, _back, _backRead, _floor) = (newest, newest - 1, 0, 0);
            }
            else if (newest > _next)
            {
                // After an outage, or when the computer has been asleep: read the newest first, then back to where the feed stopped. If it was still reading back, that
                // continues to its own end.
                _floor = _back is null ? _next.Value : 0;
                (_next, _back, _backRead, _started) = (newest, newest - 1, 0, now);
            }

            return null;
        }

        if (now >= _forwardAt)
        {
            if (await AskAsync(_next.Value.ToString(CultureInfo.InvariantCulture), cancel).ConfigureAwait(false) is not { } answer)
            {
                _forwardAt = _time.GetUtcNow() + TimeSpan.FromSeconds(Math.Min(FirstWait.TotalSeconds * Math.Pow(1.5, _misses++), LastWait.TotalSeconds));
                return null;
            }

            Position = new FeedPosition(_next.Value, now);
            (_next, _misses, _moved) = (_next + 1, 0, now);
            return ReadKill(answer)?.Kill;
        }

        if (_back is { } back)
        {
            var answer = await AskAsync(back.ToString(CultureInfo.InvariantCulture), cancel).ConfigureAwait(false);
            var read = answer is null ? null : ReadKill(answer);
            _back = answer is null || back <= _floor || ++_backRead >= MaxBacklog || read?.Uploaded < _started - Before ? null : back - 1;
            return read?.Kill;
        }

        return null;
    }

    private (Kill Kill, DateTimeOffset Uploaded)? ReadKill(WebAnswer answer)
    {
        try
        {
            var file = Read(answer.Body, KillJson.Default.KillFileRecord);
            return (_reader.Read(file), DateTimeOffset.FromUnixTimeSeconds(file.UploadedAt));
        }
        catch (SourceException error)
        {
            // One malformed file must not stop the ones after it.
            Trace.TraceWarning(error.Message);
            return null;
        }
    }

    private static T Read<T>(byte[] body, System.Text.Json.Serialization.Metadata.JsonTypeInfo<T> type)
    {
        try
        {
            return JsonSerializer.Deserialize(body, type) ?? throw new JsonException("The answer is empty.");
        }
        catch (JsonException error)
        {
            throw new SourceException($"zKillboard: the answer cannot be read. {error.Message}", inner: error);
        }
    }

    /// <summary>Null if there is no such file yet.</summary>
    private async Task<WebAnswer?> AskAsync(string file, CancellationToken cancel)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, $"{Address}{file}.json");
        Requests++;
        var answer = await _web.SendAsync(request, cancel).ConfigureAwait(false);
        return answer.Status switch
        {
            HttpStatusCode.OK => answer,
            HttpStatusCode.NotFound when file != "sequence" => null,
            _ => throw new SourceException($"zKillboard: {(int)answer.Status} {answer.Status}", answer.Status, answer.RetryAfter(_time.GetUtcNow())),
        };
    }

    private void UpdateStatus(Exception? problem)
    {
        var now = _time.GetUtcNow();
        _allAt = now + Between;
        if (problem is null)
        {
            (_failures, _blocks) = (0, 0);
            bool isLive = Position is { } last && now - last.Time < Lost;
            Status = new SourceStatus(isLive ? SourceState.Live : SourceState.Stale, Position?.Time);
            return;
        }

        var source = problem as SourceException;
        if (source?.IsRefusal == true)
        {
            // Too many requests were sent, or this computer is blocked. Asking again would only make the block longer.
            _allAt = now + Longer(FirstBlock, _blocks++, LastBlock);
        }
        else
        {
            _allAt = now + Longer(FirstRetry, _failures++, LastRetry);
        }

        if (source?.RetryAt is { } earliest && earliest > _allAt)
        {
            _allAt = earliest;
        }

        if (_failures > 1 || source?.IsRefusal == true || Position is null)
        {
            Status = new SourceStatus(SourceState.Unavailable, Position?.Time, problem.Message);
        }
    }

    private static TimeSpan Longer(TimeSpan first, int times, TimeSpan most) => TimeSpan.FromSeconds(Math.Min(first.TotalSeconds * Math.Pow(2, Math.Min(times, 20)), most.TotalSeconds));

    private void Schedule()
    {
        var now = _time.GetUtcNow();
        var at = _back is null && _next is not null && _forwardAt > _allAt ? _forwardAt : _allAt;
        _timer.Change(at > now ? at - now : TimeSpan.Zero, Timeout.InfiniteTimeSpan);
    }
}
