using SMTx.Core.Maps;
using SMTx.Core.Sources;

namespace SMTx.Eve.ClientLogs;

/// <summary>Follows a log folder in the background and reports anything new. Its events are raised on other threads, one at a time and in order.</summary>
public sealed class ClientLogService : IDisposable
{
    /// <summary>EVE writes a line as soon as it is said, so this accounts for most of the delay before the player hears about it.</summary>
    private static readonly TimeSpan CheckInterval = TimeSpan.FromMilliseconds(250);

    /// <summary>If no client has written anything for this long, probably none is running.</summary>
    private static readonly TimeSpan Quiet = TimeSpan.FromHours(1);

    private readonly SystemNames _names;
    private readonly TimeProvider _time;
    private readonly ITimer _timer;
    private readonly Lock _lock = new();
    private ClientLogReader? _reader;
    private DateTimeOffset? _lastNews;
    private bool _disposed;

    public ClientLogService(SystemNames names, TimeProvider time)
    {
        (_names, _time) = (names, time);
        _timer = time.CreateTimer(_ => Look(), null, CheckInterval, CheckInterval);
    }

    /// <summary>Only raised when there is something to report.</summary>
    public event Action<LogNews>? Arrived;

    public event Action<SourceStatus>? StatusChanged;

    public SourceStatus Status { get; private set; } = new(SourceState.Off);

    /// <summary>Starts following a folder instead of the previous one. Anything already in the logs arrives first, marked as old.</summary>
    /// <param name="folder">Null to follow nothing.</param>
    /// <param name="wantsChannel">Called from other threads.</param>
    public void Follow(string? folder, Func<string, bool> wantsChannel)
    {
        lock (_lock)
        {
            _reader?.Dispose();
            _reader = folder is null || _disposed ? null : new ClientLogReader(folder, wantsChannel, _names, _time);
            _lastNews = null;
            if (_reader is null)
            {
                SetStatus(new SourceStatus(SourceState.Off));
            }
        }
    }

    /// <summary>Changes which channels of the same folder are read.</summary>
    public void Want(Func<string, bool> channel)
    {
        lock (_lock)
        {
            _reader?.Want(channel);
        }
    }

    public void Dispose()
    {
        _timer.Dispose();
        lock (_lock)
        {
            _disposed = true;
            _reader?.Dispose();
            _reader = null;
        }
    }

    private void Look()
    {
        // A slow disk can take longer than the time between two checks.
        if (!_lock.TryEnter())
        {
            return;
        }

        try
        {
            if (_reader is null)
            {
                return;
            }

            var news = _reader.Poll();
            foreach (var active in news.Active)
            {
                _lastNews = _lastNews > active.Time ? _lastNews : active.Time;
            }

            if (news.Active.Count > 0 || news.Entries.Count > 0)
            {
                Arrived?.Invoke(news);
            }

            var state = news.Problem is not null ? SourceState.Unavailable
                : _lastNews is { } last && news.Following > 0 && _time.GetUtcNow() - last < Quiet ? SourceState.Live
                : SourceState.Stale;
            SetStatus(new SourceStatus(state, _lastNews, news.Problem));
        }
        finally
        {
            _lock.Exit();
        }
    }

    private void SetStatus(SourceStatus status)
    {
        if (status != Status)
        {
            Status = status;
            StatusChanged?.Invoke(status);
        }
    }
}
