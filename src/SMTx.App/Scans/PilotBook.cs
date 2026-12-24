using System.Text.Json.Serialization;
using SMTx.App.Settings;
using SMTx.Core.Characters;
using SMTx.Core.Scans;
using SMTx.Eve.Pilots;

namespace SMTx.App.Scans;

/// <summary>The file with the player's notes on pilots, and what zKillboard said about them. Pilots by character ID.</summary>
internal sealed record PilotFile(int Version, Dictionary<long, PilotTags>? Tags, Dictionary<long, KnownPilot>? Known)
{
    public const int CurrentVersion = 1;
}

/// <summary>What the player and zKillboard know about pilots, kept over a restart. Use it on the UI thread.</summary>
public sealed class PilotBook
{
    private readonly SavedFile<PilotFile> _file;
    private readonly Dictionary<CharacterId, PilotTags> _tags;
    private readonly PilotRecords? _records;

    /// <param name="folder">Null keeps everything in memory.</param>
    /// <param name="records">Null without internet.</param>
    public PilotBook(string? folder, PilotRecords? records)
    {
        (_file, _records) = (new(folder, "pilots.json", PilotJson.Default.PilotFile), records);
        var saved = _file.Load();
        _tags = (saved?.Tags ?? []).ToDictionary(pilot => new CharacterId(pilot.Key), pilot => pilot.Value);
        foreach (var (pilot, known) in (saved?.Known ?? []).Where(pilot => pilot.Value is not null))
        {
            records?.Remember(new(pilot), known);
        }
    }

    /// <summary>Why the file could not be read or saved. Null if all is well.</summary>
    public string? Problem => _file.Problem;

    public PilotTags TagsOf(CharacterId pilot) => _tags.GetValueOrDefault(pilot);

    public void Tag(CharacterId pilot, PilotTags tags)
    {
        if (tags == PilotTags.None)
        {
            _tags.Remove(pilot);
        }
        else
        {
            _tags[pilot] = tags;
        }

        Save();
    }

    public void Save() => _file.Save(new(PilotFile.CurrentVersion, _tags.ToDictionary(pilot => pilot.Key.Value, pilot => pilot.Value), _records?.Known.ToDictionary(pilot => pilot.Key.Value, pilot => pilot.Value)));
}

[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase, DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull, IgnoreReadOnlyProperties = true, UseStringEnumConverter = true)]
[JsonSerializable(typeof(PilotFile))]
internal sealed partial class PilotJson : JsonSerializerContext;
