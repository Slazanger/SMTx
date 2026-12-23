using System.Text.Json;
using System.Text.Json.Serialization;
using SMTx.Core.Routes;
using SMTx.Eve.Web;

namespace SMTx.Eve.EveScout;

/// <summary>The wormholes to Thera and Turnur that the EVE-Scout pilots found, from their public service. The names of the pilots are not read.</summary>
public sealed class EveScoutSource(WebSender web, TimeProvider time)
{
    private const string Address = "https://api.eve-scout.com/v2/public/signatures";

    // What the service itself says its answers are good for.
    private static readonly TimeSpan Between = TimeSpan.FromMinutes(5);

    private string? _etag;
    private WormholeList? _last;

    public Poll<WormholeList> CreatePoll() => new(LoadAsync, time, TimeSpan.FromHours(1));

    private async Task<Loaded<WormholeList>> LoadAsync(CancellationToken cancel)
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
            var records = JsonSerializer.Deserialize(answer.Body, EveScoutJson.Default.SignatureRecordArray) ?? [];
            _last = new WormholeList(now,
            [
                .. records.Where(record => record.SignatureType == "wormhole" && record is { InSystemId: > 0, ExpiresAt: not null } && (record.OutSystemId == RouteFinder.Thera.Value || record.OutSystemId == RouteFinder.Turnur.Value))
                    .Select(record => new WormholeLink(
                        record.Id ?? "", new(record.OutSystemId!.Value), record.OutSignature ?? "", new(record.InSystemId!.Value), record.InSystemName ?? $"{record.InSystemId}", record.InRegionName ?? "",
                        record.InSignature ?? "", SizeOf(record.MaxShipSize), record.ExpiresAt!.Value)),
            ]);
            _etag = answer.Header("ETag");
            return new(_last, now, now + Between);
        }
        catch (JsonException error)
        {
            throw new SourceException($"api.eve-scout.com: the wormholes cannot be read. {error.Message}", inner: error);
        }
    }

    private static HoleSize? SizeOf(string? text) => text switch
    {
        "small" => HoleSize.Small,
        "medium" => HoleSize.Medium,
        "large" => HoleSize.Large,
        "xlarge" => HoleSize.ExtraLarge,
        "capital" => HoleSize.Capital,
        _ => null,
    };
}

/// <summary>"Out" is Thera or Turnur, and "in" is the other side. A record that nobody finished can have nulls.</summary>
internal sealed record SignatureRecord(
    [property: JsonRequired] string? Id, string? SignatureType, string? MaxShipSize, [property: JsonRequired] DateTimeOffset? ExpiresAt, [property: JsonRequired] int? OutSystemId, string? OutSignature,
    int? InSystemId, string? InSystemName, string? InRegionName, string? InSignature);

[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.SnakeCaseLower)]
[JsonSerializable(typeof(SignatureRecord[]))]
internal sealed partial class EveScoutJson : JsonSerializerContext;
