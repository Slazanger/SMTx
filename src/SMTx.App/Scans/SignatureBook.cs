using System.Text.Json.Serialization;
using SMTx.App.Settings;
using SMTx.Core.Maps;
using SMTx.Core.Scans;

namespace SMTx.App.Scans;

/// <summary>The file that stores the signatures, with systems by ID.</summary>
internal sealed record SignatureFile(int Version, Dictionary<int, SystemSignatures>? Systems)
{
    public const int CurrentVersion = 1;
}

/// <summary>
/// The signatures that the player pasted, for each system. They are saved immediately, in their own file next to the settings. Use it on the UI thread. It never removes
/// a signature by itself, because only the player can know which ones are gone.
/// </summary>
public sealed class SignatureBook
{
    private readonly SavedFile<SignatureFile> _file;
    private readonly Dictionary<SystemId, SystemSignatures> _systems;

    /// <param name="folder">Null keeps everything in memory.</param>
    public SignatureBook(string? folder)
    {
        _file = new(folder, "signatures.json", SignatureJson.Default.SignatureFile);
        _systems = (_file.Load()?.Systems ?? []).Where(system => system.Value is { Signatures.IsDefaultOrEmpty: false } && system.Value.Signatures.All(signature => signature is { Id: not null, Type: not null, Name: not null })).ToDictionary(system => new SystemId(system.Key), system => system.Value);
    }

    public event Action? Changed;

    /// <summary>Why the file could not be read or saved. Null if all is well.</summary>
    public string? Problem => _file.Problem;

    /// <summary>Every system with signatures.</summary>
    public IReadOnlyDictionary<SystemId, SystemSignatures> Systems => _systems;

    public SystemSignatures Of(SystemId system) => _systems.GetValueOrDefault(system) ?? SystemSignatures.Empty;

    public void Put(SystemId system, SystemSignatures signatures) => Put([new(system, signatures)]);

    /// <summary>Adds the signatures of several systems at once, for example from SMT.</summary>
    public void Put(IEnumerable<KeyValuePair<SystemId, SystemSignatures>> systems)
    {
        foreach (var (system, signatures) in systems)
        {
            if (signatures.Signatures.IsEmpty)
            {
                _systems.Remove(system);
            }
            else
            {
                _systems[system] = signatures;
            }
        }

        _file.Save(new(SignatureFile.CurrentVersion, _systems.ToDictionary(system => system.Key.Value, system => system.Value)));
        Changed?.Invoke();
    }
}

[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase, DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull, IgnoreReadOnlyProperties = true)]
[JsonSerializable(typeof(SignatureFile))]
internal sealed partial class SignatureJson : JsonSerializerContext;
