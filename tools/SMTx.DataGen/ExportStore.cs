using System.Net;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace SMTx.DataGen;

/// <summary>Which export to use, with a checksum for each table. Kept in <c>data/sde.lock.json</c>.</summary>
internal sealed record ExportLock(string Release, int Build, SortedDictionary<string, string> Tables);

/// <summary>
/// CCP's static data export, downloaded once per release into a cache. CCP keeps only the newest two releases, so an older
/// one can only come from the cache. See https://developers.eveonline.com/docs/services/static-data/.
/// </summary>
internal sealed class ExportStore(string lockPath, string cache)
{
    private const string Server = "https://sde.evetech.net/tranquility/";

    public async Task<Export> OpenAsync(CancellationToken cancel)
    {
        if (!File.Exists(lockPath))
        {
            throw new DataGenException($"{lockPath} is missing. Use --update to make one from the newest export.");
        }

        var wanted = JsonSerializer.Deserialize(await File.ReadAllBytesAsync(lockPath, cancel), ExportJson.Default.ExportLock)
            ?? throw new DataGenException($"{lockPath} is empty.");
        string folder = Path.Combine(cache, wanted.Release);
        using var http = CreateClient();
        foreach (var (table, checksum) in wanted.Tables)
        {
            string path = Path.Combine(folder, table + ".jsonl");
            if (!File.Exists(path))
            {
                await DownloadAsync(http, wanted.Release, table, path, cancel);
            }

            if (Checksum(path) != checksum)
            {
                throw new DataGenException($"{path} does not match {lockPath}. Delete it to download it again.");
            }
        }

        return Export.Load(folder, wanted.Release, wanted.Build);
    }

    public async Task<Export> UpdateAsync(CancellationToken cancel)
    {
        using var http = CreateClient();
        ReleaseIndex? latest;
        try
        {
            latest = JsonSerializer.Deserialize(await http.GetByteArrayAsync(Server + "latest/", cancel), ExportJson.Default.ReleaseIndex);
        }
        catch (HttpRequestException error)
        {
            throw new DataGenException($"The newest export could not be found: {error.Message}");
        }

        if (latest is null || latest.Release.Length == 0 || !latest.Release.All(char.IsAsciiLetterOrDigit))
        {
            throw new DataGenException("The export server answered in an unexpected form. Check CCP's documentation for changes.");
        }

        string folder = Path.Combine(cache, latest.Release);
        var tables = new SortedDictionary<string, string>(StringComparer.Ordinal);
        foreach (string table in Export.Tables)
        {
            string path = Path.Combine(folder, table + ".jsonl");
            if (!File.Exists(path))
            {
                await DownloadAsync(http, latest.Release, table, path, cancel);
            }

            tables[table] = Checksum(path);
        }

        var export = Export.Load(folder, latest.Release, latest.BuildNumber);
        var json = JsonSerializer.Serialize(new ExportLock(latest.Release, latest.BuildNumber, tables), ExportJson.Default.ExportLock);
        await File.WriteAllTextAsync(lockPath, json.ReplaceLineEndings("\n") + "\n", cancel);
        return export;
    }

    private static HttpClient CreateClient()
    {
        var http = new HttpClient(new HttpClientHandler { AutomaticDecompression = DecompressionMethods.All });
        http.DefaultRequestHeaders.UserAgent.ParseAdd("SMTx.DataGen (+https://github.com/Slazanger/SMTx-releases)");
        return http;
    }

    private static async Task DownloadAsync(HttpClient http, string release, string table, string path, CancellationToken cancel)
    {
        string address = $"{Server}{release}/{table}.jsonl";
        Console.WriteLine($"Downloading {address}");
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        string part = path + ".part";
        try
        {
            await using (var source = await http.GetStreamAsync(address, cancel))
            await using (var target = File.Create(part))
            {
                await source.CopyToAsync(target, cancel);
            }

            File.Move(part, path, overwrite: true);
        }
        catch (HttpRequestException error) when (error.StatusCode is HttpStatusCode.NotFound or HttpStatusCode.Gone)
        {
            throw new DataGenException($"CCP no longer offers release {release}: it keeps only the newest two. " +
                "data/map.json in the repository is still good. To build it again, move to the newest release with --update.");
        }
        catch (HttpRequestException error)
        {
            throw new DataGenException($"{address} could not be downloaded: {error.Message}");
        }
    }

    private static string Checksum(string path)
    {
        using var stream = File.OpenRead(path);
        return Convert.ToHexStringLower(SHA256.HashData(stream));
    }
}

internal sealed record ReleaseIndex(string Release, int BuildNumber);

[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase, WriteIndented = true)]
[JsonSerializable(typeof(ExportLock))]
[JsonSerializable(typeof(ReleaseIndex))]
internal sealed partial class ExportJson : JsonSerializerContext;
