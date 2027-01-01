using System.Collections.Concurrent;
using System.Diagnostics;
using System.Net;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization.Metadata;
using System.Text.RegularExpressions;
using SMTx.Eve.Web;

namespace SMTx.Eve.Esi;

/// <summary>What ESI said, or had said before if that still holds.</summary>
/// <param name="Time">When the data was made.</param>
/// <param name="Expires">There is nothing new before this.</param>
/// <param name="Pages">How many parts there are. This is one of them.</param>
internal sealed record EsiAnswer<T>(T Value, DateTimeOffset Time, DateTimeOffset Expires, int Pages);

/// <summary>
/// The one way to CCP's web service. Keeps every answer until it expires, asks only for changes after that, and stays inside the limits for all callers together.
/// </summary>
#pragma warning disable CA1001 // A semaphore that nobody asks for its wait handle holds nothing to let go of.
public sealed partial class EsiClient(WebSender web, TimeProvider time)
#pragma warning restore CA1001
{
    public const string Server = "https://esi.evetech.net";

    /// <summary>The version of ESI this code was written for. Read its changes before moving on: fields and whole routes can be gone.</summary>
    public const string CompatibilityDate = "2026-11-19";

    /// <summary>For routes that do not say when they expire.</summary>
    private static readonly TimeSpan ShortestLife = TimeSpan.FromSeconds(5);

    private readonly ConcurrentDictionary<(string Path, string Who), Kept> _kept = [];
    private readonly SemaphoreSlim _few = new(4);
    private long _requests;

    internal EsiLimits Limits { get; } = new(time);

    /// <summary>How many requests were really sent.</summary>
    public long Requests => Interlocked.Read(ref _requests);

    /// <summary>What is left of each limit: the group, the character it counts for, the tokens left and all tokens.</summary>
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

    /// <summary>Tells ESI to do something as a character. There is no answer but that it is done.</summary>
    internal Task PostAsync(string path, EsiSession session, CancellationToken cancel) => SendAsync(HttpMethod.Post, path, null, session, null, cancel);

    /// <summary>Forgets what was asked as a character that is signed out.</summary>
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
                // Says until when, in the words for a pause.
                Limits.Check(route, who);
            }

            if (answer.Status == HttpStatusCode.Unauthorized)
            {
                session?.Distrust();
            }

            if (answer.Status != HttpStatusCode.NotFound)
            {
                // "Not found" is a usual answer, such as for the fleet of somebody who is in none. The route is without the ID of the character.
                Trace.TraceWarning($"ESI {route}: {(int)answer.Status} {Problem(answer)}");
            }

            throw new SourceException($"ESI {path}: {(int)answer.Status} {Problem(answer)}", answer.Status, answer.RetryAfter(time.GetUtcNow()));
        }
        finally
        {
            _few.Release();
        }
    }

    // ESI says {"error": "..."}. A proxy in front of it may answer with a whole page instead.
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
