using System.Collections.Immutable;
using System.Text.Json.Serialization;
using SMTx.App.Settings;
using SMTx.Core.Maps;
using SMTx.Core.Sovereignty;

namespace SMTx.App.World;

/// <summary>The file with the Sovereignty Hub upgrades. Systems by ID.</summary>
internal sealed record HubFile(int Version, Dictionary<int, ImmutableArray<HubUpgrade>>? Systems)
{
    public const int CurrentVersion = 1;
}

/// <summary>
/// Sovereignty Hub upgrades, as supplied by the player. EVE only tells a corporation's own station managers what is in its hubs. Saved immediately, in a separate
/// file. Only use it on the UI thread.
/// </summary>
public sealed class HubBook
{
    private readonly SavedFile<HubFile> _file;
    private readonly Dictionary<SystemId, ImmutableArray<HubUpgrade>> _systems;

    /// <param name="folder">Null to keep everything in memory.</param>
    public HubBook(string? folder)
    {
        _file = new(folder, "hubs.json", HubJson.Default.HubFile);
        _systems = (_file.Load()?.Systems ?? []).Where(system => !system.Value.IsDefaultOrEmpty && system.Value.All(upgrade => upgrade?.Name is not null)).ToDictionary(system => new SystemId(system.Key), system => system.Value);
    }

    public event Action? Changed;

    /// <summary>Why the file could not be read or saved. Null if there is no problem.</summary>
    public string? Problem => _file.Problem;

    /// <summary>Every system with upgrades.</summary>
    public IReadOnlyDictionary<SystemId, ImmutableArray<HubUpgrade>> Systems => _systems;

    public ImmutableArray<HubUpgrade> Of(SystemId system) => _systems.GetValueOrDefault(system, []);

    /// <summary>Replaces the upgrades of these systems. An empty list removes the system.</summary>
    public void Put(IEnumerable<KeyValuePair<SystemId, ImmutableArray<HubUpgrade>>> systems)
    {
        foreach (var (system, upgrades) in systems)
        {
            if (upgrades.IsEmpty)
            {
                _systems.Remove(system);
            }
            else
            {
                _systems[system] = [.. upgrades.OrderBy(upgrade => upgrade.Slot)];
            }
        }

        _file.Save(new(HubFile.CurrentVersion, _systems.ToDictionary(system => system.Key.Value, system => system.Value)));
        Changed?.Invoke();
    }
}

[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase, DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull, IgnoreReadOnlyProperties = true)]
[JsonSerializable(typeof(HubFile))]
internal sealed partial class HubJson : JsonSerializerContext;
