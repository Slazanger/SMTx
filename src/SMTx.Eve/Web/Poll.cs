using System.Diagnostics;
using SMTx.Core.Sources;

namespace SMTx.Eve.Web;

/// <param name="Time">When the source produced the value.</param>
/// <param name="Next">The earliest time there can be something new. The source is not asked again before then.</param>
public sealed record Loaded<T>(T Value, DateTimeOffset Time, DateTimeOffset Next);

/// <summary>A <see cref="Poll{T}"/>, for callers that do not care what is being requested.</summary>
public interface IPoll
{
    /// <summary>There is a new value, or the status has changed. Can come from any thread.</summary>
    event Action? Changed;

    SourceStatus Status { get; }

    /// <summary>There has been a good answer at some point.</summary>
    bool HasValue { get; }

    /// <summary>Starts or stops polling.</summary>
    void Want(bool wanted);

    /// <summary>Asks as soon as the source allows, instead of waiting out the delay after a failure.</summary>
    void RetryNow();
}

/// <summary>
/// Polls one source for one thing, but only while somebody wants it and never before it can have changed. After each failure it waits longer. The last good value
/// is kept. Its event can come from any thread.
/// </summary>
public sealed class Poll<T> : IPoll, IDisposable
    where T : class
{
    private static readonly TimeSpan FirstRetry = TimeSpan.FromSeconds(10), LastRetry = TimeSpan.FromMinutes(10), AfterRefusal = TimeSpan.FromMinutes(15);

    private readonly Func<CancellationToken, Task<Loaded<T>>> _load;
    private readonly TimeProvider _time;
    private readonly TimeSpan _staleAfter;
    private readonly Func<double> _chance;
    private readonly ITimer _timer;
    private readonly Lock _lock = new();
    private CancellationTokenSource? _wanted;
    private DateTimeOffset _next;
    private bool _busy;
    private int _failures;

    /// <param name="staleAfter">The age at which a value is no longer of much use, even if the source is answering.</param>
    /// <param name="chance">From 0 to 1, so that many players do not all ask again at the same moment.</param>
    public Poll(Func<CancellationToken, Task<Loaded<T>>> load, TimeProvider time, TimeSpan staleAfter, Func<double>? chance = null)
    {
        (_load, _time, _staleAfter, _chance) = (load, time, staleAfter, chance ?? Random.Shared.NextDouble);
        _timer = time.CreateTimer(_ => Start(), null, Timeout.InfiniteTimeSpan, Timeout.InfiniteTimeSpan);
    }

    /// <summary>There is a new value, or the status has changed.</summary>
    public event Action? Changed;

    /// <summary>The last good value. Null until there is one.</summary>
    public Loaded<T>? Last { get; private set; }

    public T? Value => Last?.Value;

    public bool HasValue => Last is not null;

    public SourceStatus Status { get; private set; } = new(SourceState.Off);

    /// <summary>Starts or stops polling.</summary>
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
                Schedule(_next);
                return;
            }

            _wanted!.Cancel();
            _wanted.Dispose();
            _wanted = null;
            _timer.Change(Timeout.InfiniteTimeSpan, Timeout.InfiniteTimeSpan);
            Status = new SourceStatus(SourceState.Off, Last?.Time);
        }

        Changed?.Invoke();
    }

    /// <summary>Asks as soon as the source allows, instead of waiting out the delay after a failure.</summary>
    public void RetryNow()
    {
        lock (_lock)
        {
            if (_wanted is not null && _failures > 0)
            {
                _failures = 0;
                Schedule(_time.GetUtcNow());
            }
        }
    }

    /// <summary>Asks now if the value is wanted, because something else has indicated that there is news.</summary>
    public void Ask()
    {
        lock (_lock)
        {
            if (_wanted is not null && !_busy && _failures == 0)
            {
                Schedule(_time.GetUtcNow());
            }
        }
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
        Loaded<T>? loaded = null;
        Exception? problem = null;
        try
        {
            loaded = await _load(cancel).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (cancel.IsCancellationRequested)
        {
        }
        catch (Exception error)
        {
            // Nothing may stop the polling for good. The player sees the message in the status.
            problem = error;
            if (error is not SourceException)
            {
                Trace.TraceError($"Something unexpected while asking for {typeof(T).Name}: {error}");
            }
        }

        lock (_lock)
        {
            _busy = false;
            if (_wanted is null)
            {
                return;
            }

            if (cancel.IsCancellationRequested)
            {
                // Polling was stopped and wanted again in the meantime.
                Schedule(_next);
                return;
            }

            Take(loaded, problem);
        }

        Changed?.Invoke();
    }

    private void Take(Loaded<T>? loaded, Exception? problem)
    {
        var now = _time.GetUtcNow();
        if (loaded is not null)
        {
            _failures = 0;
            Last = loaded;
            _next = loaded.Next;
            Status = new SourceStatus(now - loaded.Time > _staleAfter ? SourceState.Stale : SourceState.Live, loaded.Time);
        }
        else if (problem is SourceException { IsPause: true } pause)
        {
            // Holding back is not a failure, as long as the existing value is not too old.
            _next = pause.RetryAt ?? now + FirstRetry;
            Status = Status with { State = Last is null || now - Last.Time > _staleAfter ? SourceState.Stale : SourceState.Live, Problem = pause.Message };
        }
        else
        {
            _failures++;
            var source = problem as SourceException;
            double seconds = source?.IsRefusal == true ? AfterRefusal.TotalSeconds : Math.Min(FirstRetry.TotalSeconds * Math.Pow(2, Math.Min(_failures - 1, 20)), LastRetry.TotalSeconds);
            _next = now + TimeSpan.FromSeconds(seconds * (0.75 + (_chance() / 2)));
            if (source?.RetryAt is { } earliest && earliest > _next)
            {
                _next = earliest;
            }

            // A single lost answer is normal. The second time, or when there is nothing to show, the player has to know.
            if (_failures > 1 || Last is null || source?.IsRefusal == true)
            {
                Status = new SourceStatus(SourceState.Unavailable, Last?.Time, problem?.Message);
            }
        }

        Schedule(_next);
    }

    private void Schedule(DateTimeOffset at)
    {
        var wait = at - _time.GetUtcNow();
        _timer.Change(wait > TimeSpan.Zero ? wait : TimeSpan.Zero, Timeout.InfiniteTimeSpan);
    }
}
