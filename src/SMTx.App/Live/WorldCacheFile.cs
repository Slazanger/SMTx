using System.Collections.Immutable;
using System.Diagnostics;
using System.Text.Json;
using System.Text.Json.Serialization;
using SMTx.Core.Kills;
using SMTx.Eve.Esi;
using SMTx.Eve.ZKillboard;

namespace SMTx.App.Live;

public sealed record SavedNpcKills(DateTimeOffset Time, IReadOnlyDictionary<int, int> Kills);

/// <summary>What was asked from the internet and is worth keeping over a restart. Losing it costs a few requests and nothing else.</summary>
/// <param name="OwnerColours">Up to beta 5 there were "Colours", which had another way to choose greys. They are not read.</param>
public sealed record WorldCache(int Version, Dictionary<long, KnownName>? Names, IReadOnlyList<SavedNpcKills>? NpcKills, FeedPosition? Feed, ImmutableArray<Kill>? Kills,
    Dictionary<long, SavedColour>? OwnerColours = null)
{
    public const int CurrentVersion = 1;
}

/// <summary>Keeps the cache next to the settings, in a file that can be deleted at any time.</summary>
internal sealed class WorldCacheFile(string? folder)
{
    private readonly string? _path = folder is null ? null : Path.Combine(folder, "cache.json");
    private readonly Lock _saving = new();

    public WorldCache Load()
    {
        var empty = new WorldCache(WorldCache.CurrentVersion, null, null, null, null);
        if (_path is null || !File.Exists(_path))
        {
            return empty;
        }

        try
        {
            using var file = File.OpenRead(_path);
            return JsonSerializer.Deserialize(file, CacheJson.Default.WorldCache) is { Version: WorldCache.CurrentVersion } cache ? cache : empty;
        }
        catch (Exception error) when (error is JsonException or IOException or UnauthorizedAccessException)
        {
            Trace.TraceWarning($"The cache cannot be read, so the app starts without it: {error.Message}");
            return empty;
        }
    }

    public void Save(WorldCache cache)
    {
        if (_path is null)
        {
            return;
        }

        lock (_saving)
        {
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(_path)!);
                string next = _path + ".new";
                using (var file = File.Create(next))
                {
                    JsonSerializer.Serialize(file, cache, CacheJson.Default.WorldCache);
                }

                File.Move(next, _path, overwrite: true);
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException)
            {
                // The settings tell the player when the folder cannot be written to.
                Trace.TraceWarning($"The cache cannot be saved: {error.Message}");
            }
        }
    }
}

[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase, DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull)]
[JsonSerializable(typeof(WorldCache))]
internal sealed partial class CacheJson : JsonSerializerContext;
