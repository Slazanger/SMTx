using System.Collections.Immutable;
using System.Text.Json;
using System.Text.Json.Serialization;
using SMTx.Core.Characters;

namespace SMTx.Eve.SignIn;

/// <summary>What EVE's sign-in gave for one character. Both tokens are secrets: never log, print or save them outside the credential store.</summary>
/// <param name="AccessToken">Opens ESI for about twenty minutes.</param>
/// <param name="RefreshToken">Gets the next access token, until the player signs out or changes the password.</param>
public sealed record SsoTokens(CharacterId Character, string Name, string AccessToken, string RefreshToken, DateTimeOffset Expires, ImmutableArray<string> Scopes)
{
    // The compiler's own would write the tokens into any log or error that includes this.
    public override string ToString() => $"Tokens of character {Character}";
}

/// <summary>What the app may be allowed to read. It asks only for what a feature uses, and never to change anything.</summary>
public static class Scopes
{
    public const string Location = "esi-location.read_location.v1", Online = "esi-location.read_online.v1",
        Contacts = "esi-characters.read_contacts.v1", CorporationContacts = "esi-corporations.read_contacts.v1", AllianceContacts = "esi-alliances.read_contacts.v1";

    public static ImmutableArray<string> All { get; } = [Location, Online, Contacts, CorporationContacts, AllianceContacts];
}

internal sealed record MetadataRecord(
    [property: JsonRequired] string AuthorizationEndpoint, [property: JsonRequired] string TokenEndpoint, [property: JsonRequired] string JwksUri, string? RevocationEndpoint);

internal sealed record TokenRecord([property: JsonRequired] string AccessToken, string? RefreshToken);

internal sealed record TokenErrorRecord(string? Error, string? ErrorDescription);

internal sealed record KeysRecord([property: JsonRequired] KeyRecord[] Keys);

internal sealed record KeyRecord(string? Kid, string? Kty, string? N, string? E);

internal sealed record JwtHeaderRecord(string? Alg, string? Kid);

/// <param name="Aud">A text or a list of them.</param>
/// <param name="Scp">The same. Missing if the player allowed nothing.</param>
internal sealed record JwtRecord(string? Iss, JsonElement Aud, string? Sub, string? Name, JsonElement Scp, [property: JsonRequired] long Exp);

[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.SnakeCaseLower)]
[JsonSerializable(typeof(MetadataRecord))]
[JsonSerializable(typeof(TokenRecord))]
[JsonSerializable(typeof(TokenErrorRecord))]
[JsonSerializable(typeof(KeysRecord))]
[JsonSerializable(typeof(JwtHeaderRecord))]
[JsonSerializable(typeof(JwtRecord))]
internal sealed partial class SsoJson : JsonSerializerContext;
