using System.Buffers.Text;
using System.Security.Cryptography;
using System.Text;

namespace SMTx.Tests.Shared;

/// <summary>Stands in for EVE's sign-in service, with a key of its own.</summary>
internal sealed class FakeSso : IDisposable
{
    public const string Client = "example-client", Issuer = "https://login.eveonline.com", Location = "esi-location.read_location.v1", Online = "esi-location.read_online.v1";

    private readonly FakeWeb _web;
    private readonly TimeProvider _time;
    private readonly RSA _key = RSA.Create(2048);

    public FakeSso(FakeWeb web, TimeProvider time)
    {
        (_web, _time) = (web, time);
        web.Put("/.well-known/oauth-authorization-server", """
            {"issuer":"https://login.eveonline.com","authorization_endpoint":"https://login.eveonline.com/v2/oauth/authorize","token_endpoint":"https://login.eveonline.com/v2/oauth/token",
             "revocation_endpoint":"https://login.eveonline.com/v2/oauth/revoke","jwks_uri":"https://login.eveonline.com/oauth/jwks"}
            """);
        var key = _key.ExportParameters(false);
        web.Put("/oauth/jwks", $$"""{"keys":[{"alg":"RS256","kid":"JWT-Signature-Key","kty":"RSA","use":"sig","e":"{{Base64Url.EncodeToString(key.Exponent)}}","n":"{{Base64Url.EncodeToString(key.Modulus)}}"}],"SkipUnresolvedJsonWebKeys":true}""");
    }

    /// <summary>The scopes allowed by the characters in <see cref="Know"/>, as a JSON list.</summary>
    public string Allowed { get; set; } = $"""["{Location}","{Online}"]""";

    /// <summary>Sets the service's answer to the next code or refresh token.</summary>
    public void Answer(string token, string refresh = "refresh-2") => _web.Put("/v2/oauth/token", Body(token, refresh));

    /// <summary>Recognises some characters by their refresh token, and returns the same token to each of them.</summary>
    public void Know(params (string Refresh, long Id, string Name)[] characters) => _web.Put("/v2/oauth/token", _ =>
    {
        string body = _web.Requests[^1].Body;
        var found = characters.FirstOrDefault(character => body.Contains($"refresh_token={character.Refresh}&", StringComparison.Ordinal));
        return found.Refresh is null ? FakeWeb.Answer("""{"error":"invalid_grant"}""", System.Net.HttpStatusCode.BadRequest) : FakeWeb.Answer(Body(Token(found.Id, found.Name, scopes: Allowed), found.Refresh));
    });

    public string Token(
        long id = 90000001, string name = "Example Pilot", string issuer = Issuer, string audience = $"""["{Client}","EVE Online"]""", double seconds = 1200, string algorithm = "RS256",
        string keyId = "JWT-Signature-Key", RSA? key = null, string scopes = $"""["{Location}","{Online}"]""")
    {
        string head = Encode($$"""{"alg":"{{algorithm}}","kid":"{{keyId}}","typ":"JWT"}""");
        string claims = Encode($$"""{"scp":{{scopes}},"sub":"CHARACTER:EVE:{{id}}","name":"{{name}}","aud":{{audience}},"iss":"{{issuer}}","exp":{{_time.GetUtcNow().AddSeconds(seconds).ToUnixTimeSeconds()}}}""");
        return $"{head}.{claims}.{Base64Url.EncodeToString((key ?? _key).SignData(Encoding.ASCII.GetBytes($"{head}.{claims}"), HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1))}";

        static string Encode(string text) => Base64Url.EncodeToString(Encoding.UTF8.GetBytes(text));
    }

    public void Dispose() => _key.Dispose();

    private static string Body(string token, string refresh) => $$"""{"access_token":"{{token}}","expires_in":1199,"token_type":"Bearer","refresh_token":"{{refresh}}"}""";
}
