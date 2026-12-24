using System.Text.Json;
using System.Text.Json.Serialization;
using SMTx.Core.Maps;
using SMTx.Core.Universe;
using SMTx.Eve.Web;

namespace SMTx.Eve.EveScout;

/// <summary>The metaliminal storms that the EVE-Scout pilots saw, from their public service. The names of the pilots are not read.</summary>
public sealed class StormSource(WebSender web, JumpMap jumps, TimeProvider time)
{
    private const string Address = "https://api.eve-scout.com/v2/public/observations";

    // What the service itself says its answers are good for.
    private static readonly TimeSpan Between = TimeSpan.FromHours(1);

    private string? _etag;
    private StormList? _last;

    public Poll<StormList> CreatePoll() => new(LoadAsync, time, TimeSpan.FromHours(6));

    private async Task<Loaded<StormList>> LoadAsync(CancellationToken cancel)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, Address);
        if (_etag is not null && _last is not null)
        {
            request.Headers.TryAddWithoutValidation("If-None-Match", _etag);
        }

        var answer = await web.SendAsync(request, cancel).ConfigureAwait(false);
        var now = time.GetUtcNow();
        if (answer.Status == System.Net.HttpStatusCode.NotModified && _last is not null)
        {
            _last = _last with { Time = now };
            return new(_last, now, now + Between);
        }

        if (answer.Status != System.Net.HttpStatusCode.OK)
        {
            throw new SourceException($"api.eve-scout.com: {(int)answer.Status} {answer.Status}", answer.Status, answer.RetryAfter(now));
        }

        try
        {
            // There are other things on the list as well, such as places to visit.
            var records = JsonSerializer.Deserialize(answer.Body, StormJson.Default.ObservationRecordArray) ?? [];
            _last = StormList.Create(now, records.Where(record => record?.ObservationCategory == "storm" && record.SystemId > 0)
                .Select(record => (Kind: KindOf(record.ObservationType), Record: record)).Where(storm => storm.Kind is not null)
                .Select(storm => new Storm(storm.Kind!.Value, new(storm.Record.SystemId!.Value), storm.Record.CreatedAt ?? throw new JsonException("A storm has no time"))).DistinctBy(storm => (storm.Kind, storm.Center)), jumps);
            _etag = answer.Header("ETag");
            return new(_last, now, now + Between);
        }
        catch (JsonException error)
        {
            throw new SourceException($"api.eve-scout.com: the storms cannot be read. {error.Message}", inner: error);
        }
    }

    /// <summary>There are two of each kind, told apart by a letter at the end that says nothing about the storm.</summary>
    private static StormKind? KindOf(string? type) => type?.Split('_')[0] switch
    {
        "electric" => StormKind.Electric,
        "exotic" => StormKind.Exotic,
        "gamma" => StormKind.Gamma,
        "plasma" => StormKind.Plasma,
        _ => null,
    };
}

internal sealed record ObservationRecord(string? ObservationCategory, string? ObservationType, DateTimeOffset? CreatedAt, int? SystemId);

[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.SnakeCaseLower)]
[JsonSerializable(typeof(ObservationRecord[]))]
internal sealed partial class StormJson : JsonSerializerContext;
