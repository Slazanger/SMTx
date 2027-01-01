using System.Net;
using System.Text;

namespace SMTx.Tests.Shared;

/// <summary>Stands in for the internet: answers immediately, on the same thread, with whatever a test put there.</summary>
internal sealed class FakeWeb : HttpMessageHandler
{
    private readonly Dictionary<string, Func<HttpRequestMessage, HttpResponseMessage>> _pages = [];

    public sealed record Asked(string Method, string Address, string Body, IReadOnlyDictionary<string, string> Headers);

    public List<Asked> Requests { get; } = [];

    /// <summary>The computer has no connection.</summary>
    public bool IsDown { get; set; }

    /// <summary>When an answer from an address expires, for servers that say so. Null for an address that does not.</summary>
    public Func<string, DateTimeOffset?>? Expires { get; set; }

    public int Count(string part) => Requests.Count(request => request.Address.Contains(part, StringComparison.Ordinal));

    /// <param name="address">With or without the "https://" and the server; the end has to match.</param>
    /// <param name="headers">Such as "ETag: \"a\"".</param>
    public void Put(string address, string body, HttpStatusCode status = HttpStatusCode.OK, params string[] headers) =>
        Put(address, _ => Answer(body, status, headers));

    public void Put(string address, Func<HttpRequestMessage, HttpResponseMessage> answer) => _pages[address] = answer;

    public static HttpResponseMessage Answer(string body, HttpStatusCode status = HttpStatusCode.OK, params string[] headers)
    {
        var answer = new HttpResponseMessage(status) { Content = new StringContent(body, Encoding.UTF8, "application/json") };
        foreach (string header in headers)
        {
            string[] sides = header.Split(": ", 2);
            if (!answer.Headers.TryAddWithoutValidation(sides[0], sides[1]))
            {
                answer.Content.Headers.TryAddWithoutValidation(sides[0], sides[1]);
            }
        }

        return answer;
    }

    protected override HttpResponseMessage Send(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        string address = request.RequestUri!.ToString();
        using var reader = new StreamReader(request.Content?.ReadAsStream(cancellationToken) ?? Stream.Null);
        Requests.Add(new Asked(request.Method.Method, address, reader.ReadToEnd(), request.Headers.ToDictionary(header => header.Key, header => string.Join(' ', header.Value))));
        return IsDown ? throw new HttpRequestException("No connection.")
            : _pages.FirstOrDefault(page => address.EndsWith(page.Key, StringComparison.Ordinal)).Value is { } page ? Dated(page(request), address)
            : Answer("""{"error":"Not found"}""", HttpStatusCode.NotFound);
    }

    private HttpResponseMessage Dated(HttpResponseMessage answer, string address)
    {
        if (Expires?.Invoke(address) is { } until)
        {
            answer.Content.Headers.Expires = until;
        }

        return answer;
    }

    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        try
        {
            return Task.FromResult(Send(request, cancellationToken));
        }
        catch (Exception error) when (error is HttpRequestException or OperationCanceledException)
        {
            return Task.FromException<HttpResponseMessage>(error);
        }
    }
}
