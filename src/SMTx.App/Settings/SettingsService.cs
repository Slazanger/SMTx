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

    /// <param name="folder">The folder that contains settings.json. Null keeps everything in memory.</param>
    public SettingsService(string? folder, TimeProvider time)
    {
        Folder = folder;
        _path = folder is null ? null : Path.Combine(folder, "settings.json");
        _current = _saved = Load();
        _timer = time.CreateTimer(_ => Save(), null, Timeout.InfiniteTimeSpan, Timeout.InfiniteTimeSpan);
    }

    /// <summary>Where the app keeps its files. Null if it does not keep any.</summary>
    public string? Folder { get; }

    /// <summary>Raised after a change, with the previous settings.</summary>
    public event Action<AppSettings>? Changed;

    /// <summary>Raised on any thread when something goes wrong that the player should know about.</summary>
    public event Action<string>? Failed;

    public AppSettings Current => _current;

    /// <summary>What went wrong while reading, to show once there is a window. Null if nothing went wrong.</summary>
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

    /// <summary>Changes what the maps show.</summary>
    public void ChangeLayers(Func<MapLayers, MapLayers> change) => Change(s => s with { Layers = change(s.Layers) });

    /// <summary>Writes the settings now, if they have changed.</summary>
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
                byte[] text = SettingsFile.Write(settings);
                SafeFile.Write(_path, file => file.Write(text));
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
            var settings = SettingsFile.Read(ReadPatiently(_path));
            return settings with { TextSize = Math.Clamp(settings.TextSize, AppSettings.SmallestText, AppSettings.LargestText) };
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
    /// Moves an unreadable file aside, because the next save would overwrite it. If that fails too, nothing is saved until
    /// the app is restarted.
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
