namespace SMTx.Browser;

/// <summary>Lets the browser send the requests. It says itself who is asking, and before any header of our own it asks the server for permission, which not every server gives.</summary>
internal sealed class BrowserHttp() : DelegatingHandler(new HttpClientHandler())
{
    /// <summary>ESI reads this one in place of "User-Agent", which pages must not change.</summary>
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
