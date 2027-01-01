using System.Collections.Concurrent;
using System.Diagnostics;
using System.Net;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization.Metadata;
using System.Text.RegularExpressions;
using SMTx.Eve.Web;

namespace SMTx.Eve.Esi;

/// <summary>An answer from ESI, or an earlier one if it is still valid.</summary>
/// <param name="Time">When the data was created.</param>
/// <param name="Expires">There is no new data before this time.</param>
/// <param name="Pages">The total number of pages. This is one of them.</param>
internal sealed record EsiAnswer<T>(T Value, DateTimeOffset Time, DateTimeOffset Expires, int Pages);

/// <summary>
/// The only connection to CCP's web service. Keeps every answer until it expires, then only asks for changes, and keeps all callers together within the
/// limits.
/// </summary>
#pragma warning disable CA1001 // A semaphore whose wait handle is never used holds nothing that needs to be released.
public sealed partial class EsiClient(WebSender web, TimeProvider time)
#pragma warning restore CA1001
{
    public const string Server = "https://esi.evetech.net";

    /// <summary>The version of ESI this code was written for. Read the list of changes before updating it: fields and whole routes can be gone.</summary>
    public const string CompatibilityDate = "2026-11-19";

    /// <summary>For routes that do not say when their answers expire.</summary>
    private static readonly TimeSpan ShortestLife = TimeSpan.FromSeconds(5);

    private readonly ConcurrentDictionary<(string Path, string Who), Kept> _kept = [];
    private readonly SemaphoreSlim _few = new(4);
    private long _requests;

    internal EsiLimits Limits { get; } = new(time);

    /// <summary>The number of requests actually sent.</summary>
    public long Requests => Interlocked.Read(ref _requests);

    /// <summary>What is left of each limit: the group, the character it applies to, the tokens left and the total number of tokens.</summary>
    public IEnumerable<(string Group, string Character, int Remaining, int Limit)> LimitsLeft => Limits.Left.Select(left => (left.Key.Group, left.Key.Who, left.Value.Remaining, left.Value.Limit));

    /// <param name="path">Such as "/incursions".</param>
    /// <param name="session">The character to ask as. Null for public data.</param>
    internal async Task<EsiAnswer<T>> GetAsync<T>(string path, JsonTypeInfo<T> type, CancellationToken cancel, EsiSession? session = null)
        where T : class
    {
        string who = session?.Character.ToString() ?? "";
        var known = _kept.GetValueOrDefault((path, who));
        if (known is not null && time.GetUtcNow() < known.Expires)
        {
            return known.As<T>();
        }

        var answer = await SendAsync(HttpMethod.Get, path, null, session, known?.ETag, cancel).ConfigureAwait(false);
        var now = time.GetUtcNow();
        var expires = answer.Date("Expires") is { } date && date > now + ShortestLife ? date : now + ShortestLife;
        if (answer.Status == HttpStatusCode.NotModified && known is not null)
        {
            known = known with { Expires = expires, Time = answer.Date("Last-Modified") ?? known.Time };
        }
        else
        {
            known = new Kept(Read(answer.Body, type, path), answer.Header("ETag"), answer.Date("Last-Modified") ?? now, expires, answer.Number("X-Pages") ?? 1);
        }

        _kept[(path, who)] = known;
        return known.As<T>();
    }

    internal async Task<T> PostAsync<TBody, T>(string path, TBody body, JsonTypeInfo<TBody> bodyType, JsonTypeInfo<T> type, CancellationToken cancel)
    {
        string text = JsonSerializer.Serialize(body, bodyType);
        var answer = await SendAsync(HttpMethod.Post, path, text, null, null, cancel).ConfigureAwait(false);
        return Read(answer.Body, type, path);
    }

    /// <summary>Tells ESI to do something as a character. Returns nothing except that it is done.</summary>
    internal Task PostAsync(string path, EsiSession session, CancellationToken cancel) => SendAsync(HttpMethod.Post, path, null, session, null, cancel);

    /// <summary>Forgets the answers received for a character that has signed out.</summary>
    internal void Forget(EsiSession session)
    {
        string who = session.Character.ToString();
        foreach (var key in _kept.Keys.Where(key => key.Who == who))
        {
            _kept.TryRemove(key, out _);
        }
    }

    private static T Read<T>(byte[] body, JsonTypeInfo<T> type, string path)
    {
        try
        {
            return JsonSerializer.Deserialize(body, type) ?? throw new JsonException("The answer is empty.");
        }
        catch (JsonException error)
        {
            throw new SourceException($"ESI {path}: the answer cannot be read. {error.Message}", inner: error);
        }
    }

    private async Task<WebAnswer> SendAsync(HttpMethod method, string path, string? body, EsiSession? session, string? etag, CancellationToken cancel)
    {
        string who = session?.Character.ToString() ?? "", route = Ids().Replace(path.Split('?')[0], "/{}");
        await _few.WaitAsync(cancel).ConfigureAwait(false);
        try
        {
            Limits.Check(route, who);
            using var request = new HttpRequestMessage(method, Server + path);
            request.Headers.Add("X-Compatibility-Date", CompatibilityDate);
            if (etag is not null)
            {
                request.Headers.TryAddWithoutValidation("If-None-Match", etag);
            }

            if (body is not null)
            {
                request.Content = new StringContent(body, Encoding.UTF8, "application/json");
            }

            if (session is not null)
            {
                request.Headers.Authorization = new("Bearer", await session.TokenAsync(cancel).ConfigureAwait(false));
            }

            Interlocked.Increment(ref _requests);
            var answer = await web.SendAsync(request, cancel).ConfigureAwait(false);
            Limits.Learn(route, who, answer);
            if (answer.Status is HttpStatusCode.OK or HttpStatusCode.Created or HttpStatusCode.NoContent or HttpStatusCode.NotModified)
            {
                return answer;
            }

            if (answer.Status is HttpStatusCode.TooManyRequests || (int)answer.Status == 420)
            {
                // Reports when the pause ends, in the wording used for pauses.
                Limits.Check(route, who);
            }

            if (answer.Status == HttpStatusCode.Unauthorized)
            {
                session?.DiscardTokens();
            }

            if (answer.Status != HttpStatusCode.NotFound)
            {
                // "Not found" is a normal answer, such as for the fleet of somebody who is not in one. The route does not contain the character's ID.
                Trace.TraceWarning($"ESI {route}: {(int)answer.Status} {Problem(answer)}");
            }

            throw new SourceException($"ESI {path}: {(int)answer.Status} {Problem(answer)}", answer.Status, answer.RetryAfter(time.GetUtcNow()));
        }
        finally
        {
            _few.Release();
        }
    }

    // ESI returns {"error": "..."}. A proxy in front of it may return a whole page instead.
    private static string Problem(WebAnswer answer)
    {
        try
        {
            return JsonSerializer.Deserialize(answer.Body, EsiJson.Default.ErrorRecord)?.Error ?? "";
        }
        catch (JsonException)
        {
            return answer.Status.ToString();
        }
    }

    [GeneratedRegex(@"/\d+")]
    private static partial Regex Ids();

    private sealed record Kept(object Value, string? ETag, DateTimeOffset Time, DateTimeOffset Expires, int Pages)
    {
        public EsiAnswer<T> As<T>() => new((T)Value, Time, Expires, Pages);
    }
}
