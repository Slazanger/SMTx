using System.Diagnostics;
using System.Net;

namespace SMTx.Eve.Web;

/// <summary>A source of data did not give what was asked. The message is shown to the player.</summary>
/// <param name="retryAt">Not before this. Null if the source did not say.</param>
/// <param name="isPause">The app holds back on purpose to stay inside a limit. Nothing is broken.</param>
public sealed class SourceException(string message, HttpStatusCode? status = null, DateTimeOffset? retryAt = null, bool isPause = false, Exception? inner = null) : Exception(message, inner)
{
    public HttpStatusCode? Status => status;

    public DateTimeOffset? RetryAt => retryAt;

    public bool IsPause => isPause;

    /// <summary>The short word that the server used for the problem, for those who have to tell one from another.</summary>
    public string? Code { get; init; }

    /// <summary>The same request would fail again, so asking soon is no use.</summary>
    public bool IsRefusal => status is { } code && (int)code is >= 400 and < 500 && !isPause;
}

/// <summary>A whole answer, read to the end.</summary>
public sealed class WebAnswer(HttpStatusCode status, IReadOnlyDictionary<string, string> headers, byte[] body)
{
    public HttpStatusCode Status => status;

    public byte[] Body => body;

    public string? Header(string name) => headers.GetValueOrDefault(name);

    public int? Number(string name) => int.TryParse(Header(name), System.Globalization.CultureInfo.InvariantCulture, out int value) ? value : null;

    public DateTimeOffset? Date(string name) => DateTimeOffset.TryParse(
        Header(name), System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.AssumeUniversal | System.Globalization.DateTimeStyles.AdjustToUniversal, out var value) ? value : null;

    /// <summary>What "Retry-After" says, in seconds or as a time.</summary>
    public DateTimeOffset? RetryAfter(DateTimeOffset now) => Number("Retry-After") is { } seconds ? now.AddSeconds(seconds) : Date("Retry-After");
}

/// <summary>Sends requests for every source on the internet. Says honestly which app is asking, and never anything about the player.</summary>
public sealed class WebSender(HttpMessageInvoker http, string version, TimeProvider time)
{
    private static readonly TimeSpan Patience = TimeSpan.FromSeconds(30);

    public string UserAgent { get; } = NameFor(version);

    /// <summary>How a version of the app introduces itself. The address is the public repository, which anybody can open; the one with the code is private.</summary>
    public static string NameFor(string version) => $"SMTx/{(version.Length > 0 ? version : "0")} (+https://github.com/Slazanger/SMTx-releases)";

    /// <summary>What the app uses. Tests put something else in its place.</summary>
    public static HttpMessageInvoker CreateHttp() => new(new SocketsHttpHandler
    {
        AutomaticDecompression = DecompressionMethods.All,
        PooledConnectionLifetime = TimeSpan.FromMinutes(10), // so that a changed address is noticed
        ConnectTimeout = TimeSpan.FromSeconds(15),
        UseCookies = false,
        MaxConnectionsPerServer = 4,
    });

    /// <summary>Sends a request and reads the whole answer. Any answer is returned, also a refusal. Throws <see cref="SourceException"/> if there is none.</summary>
    public async Task<WebAnswer> SendAsync(HttpRequestMessage request, CancellationToken cancel)
    {
        request.Headers.TryAddWithoutValidation("User-Agent", UserAgent);
        using var patience = new CancellationTokenSource(Patience, time);
        using var either = CancellationTokenSource.CreateLinkedTokenSource(cancel, patience.Token);
        try
        {
            using var answer = await http.SendAsync(request, either.Token).ConfigureAwait(false);
            byte[] body = await answer.Content.ReadAsByteArrayAsync(either.Token).ConfigureAwait(false);
            var headers = answer.Headers.NonValidated.Concat(answer.Content.Headers.NonValidated)
                .GroupBy(header => header.Key, StringComparer.OrdinalIgnoreCase)
                .ToDictionary(header => header.Key, header => header.First().Value.ToString(), StringComparer.OrdinalIgnoreCase);
            return new WebAnswer(answer.StatusCode, headers, body);
        }
        catch (OperationCanceledException) when (!cancel.IsCancellationRequested)
        {
            Trace.TraceWarning($"{request.RequestUri?.Host}: no answer in {Patience.TotalSeconds:0} s.");
            throw new SourceException($"{request.RequestUri?.Host}: no answer in {Patience.TotalSeconds:0} s.");
        }
        catch (Exception error) when (error is HttpRequestException or IOException)
        {
            Trace.TraceWarning($"{request.RequestUri?.Host}: {error.Message}{(error.InnerException is { } inner ? $" {inner.Message}" : "")}");
            throw new SourceException($"{request.RequestUri?.Host}: {error.Message}", inner: error);
        }
    }
}
