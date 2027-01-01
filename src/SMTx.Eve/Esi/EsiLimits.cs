using System.Globalization;
using System.Net;
using SMTx.Eve.Web;

namespace SMTx.Eve.Esi;

/// <summary>
/// Keeps track of how many more requests are allowed. ESI counts tokens for each group of routes, and separately for each signed-in character. Routes
/// without a group share an older limit: too many errors there block everything. Thread-safe.
/// </summary>
internal sealed class EsiLimits(TimeProvider time)
{
    /// <summary>When less than this share of a group's tokens is left, the app holds back, so that it never finds out what happens at zero.</summary>
    private const double Reserve = 0.2;

    private const int ReserveOfErrors = 30;

    private static readonly TimeSpan Pause = TimeSpan.FromMinutes(1);

    private readonly Lock _lock = new();
    private readonly Dictionary<string, string> _groups = [];
    private readonly Dictionary<(string Group, string Who), DateTimeOffset> _paused = [];
    private readonly Dictionary<(string Group, string Who), (int Remaining, int Limit)> _left = [];
    private DateTimeOffset _allPaused, _groupless;

    /// <summary>What each group had left, for tests and measurements.</summary>
    public IReadOnlyDictionary<(string Group, string Who), (int Remaining, int Limit)> Left
    {
        get
        {
            lock (_lock)
            {
                return new Dictionary<(string, string), (int, int)>(_left);
            }
        }
    }

    /// <summary>Throws if no request may be made right now.</summary>
    /// <param name="route">The path without the IDs in it.</param>
    /// <param name="who">The character making the request, or an empty string.</param>
    public void Check(string route, string who)
    {
        DateTimeOffset until;
        lock (_lock)
        {
            until = !_groups.TryGetValue(route, out string? group) ? _groupless : _paused.GetValueOrDefault((group, who));
            until = until > _allPaused ? until : _allPaused;
        }

        if (until > time.GetUtcNow())
        {
            throw new SourceException($"ESI: waiting until {until.UtcDateTime.ToString("HH:mm:ss", CultureInfo.InvariantCulture)} to stay inside its limits.", retryAt: until, isPause: true);
        }
    }

    public void Learn(string route, string who, WebAnswer answer)
    {
        var now = time.GetUtcNow();
        lock (_lock)
        {
            string? group = answer.Header("X-Ratelimit-Group") ?? _groups.GetValueOrDefault(route);
            if (group is not null)
            {
                _groups[route] = group;
                if (answer.Number("X-Ratelimit-Remaining") is { } left && LimitOf(answer.Header("X-Ratelimit-Limit")) is { } limit)
                {
                    _left[(group, who)] = (left, limit);
                    if (left < limit * Reserve)
                    {
                        PauseGroup(group, now + Pause);
                    }
                }
            }

            if (answer.Status == HttpStatusCode.TooManyRequests)
            {
                var until = answer.RetryAfter(now) ?? now + Pause;
                if (group is not null)
                {
                    PauseGroup(group, until);
                }
                else
                {
                    _groupless = Later(_groupless, until);
                }
            }

            var reset = now.AddSeconds((answer.Number("X-Esi-Error-Limit-Reset") ?? 60) + 1);
            if ((int)answer.Status == 420)
            {
                _allPaused = Later(_allPaused, reset);
            }
            else if (answer.Number("X-Esi-Error-Limit-Remain") < ReserveOfErrors)
            {
                _groupless = Later(_groupless, reset);
            }

            void PauseGroup(string name, DateTimeOffset until) => _paused[(name, who)] = Later(_paused.GetValueOrDefault((name, who)), until);
        }
    }

    private static DateTimeOffset Later(DateTimeOffset a, DateTimeOffset b) => a > b ? a : b;

    // Such as "150/15m".
    private static int? LimitOf(string? text) => int.TryParse(text?.Split('/')[0], CultureInfo.InvariantCulture, out int limit) ? limit : null;
}
