using System.Buffers.Text;
using System.Collections.Immutable;
using System.Globalization;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization.Metadata;
using SMTx.Core.Characters;
using SMTx.Eve.Web;

namespace SMTx.Eve.SignIn;

/// <summary>
/// Signs characters in on EVE's own website. The app never sees a password. It is a public client: instead of a client secret it proves with a one-time code
/// (PKCE) that the one who asked is the one who gets the answer.
/// </summary>
/// <param name="port">Where the browser comes back to. EVE only accepts the callback that is registered for the app, so only tests use another one.</param>
/// <param name="app">Where the browser comes back to instead, on phones.</param>
public sealed class SsoClient(WebSender web, TimeProvider time, int port = SsoClient.UsualPort, AppCallback? app = null)
{
    public const int UsualPort = CallbackListener.Port;

    /// <summary>What the player has to register as the callback of the app on a computer.</summary>
    public const string Callback = "http://localhost:8763/callback/";

    private const string Metadata = "https://login.eveonline.com/.well-known/oauth-authorization-server";

    private MetadataRecord? _metadata;
    private KeysRecord? _keys;

    /// <summary>Opens the sign-in page and waits until the player is done there.</summary>
    /// <param name="open">Shows a page in the player's browser.</param>
    /// <exception cref="SourceException">It did not work, or the player said no.</exception>
    public async Task<SsoTokens> SignInAsync(string clientId, IReadOnlyCollection<string> scopes, Func<Uri, Task> open, SignInPages pages, CancellationToken cancel)
    {
        var metadata = await MetadataAsync(cancel).ConfigureAwait(false);
        string state = Base64Url.EncodeToString(RandomNumberGenerator.GetBytes(24)), verifier = Base64Url.EncodeToString(RandomNumberGenerator.GetBytes(32));
        using ISignInCallback callback = app?.Expect(state) ?? new CallbackListener(state, pages, port);
        await open(PageFor(metadata, clientId, scopes, state, verifier, callback.Address)).ConfigureAwait(false);
        string code = await callback.WaitAsync(cancel).ConfigureAwait(false);
        return await AskAsync(clientId, new() { ["grant_type"] = "authorization_code", ["code"] = code, ["client_id"] = clientId, ["code_verifier"] = verifier }, null, cancel).ConfigureAwait(false);
    }

    /// <summary>Gets a new access token. The refresh token in the answer can be another one, and then the old one is worth nothing.</summary>
    public Task<SsoTokens> RefreshAsync(string clientId, string refreshToken, CancellationToken cancel) =>
        AskAsync(clientId, new() { ["grant_type"] = "refresh_token", ["refresh_token"] = refreshToken, ["client_id"] = clientId }, refreshToken, cancel);

    /// <summary>Tells EVE that this app may no longer use the token.</summary>
    public async Task RevokeAsync(string clientId, string refreshToken, CancellationToken cancel)
    {
        var metadata = await MetadataAsync(cancel).ConfigureAwait(false);
        if (metadata.RevocationEndpoint is { } address)
        {
            await PostAsync(address, new() { ["token_type_hint"] = "refresh_token", ["token"] = refreshToken, ["client_id"] = clientId }, cancel).ConfigureAwait(false);
        }
    }

    internal static Uri PageFor(MetadataRecord metadata, string clientId, IEnumerable<string> scopes, string state, string verifier, string callback)
    {
        var parts = new (string Name, string Value)[]
        {
            ("response_type", "code"), ("client_id", clientId), ("redirect_uri", callback), ("scope", string.Join(' ', scopes)), ("state", state),
            ("code_challenge", Base64Url.EncodeToString(SHA256.HashData(Encoding.ASCII.GetBytes(verifier)))), ("code_challenge_method", "S256"),
        };
        return new Uri($"{metadata.AuthorizationEndpoint}?{string.Join('&', parts.Select(part => $"{part.Name}={Uri.EscapeDataString(part.Value)}"))}");
    }

    private async Task<SsoTokens> AskAsync(string clientId, Dictionary<string, string> form, string? refreshToken, CancellationToken cancel)
    {
        var metadata = await MetadataAsync(cancel).ConfigureAwait(false);
        var answer = await PostAsync(metadata.TokenEndpoint, form, cancel).ConfigureAwait(false);
        var tokens = Read(answer.Body, SsoJson.Default.TokenRecord);
        return await CheckAsync(tokens.AccessToken, tokens.RefreshToken ?? refreshToken ?? throw Bad("no refresh token"), clientId, cancel).ConfigureAwait(false);
    }

