using System.Text.Json;
using System.Text.Json.Serialization;
using SMTx.Core.Factions;
using SMTx.Eve.Web;

namespace SMTx.Eve.Insurgencies;

/// <summary>
/// Insurgencies, from the page on EVE's website that shows them. ESI does not provide them. CCP does not document this source, so it can change or disappear
/// at any time.
/// </summary>
public sealed class InsurgencySource(WebSender web, TimeProvider time)
{
    private const string Address = "https://www.eveonline.com/api/warzone/insurgency";

    // The website itself caches its answer for ten minutes.
    private static readonly TimeSpan Between = TimeSpan.FromMinutes(15);

    public Poll<InsurgencyList> CreatePoll() => new(LoadAsync, time, TimeSpan.FromHours(2));

    private async Task<Loaded<InsurgencyList>> LoadAsync(CancellationToken cancel)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, Address);
        var answer = await web.SendAsync(request, cancel).ConfigureAwait(false);
        var now = time.GetUtcNow();
        if (answer.Status != System.Net.HttpStatusCode.OK)
        {
            throw new SourceException($"www.eveonline.com: {(int)answer.Status} {answer.Status}", answer.Status, answer.RetryAfter(now));
        }

        try
        {
            var campaigns = JsonSerializer.Deserialize(answer.Body, InsurgencyJson.Default.InsurgencyCampaignRecordArray) ?? [];
            return new(new InsurgencyList(now,
            [
                .. campaigns.Where(campaign => campaign.EndDateTime is null || campaign.EndDateTime > now).Select(campaign => new Insurgency(
                    campaign.CampaignId, new(campaign.PirateFactionId), new(campaign.OriginSolarSystem.Id),
                    [
                        .. (campaign.Insurgencies ?? []).Select(system => new InsurgencySystem(
                            new(system.SolarSystem.Id), system.CorruptionPercentage, system.CorruptionState, system.SuppressionPercentage, system.SuppressionState)),
                    ],
                    campaign.CorruptionThresHold, campaign.SuppressionThresHold, campaign.StartDateTime)),
            ]), now, now + Between);
        }
        catch (JsonException error)
        {
            throw new SourceException($"www.eveonline.com: the insurgencies cannot be read. {error.Message}", inner: error);
        }
    }
}

// The website's own format. "ThresHold" is its spelling.
internal sealed record InsurgencyCampaignRecord(
    [property: JsonRequired] int CampaignId, int PirateFactionId, int CorruptionThresHold, int SuppressionThresHold, DateTimeOffset? StartDateTime, DateTimeOffset? EndDateTime,
    [property: JsonRequired] InsurgencyPlaceRecord OriginSolarSystem, InsurgencySystemRecord[]? Insurgencies);

internal sealed record InsurgencySystemRecord(
    [property: JsonRequired] InsurgencyPlaceRecord SolarSystem, double CorruptionPercentage, int CorruptionState, double SuppressionPercentage, int SuppressionState);

internal sealed record InsurgencyPlaceRecord([property: JsonRequired] int Id);

[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase)]
[JsonSerializable(typeof(InsurgencyCampaignRecord[]))]
internal sealed partial class InsurgencyJson : JsonSerializerContext;
