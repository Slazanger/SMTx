using System.Collections.Concurrent;
using System.Net;
using SMTx.Eve.Web;

namespace SMTx.Eve.Esi;

/// <summary>An alliance, corporation or character by name.</summary>
/// <param name="Ticker">The short form, only for alliances and only once it was asked for.</param>
/// <param name="Asked">When ESI said so.</param>
public sealed record KnownName(string Name, string? Ticker, DateTimeOffset Asked);

/// <summary>
/// Finds the names of alliances, corporations and characters. Asks for many at once, a moment after they are first needed, and remembers them. Safe for several
/// threads; its event comes from any.
/// </summary>
public sealed class NameService : IDisposable
{
    private const int MostAtOnce = 1000, MostKept = 5000;
    private static readonly TimeSpan Collect = TimeSpan.FromMilliseconds(500), Retry = TimeSpan.FromMinutes(1), KeptFor = TimeSpan.FromDays(14), BetweenTickers = TimeSpan.FromMilliseconds(250);

    private readonly EsiClient _esi;
    private readonly TimeProvider _time;
    private readonly ITimer _timer;
    private readonly ConcurrentDictionary<long, KnownName> _known = [];
    private readonly Lock _lock = new();
    private readonly HashSet<long> _wanted = [], _tickers = [], _unknown = [];
    private readonly CancellationTokenSource _closing = new();
    private bool _busy;
    private int _most = MostAtOnce;

    public NameService(EsiClient esi, TimeProvider time)
    {
        (_esi, _time) = (esi, time);
        _timer = time.CreateTimer(_ => Start(), null, Timeout.InfiniteTimeSpan, Timeout.InfiniteTimeSpan);
    }

    /// <summary>More names are known.</summary>
    public event Action? Changed;

    /// <summary>What to save, so that a restart does not ask for everything again.</summary>
    public IReadOnlyDictionary<long, KnownName> Known =>
        _known.Where(name => _time.GetUtcNow() - name.Value.Asked < KeptFor).OrderByDescending(name => name.Value.Asked).Take(MostKept).ToDictionary();

    public void Remember(IEnumerable<KeyValuePair<long, KnownName>> names)
    {
        foreach (var (id, name) in names.Where(name => _time.GetUtcNow() - name.Value.Asked < KeptFor))
        {
            _known.TryAdd(id, name);
        }
    }

    /// <summary>The name, or null while it is not known. It is asked for then, and <see cref="Changed"/> tells when to look again.</summary>
    public string? Find(long id)
    {
        if (_known.TryGetValue(id, out var known))
        {
            return known.Name;
        }

        Want(_wanted, id);
        return null;
    }

    /// <summary>The name, or null while it is not known. Asks for nothing.</summary>
    public string? Peek(long id) => _known.GetValueOrDefault(id)?.Name;

    /// <summary>The ticker of an alliance, or null while it is not known. Each needs a request of its own, so ask only for those that are shown.</summary>
    public string? FindTicker(long alliance)
    {
        if (_known.TryGetValue(alliance, out var known) && known.Ticker is { } ticker)
        {
            return ticker;
        }

        Want(_tickers, alliance);
        return null;
    }

    public void Dispose()
    {
        _closing.Cancel();
        _timer.Dispose();
    }

    private void Want(HashSet<long> list, long id)
    {
        lock (_lock)
        {
            if (id > 0 && !_unknown.Contains(id) && list.Add(id) && !_busy)
            {
                _timer.Change(Collect, Timeout.InfiniteTimeSpan);
            }
        }
    }

    private void Start()
    {
        lock (_lock)
        {
            if (_busy || _closing.IsCancellationRequested)
            {
                return;
            }

            _busy = true;
        }

        _ = RunAsync(_closing.Token);
    }

    private async Task RunAsync(CancellationToken cancel)
    {
        long[] ids = [], tickers = [];
        TimeSpan? again = null;
        bool found = false;
        try
        {
            lock (_lock)
            {
                ids = [.. _wanted.Take(_most)];
                tickers = [.. _tickers.Take(1)];
            }

            if (ids.Length > 0)
            {
                await AskForNamesAsync(ids, cancel).ConfigureAwait(false);
                _most = Math.Min(_most * 2, MostAtOnce);
                found = true;
            }
            else if (tickers.Length > 0)
            {
                var alliance = (await _esi.GetAsync($"/alliances/{tickers[0]}", EsiJson.Default.AllianceRecord, cancel).ConfigureAwait(false)).Value;
                _known[tickers[0]] = new KnownName(alliance.Name, alliance.Ticker, _time.GetUtcNow());
                found = true;
            }
        }
        catch (OperationCanceledException) when (cancel.IsCancellationRequested)
        {
            return;
        }
        catch (SourceException error) when (error.Status is HttpStatusCode.NotFound or HttpStatusCode.BadRequest && ids.Length > 1)
        {
            // ESI refuses all of them if one is wrong. Smaller and smaller parts find that one.
            _most = ids.Length / 2;
            ids = [];
            tickers = [];
        }
        catch (SourceException error) when (error.Status is HttpStatusCode.NotFound or HttpStatusCode.BadRequest)
        {
            lock (_lock)
            {
                _unknown.UnionWith(ids.Length > 0 ? ids : tickers);
            }
        }
        catch (SourceException error)
        {
            again = error.RetryAt - _time.GetUtcNow() is { } wait && wait > Retry ? wait : Retry;
        }

        lock (_lock)
        {
            _busy = false;
            if (again is null)
            {
                _wanted.ExceptWith(ids);
                if (ids.Length == 0)
                {
                    _tickers.ExceptWith(tickers);
                }
            }

            if (_wanted.Count + _tickers.Count > 0 && !cancel.IsCancellationRequested)
            {
                _timer.Change(again ?? (_wanted.Count > 0 ? Collect : BetweenTickers), Timeout.InfiniteTimeSpan);
            }
        }

        // Tickers come one by one. Tell now and then, not for each.
        if (found && (ids.Length > 0 || _tickers.Count % 10 == 0))
        {
            Changed?.Invoke();
        }
    }

    private async Task AskForNamesAsync(long[] ids, CancellationToken cancel)
    {
        var names = await _esi.PostAsync("/universe/names", ids, EsiJson.Default.Int64Array, EsiJson.Default.NameRecordArray, cancel).ConfigureAwait(false);
        foreach (var name in names)
        {
            _known[name.Id] = new KnownName(name.Name, _known.GetValueOrDefault(name.Id)?.Ticker, _time.GetUtcNow());
        }

        lock (_lock)
        {
            _unknown.UnionWith(ids.Except(names.Select(name => name.Id)));
        }
    }
}