    /// <summary>Makes sure that EVE made the token, for this app, and that it still holds.</summary>
    private async Task<SsoTokens> CheckAsync(string token, string refreshToken, string clientId, CancellationToken cancel)
    {
        string[] parts = token.Split('.');
        if (parts.Length != 3)
        {
            throw Bad("not a token");
        }

        byte[] signature;
        JwtHeaderRecord header;
        JwtRecord claims;
        try
        {
            header = Read(Base64Url.DecodeFromChars(parts[0]), SsoJson.Default.JwtHeaderRecord);
            claims = Read(Base64Url.DecodeFromChars(parts[1]), SsoJson.Default.JwtRecord);
            signature = Base64Url.DecodeFromChars(parts[2]);
        }
        catch (FormatException)
        {
            throw Bad("not a token");
        }

        if (header.Alg != "RS256" || await KeyAsync(header.Kid, cancel).ConfigureAwait(false) is not { N: { } n, E: { } e })
        {
            throw Bad("an unknown signature");
        }

        bool isSigned;
        try
        {
            using var rsa = RSA.Create(new RSAParameters { Modulus = Base64Url.DecodeFromChars(n), Exponent = Base64Url.DecodeFromChars(e) });
            isSigned = rsa.VerifyData(Encoding.ASCII.GetBytes($"{parts[0]}.{parts[1]}"), signature, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
        }
        catch (CryptographicException)
        {
            isSigned = false; // macOS says it this way when a signature has the wrong length
        }

        if (!isSigned)
        {
            throw Bad("a wrong signature");
        }

        var expires = DateTimeOffset.FromUnixTimeSeconds(claims.Exp);
        var audience = Texts(claims.Aud);
        if (claims.Iss?.TrimEnd('/') is not ("https://login.eveonline.com" or "login.eveonline.com"))
        {
            throw Bad("made by somebody else");
        }

        if (!audience.Contains(clientId) || !audience.Contains("EVE Online"))
        {
            throw Bad("made for another app");
        }

        if (expires <= time.GetUtcNow())
        {
            throw Bad("already expired. Is the clock of this computer right?");
        }

        const string Subject = "CHARACTER:EVE:";
        if (claims.Sub?.StartsWith(Subject, StringComparison.Ordinal) != true || !long.TryParse(claims.Sub.AsSpan(Subject.Length), NumberStyles.None, CultureInfo.InvariantCulture, out long id))
        {
            throw Bad("without a character");
        }

        return new SsoTokens(new(id), claims.Name ?? claims.Sub, token, refreshToken, expires, Texts(claims.Scp));
    }

    private static ImmutableArray<string> Texts(JsonElement value) => value.ValueKind switch
    {
        JsonValueKind.String => [value.GetString()!],
        JsonValueKind.Array => [.. value.EnumerateArray().Where(item => item.ValueKind == JsonValueKind.String).Select(item => item.GetString()!)],
        _ => [],
    };

    private async Task<KeyRecord?> KeyAsync(string? id, CancellationToken cancel)
    {
        if (_keys is null || Find() is null)
        {
            // EVE can change its keys at any time.
            var metadata = await MetadataAsync(cancel).ConfigureAwait(false);
            _keys = Read((await GetAsync(metadata.JwksUri, cancel).ConfigureAwait(false)).Body, SsoJson.Default.KeysRecord);
        }

        return Find();

        KeyRecord? Find() => _keys.Keys.FirstOrDefault(key => key.Kty == "RSA" && key.Kid == id);
    }

    private async Task<MetadataRecord> MetadataAsync(CancellationToken cancel) =>
        _metadata ??= Read((await GetAsync(Metadata, cancel).ConfigureAwait(false)).Body, SsoJson.Default.MetadataRecord);

    private async Task<WebAnswer> GetAsync(string address, CancellationToken cancel)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, address);
        return Good(await web.SendAsync(request, cancel).ConfigureAwait(false));
    }

    private async Task<WebAnswer> PostAsync(string address, Dictionary<string, string> form, CancellationToken cancel)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, address) { Content = new FormUrlEncodedContent(form) };
        return Good(await web.SendAsync(request, cancel).ConfigureAwait(false));
    }

    private WebAnswer Good(WebAnswer answer)
    {
        if (answer.Status == HttpStatusCode.OK)
        {
            return answer;
        }

        // Only the short code: nothing that could repeat what was sent.
        string? code = null;
        try
        {
            code = JsonSerializer.Deserialize(answer.Body, SsoJson.Default.TokenErrorRecord)?.Error;
        }
        catch (JsonException)
        {
            // Not from the sign-in service itself, but from something in front of it. The status has to do.
        }

        throw new SourceException($"EVE sign-in: {(int)answer.Status} {code ?? answer.Status.ToString()}", answer.Status, answer.RetryAfter(time.GetUtcNow())) { Code = code };
    }

    private static T Read<T>(byte[] body, JsonTypeInfo<T> type)
    {
        try
        {
            return JsonSerializer.Deserialize(body, type) ?? throw new JsonException();
        }
        catch (JsonException)
        {
            // The error of the reader can quote what it read, and that can be a token.
            throw new SourceException("EVE sign-in: the answer cannot be read.");
        }
    }

    private static SourceException Bad(string what) => new($"EVE sign-in: the token is not valid ({what}).");
}
