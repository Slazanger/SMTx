using System.Diagnostics;
using System.Text.Json;
using System.Text.Json.Serialization.Metadata;

namespace SMTx.App.Settings;

/// <summary>A file next to the settings, holding something the player would miss. A corrupt file is kept under another name, because the next change would overwrite it.
/// A file that another program holds for longer than a moment is left alone until the next start.</summary>
/// <param name="folder">Null saves nothing.</param>
internal sealed class SavedFile<T>(string? folder, string name, JsonTypeInfo<T> type)
    where T : class
{
    private const int Attempts = 5;
    private static readonly TimeSpan BetweenAttempts = TimeSpan.FromMilliseconds(100);

    private readonly string? _path = folder is null ? null : Path.Combine(folder, name);

    /// <summary>The file has contents that could not be read, so it must not be overwritten.</summary>
    private bool _isUnread;

    /// <summary>What went wrong the last time. Null if all is well.</summary>
    public string? Problem { get; private set; }

    /// <summary>Null if there is no file, or if it cannot be read.</summary>
    public T? Load()
    {
        if (_path is null || !File.Exists(_path))
        {
            return null;
        }

        for (int attempt = 1; ; attempt++)
        {
            try
            {
                using var file = File.OpenRead(_path);
                return JsonSerializer.Deserialize(file, type);
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException)
            {
                // For example a virus scanner, which will soon release the file.
                if (attempt < Attempts)
                {
                    Thread.Sleep(BetweenAttempts);
                    continue;
                }

                Trace.TraceWarning($"{name} is held by another program: {error.Message}");
                (_isUnread, Problem) = (true, Resources.Strings.Format(Resources.Strings.FileHeld, name, error.Message));
                return null;
            }
            catch (JsonException error)
            {
                Trace.TraceWarning($"{name} cannot be read: {error.Message}");
                Problem = Resources.Strings.Format(Resources.Strings.FileNotRead, name, error.Message);
                break;
            }
        }

        try
        {
            File.Move(_path, _path + ".broken", overwrite: true);
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            Trace.TraceWarning($"{name} stays where it is: {error.Message}");
            (_isUnread, Problem) = (true, Resources.Strings.Format(Resources.Strings.FileHeld, name, error.Message));
        }

        return null;
    }

    public void Save(T value)
    {
        if (_path is null || _isUnread)
        {
            return;
        }

        try
        {
            SafeFile.Write(_path, file => JsonSerializer.Serialize(file, value, type));
            Problem = null;
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            Trace.TraceWarning($"{name} cannot be saved: {error.Message}");
            Problem = Resources.Strings.Format(Resources.Strings.FileNotSaved, name, error.Message);
        }
    }
}
