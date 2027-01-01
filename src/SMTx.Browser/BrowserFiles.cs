using System.Diagnostics;
using System.Runtime.InteropServices.JavaScript;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace SMTx.Browser;

/// <summary>
/// Keeps the app's files after the page is closed. In a browser, .NET has a folder that exists only in memory. This class fills it from the browser's own database
/// at startup, and copies later changes back to the database. That way, the rest of the app can use files as it does everywhere else.
/// </summary>
#pragma warning disable CA1001 // Lives as long as the page.
internal sealed class BrowserFiles(string folder)
#pragma warning restore CA1001
{
    private static readonly TimeSpan Between = TimeSpan.FromSeconds(3);

    private readonly Dictionary<string, DateTime> _kept = [];
    private Timer? _timer;
    private bool _isBusy, _isWanted, _hasFailed;

    /// <summary>Call this before anything looks for a file.</summary>
    public async Task RestoreAsync()
    {
        Directory.CreateDirectory(folder);
        try
        {
            foreach (var (name, text) in JsonSerializer.Deserialize(await Page.LoadFilesAsync(), FilesJson.Default.DictionaryStringString) ?? [])
            {
                string path = Path.Combine(folder, name);
                Directory.CreateDirectory(Path.GetDirectoryName(path)!);
                await File.WriteAllTextAsync(path, text);
                _kept[name] = File.GetLastWriteTimeUtc(path);
            }
        }
        catch (Exception error) when (error is JSException or JsonException)
        {
            // In a private window, for example. The app works, but remembers nothing.
            Trace.TraceWarning($"The browser does not give back what it kept: {error.Message}");
        }

        _timer = new Timer(_ => Keep(), null, Between, Between);
    }

    /// <summary>Reloads the page as soon as everything is saved.</summary>
    public async void Restart()
    {
        Keep();
        while (_isBusy)
        {
            await Task.Delay(50);
        }

        Page.Reload();
    }

    /// <summary>Copies any changes to the database. A browser finishes this even when the page is about to close, if it was asked in time.</summary>
    public async void Keep()
    {
        if (_isBusy)
        {
            _isWanted = true;
            return;
        }

        _isBusy = true;
        try
        {
            var now = Directory.EnumerateFiles(folder, "*", SearchOption.AllDirectories).Where(path => !path.EndsWith(".new", StringComparison.Ordinal))
                .ToDictionary(path => Path.GetRelativePath(folder, path), File.GetLastWriteTimeUtc);
            foreach (var (name, time) in now.Where(file => _kept.GetValueOrDefault(file.Key) != file.Value))
            {
                // The app's log stays open for writing.
                using var file = new FileStream(Path.Combine(folder, name), FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
                using var reader = new StreamReader(file);
                await Page.SaveFileAsync(name, await reader.ReadToEndAsync());
                _kept[name] = time;
            }

            foreach (string gone in _kept.Keys.Except(now.Keys).ToList())
            {
                await Page.DeleteFileAsync(gone);
                _kept.Remove(gone);
            }

            _hasFailed = false;
        }
        catch (Exception error) when (error is JSException or IOException or UnauthorizedAccessException)
        {
            if (!_hasFailed)
            {
                Trace.TraceWarning($"The browser does not keep the files of the app: {error.Message}");
            }

            _hasFailed = true;
        }
        finally
        {
            _isBusy = false;
        }

        if (_isWanted)
        {
            _isWanted = false;
            Keep(); // a file may have changed after it was read
        }
    }
}

[JsonSerializable(typeof(Dictionary<string, string>))]
internal sealed partial class FilesJson : JsonSerializerContext;
