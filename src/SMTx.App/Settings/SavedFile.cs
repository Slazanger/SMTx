using System.Diagnostics;
using System.Text.Json;
using System.Text.Json.Serialization.Metadata;

namespace SMTx.App.Settings;

/// <summary>A file next to the settings with something that the player would miss. A broken one is kept under another name, because the next change would write over it.</summary>
/// <param name="folder">Null keeps nothing.</param>
internal sealed class SavedFile<T>(string? folder, string name, JsonTypeInfo<T> type)
    where T : class
{
    private readonly string? _path = folder is null ? null : Path.Combine(folder, name);

    /// <summary>What went wrong the last time. Null if all is well.</summary>
    public string? Problem { get; private set; }

    /// <summary>Null if there is none, or none that can be read.</summary>
    public T? Load()
    {
        if (_path is null || !File.Exists(_path))
        {
            return null;
        }

        try
        {
            using var file = File.OpenRead(_path);
            return JsonSerializer.Deserialize(file, type);
        }
        catch (Exception error) when (error is JsonException or IOException or UnauthorizedAccessException)
        {
            Trace.TraceWarning($"{name} cannot be read: {error.Message}");
            Problem = Resources.Strings.Format(Resources.Strings.FileNotRead, name, error.Message);
        }

        try
        {
            File.Move(_path, _path + ".broken", overwrite: true);
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            Trace.TraceWarning($"{name} stays where it is: {error.Message}");
        }

        return null;
    }

    public void Save(T value)
    {
        if (_path is null)
        {
            return;
        }

        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(_path)!);
            string next = _path + ".new";
            using (var file = File.Create(next))
            {
                JsonSerializer.Serialize(file, value, type);
            }

            File.Move(next, _path, overwrite: true);
            Problem = null;
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            Trace.TraceWarning($"{name} cannot be saved: {error.Message}");
            Problem = Resources.Strings.Format(Resources.Strings.FileNotSaved, name, error.Message);
        }
    }
}
