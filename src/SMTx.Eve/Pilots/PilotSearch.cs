using System.Collections.Immutable;
using System.Text.Json.Serialization;
using SMTx.Core.Organisations;
using SMTx.Core.Scans;
using SMTx.Eve.Esi;
using SMTx.Eve.Web;

namespace SMTx.Eve.Pilots;

/// <summary>Finds out who the pilots of a list are, from ESI. It needs two requests for five hundred names.</summary>
public sealed class PilotSearch(EsiClient esi)
{
    /// <summary>As many names as ESI takes at once.</summary>
    private const int MostNames = 500;

    /// <param name="Unknown">Names that no character has.</param>
    public sealed record Found(ImmutableArray<Pilot> Pilots, ImmutableArray<string> Unknown);

    /// <exception cref="SourceException">ESI did not answer.</exception>
    public async Task<Found> FindAsync(IReadOnlyList<string> names, CancellationToken cancel)
    {
        var pilots = ImmutableArray.CreateBuilder<Pilot>();
        foreach (string[] part in names.Chunk(MostNames))
        {
            var known = (await esi.PostAsync("/universe/ids", part, PilotJson.Default.StringArray, PilotJson.Default.IdsRecord, cancel).ConfigureAwait(false)).Characters ?? [];
            if (known.Length == 0)
            {
                continue;
            }

            // Two characters can have had the same name in the past. The one that was asked for counts.
            var characters = known.DistinctBy(character => character.Id).ToDictionary(character => character.Id, character => character.Name);
            var groups = await esi.PostAsync("/characters/affiliation", characters.Keys.ToArray(), PilotJson.Default.Int64Array, PilotJson.Default.MemberRecordArray, cancel).ConfigureAwait(false);
            pilots.AddRange(groups.Where(member => characters.ContainsKey(member.CharacterId))
                .Select(member => new Pilot(new(member.CharacterId), characters[member.CharacterId], new Affiliation(new(member.CorporationId), member.AllianceId is > 0 and { } alliance ? new(alliance) : null))));
        }

        var found = pilots.Select(pilot => pilot.Name).ToHashSet(StringComparer.OrdinalIgnoreCase);
        return new(pilots.ToImmutable(), [.. names.Where(name => !found.Contains(name))]);
    }
}

/// <summary>Everything that has one of the names, by kind. Only characters matter here.</summary>
internal sealed record IdsRecord(CharacterRecord[]? Characters);

internal sealed record CharacterRecord([property: JsonRequired] long Id, [property: JsonRequired] string Name);

internal sealed record MemberRecord([property: JsonRequired] long CharacterId, [property: JsonRequired] long CorporationId, long? AllianceId);

[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.SnakeCaseLower)]
[JsonSerializable(typeof(string[]))]
[JsonSerializable(typeof(long[]))]
[JsonSerializable(typeof(IdsRecord))]
[JsonSerializable(typeof(MemberRecord[]))]
internal sealed partial class PilotJson : JsonSerializerContext;
