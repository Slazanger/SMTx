using System.Collections.Immutable;
using System.Text.Json;
using System.Text.Json.Serialization;
using SMTx.Core.Characters;

namespace SMTx.Eve.SignIn;

/// <summary>The result of EVE's sign-in for one character. Both tokens are secrets: never log or print them, or save them outside the credential store.</summary>
/// <param name="AccessToken">Gives access to ESI for about twenty minutes.</param>
/// <param name="RefreshToken">Used to get the next access token, until the player signs out or changes their password.</param>
public sealed record SsoTokens(CharacterId Character, string Name, string AccessToken, string RefreshToken, DateTimeOffset Expires, ImmutableArray<string> Scopes)
{
    // The compiler-generated version would write the tokens into any log or error that includes this record.
    public override string ToString() => $"Tokens of character {Character}";
}

/// <summary>The permissions that the app can ask for. It asks only for those a feature uses. All except <see cref="Waypoints"/> are read-only.</summary>
public static class Scopes
{
    public const string Location = "esi-location.read_location.v1", Online = "esi-location.read_online.v1",
        Contacts = "esi-characters.read_contacts.v1", CorporationContacts = "esi-corporations.read_contacts.v1", AllianceContacts = "esi-alliances.read_contacts.v1",
        Waypoints = "esi-ui.write_waypoint.v1", SearchStructures = "esi-search.search_structures.v1", ReadStructures = "esi-universe.read_structures.v1",
        Fleet = "esi-fleets.read_fleet.v1", JumpClones = "esi-clones.read_clones.v1", Implants = "esi-clones.read_implants.v1";

    /// <summary>Where the character is and whether the client is running. Signing in is pointless without these.</summary>
    public static ImmutableArray<string> Always { get; } = [Location, Online];

    /// <summary>The character's standings towards others.</summary>
    public static ImmutableArray<string> Standings { get; } = [Contacts, CorporationContacts, AllianceContacts];

    /// <summary>The structures that the character can see, used to find jump bridges.</summary>
    public static ImmutableArray<string> Structures { get; } = [SearchStructures, ReadStructures];

    /// <summary>Where the clones are and which implants they have. Structures have no name without <see cref="ReadStructures"/>.</summary>
    public static ImmutableArray<string> Clones { get; } = [JumpClones, Implants];
}

internal sealed record MetadataRecord(
    [property: JsonRequired] string AuthorizationEndpoint, [property: JsonRequired] string TokenEndpoint, [property: JsonRequired] string JwksUri, string? RevocationEndpoint);

internal sealed record TokenRecord([property: JsonRequired] string AccessToken, string? RefreshToken);

internal sealed record TokenErrorRecord(string? Error, string? ErrorDescription);

internal sealed record KeysRecord([property: JsonRequired] KeyRecord[] Keys);

internal sealed record KeyRecord(string? Kid, string? Kty, string? N, string? E);

internal sealed record JwtHeaderRecord(string? Alg, string? Kid);

/// <param name="Aud">A string or a list of strings.</param>
/// <param name="Scp">The same. Missing if the player granted no permissions.</param>
internal sealed record JwtRecord(string? Iss, JsonElement Aud, string? Sub, string? Name, JsonElement Scp, [property: JsonRequired] long Exp);

[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.SnakeCaseLower)]
[JsonSerializable(typeof(MetadataRecord))]
[JsonSerializable(typeof(TokenRecord))]
[JsonSerializable(typeof(TokenErrorRecord))]
[JsonSerializable(typeof(KeysRecord))]
[JsonSerializable(typeof(JwtHeaderRecord))]
[JsonSerializable(typeof(JwtRecord))]
internal sealed partial class SsoJson : JsonSerializerContext;
