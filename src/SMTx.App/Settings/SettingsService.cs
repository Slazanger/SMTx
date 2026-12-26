using System.Diagnostics;
using System.Text.Json;
using SMTx.App.Resources;

namespace SMTx.App.Settings;

/// <summary>Holds the player's choices and saves them shortly after a change. Use it on the UI thread.</summary>
public sealed class SettingsService : IDisposable
{
    private static readonly TimeSpan SaveDelay = TimeSpan.FromSeconds(1);

    private string? _path;
    private readonly ITimer _timer;
    private readonly Lock _saving = new();
    private AppSettings _current;
    private AppSettings _saved;

    /// <param name="folder">Where settings.json is. Null keeps everything in memory.</param>
    public SettingsService(string? folder, TimeProvider time)
    {
        Folder = folder;
        _path = folder is null ? null : Path.Combine(folder, "settings.json");
        _current = _saved = Load();
        _timer = time.CreateTimer(_ => Save(), null, Timeout.InfiniteTimeSpan, Timeout.InfiniteTimeSpan);
    }

    /// <summary>Where the app keeps its files. Null if it keeps nothing.</summary>
    public string? Folder { get; }

    /// <summary>Raised after a change, with the settings before it.</summary>
    public event Action<AppSettings>? Changed;

    /// <summary>Raised on any thread when something the player should know went wrong.</summary>
    public event Action<string>? Failed;

    public AppSettings Current => _current;

    /// <summary>What went wrong while reading, to show once there is a window. Null if nothing did.</summary>
    public string? LoadProblem { get; private set; }

    public void Change(Func<AppSettings, AppSettings> change)
    {
        var before = _current;
        var after = change(before);
        if (after != before)
        {
            _current = after;
            _timer.Change(SaveDelay, Timeout.InfiniteTimeSpan);
            Changed?.Invoke(before);
        }
    }

    /// <summary>Writes the settings now, if they changed. Goes through a second file, so that a crash never leaves half of one.</summary>
    public void Save()
    {
        lock (_saving)
        {
            var settings = _current;
            if (_path is null || settings == _saved)
            {
                return;
            }

            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(_path)!);
                string next = _path + ".new";
                File.WriteAllBytes(next, JsonSerializer.SerializeToUtf8Bytes(settings, SettingsJson.Default.AppSettings));
                File.Move(next, _path, overwrite: true);
                _saved = settings;
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException)
            {
                Trace.TraceWarning($"The settings cannot be saved: {error.Message}");
                Failed?.Invoke(Strings.Format(Strings.SettingsNotSaved, error.Message));
            }
        }
    }

    public void Dispose()
    {
        _timer.Dispose();
        Save();
    }

    private AppSettings Load()
    {
        if (_path is null || !File.Exists(_path))
        {
            return new AppSettings();
        }

        try
        {
            var settings = JsonSerializer.Deserialize(ReadPatiently(_path), SettingsJson.Default.AppSettings)
                ?? throw new JsonException("The file is empty.");
            if (settings.Version > AppSettings.CurrentVersion)
            {
                throw new JsonException($"Version {settings.Version} is from a newer SMTx.");
            }

            return settings.Converted() with { TextSize = Math.Clamp(settings.TextSize, AppSettings.SmallestText, AppSettings.LargestText) };
        }
        catch (Exception error) when (error is JsonException or IOException or UnauthorizedAccessException)
        {
            Trace.TraceWarning($"The settings cannot be read, so the app starts with new ones: {error.Message}");
            LoadProblem = Strings.Format(Strings.SettingsNotRead, error.Message, KeepUnreadable());
            return new AppSettings();
        }
    }

    /// <summary>A virus scanner or backup may hold the file for a moment.</summary>
    private static byte[] ReadPatiently(string path)
    {
        for (int attempt = 1; ; attempt++)
        {
            try
            {
                return File.ReadAllBytes(path);
            }
            catch (IOException) when (attempt < 10)
            {
                Thread.Sleep(50);
            }
        }
    }

    /// <summary>
    /// Puts a file that cannot be read aside, because the next save would overwrite it. If that fails too, nothing is saved until
    /// the app starts again.
    /// </summary>
    private string KeepUnreadable()
    {
        string kept = Path.ChangeExtension(_path!, ".unreadable.json");
        try
        {
            File.Copy(_path!, kept, overwrite: true);
            return kept;
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            string original = _path!;
            _path = null;
            return original;
        }
    }
}
