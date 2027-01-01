using System.Collections.Immutable;
using System.Text.Json.Serialization;
using SMTx.Core.Maps;
using SMTx.Core.Routes;
using SMTx.Eve.Esi;
using SMTx.Eve.Web;

namespace SMTx.Eve.Travel;

/// <summary>Finds the jump bridges that a character can see. ESI has no list of them, but each one's name says where it leads.</summary>
public sealed class BridgeSearch(EsiClient esi, SystemNames names)
{
    /// <param name="Unread">Structures that the character has no access to, or whose name does not say where they lead.</param>
    /// <param name="Problem">Why some structures are missing. Null if all of them could be requested.</param>
    public sealed record Found(ImmutableArray<BridgeEnd> Ends, ImmutableArray<long> Unread, SourceException? Problem = null);

    private const int MostErrors = 3;

    public async Task<Found> FindAsync(EsiSession session, CancellationToken cancel)
    {
        // At least three characters, as ESI requires, and the same in every language.
        string search = Uri.EscapeDataString($" {JumpBridges.Sign} ");
        var answer = await esi.GetAsync($"/characters/{session.Character}/search?categories=structure&search={search}&strict=false", TravelJson.Default.StructureSearchRecord, cancel, session).ConfigureAwait(false);
        var ends = ImmutableArray.CreateBuilder<BridgeEnd>();
        var unread = ImmutableArray.CreateBuilder<long>();
        var (errors, problem) = (0, (SourceException?)null);
        foreach (long id in answer.Value.Structure ?? [])
        {
            try
            {
                var structure = (await esi.GetAsync($"/universe/structures/{id}", TravelJson.Default.StructureRecord, cancel, session).ConfigureAwait(false)).Value;
                if (structure.TypeId != RouteText.AnsiblexType)
                {
                    continue;
                }

                // The structure's own location is known. Only the other end has to come from the name.
                if (JumpBridges.OfName(structure.Name, names) is var (_, to) && to != new SystemId(structure.SolarSystemId))
                {
                    ends.Add(new BridgeEnd(new(structure.SolarSystemId), to, id));
                }
                else
                {
                    unread.Add(id);
                }
            }
            catch (SourceException error) when (error.Status is System.Net.HttpStatusCode.Forbidden or System.Net.HttpStatusCode.NotFound)
            {
                unread.Add(id);
            }
            catch (SourceException error)
            {
                // Keep what was found so far.
                problem ??= error;
                if (error.IsPause || ++errors == MostErrors)
                {
                    break;
                }
            }
        }

        return new Found(ends.ToImmutable(), unread.ToImmutable(), problem);
    }
}

internal sealed record StructureSearchRecord(long[]? Structure);

internal sealed record StructureRecord([property: JsonRequired] string Name, [property: JsonRequired] int SolarSystemId, int? TypeId);

[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.SnakeCaseLower)]
[JsonSerializable(typeof(StructureSearchRecord))]
[JsonSerializable(typeof(StructureRecord))]
internal sealed partial class TravelJson : JsonSerializerContext;
