namespace SMTx.Browser;

/// <summary>
/// Lets the browser send the requests. The browser identifies itself, and before sending any custom header it asks the server for permission,
/// which not every server gives.
/// </summary>
internal sealed class BrowserHttp() : DelegatingHandler(new HttpClientHandler())
{
    /// <summary>ESI accepts a header of its own in place of "User-Agent", which pages must not change.</summary>
    private const string EsiHost = "esi.evetech.net";

    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancel)
    {
        if (request.Headers.NonValidated.TryGetValues("User-Agent", out var name))
        {
            request.Headers.Remove("User-Agent");
            if (request.RequestUri?.Host == EsiHost)
            {
                request.Headers.TryAddWithoutValidation("X-User-Agent", name.ToString());
            }
        }

        return base.SendAsync(request, cancel);
    }
}
