using System.Diagnostics;
using System.Globalization;
using System.Text;

namespace SMTx.App.Diagnostics;

public enum LogLevel
{
    Information,
    Warning,
    Error,
}

/// <param name="Times">How many times in a row it was logged.</param>
public sealed record LogEntry(DateTimeOffset Time, LogLevel Level, string Text, int Times = 1);

/// <summary>
/// A record of what the app did and what went wrong, for the player and for whoever helps them. Everything written with <see cref="Trace"/> ends up here, so
/// no other part of the app
/// has to know about it. It stays on this computer, in at most two files, and every line goes through <see cref="LogPrivacy"/>. Thread-safe.
/// </summary>
/// <param name="most">The maximum size of a file in bytes before the next one is started.</param>
public sealed class AppLog(TimeProvider time, LogPrivacy privacy, long most = 1024 * 1024) : TraceListener
{
    public const string FileName = "smtx.log", OldFileName = "smtx.old.log";

    internal const string EndMark = "SMTx ended.";

    private const int MostEntries = 1000, LongestText = 8000;

    private readonly Lock _lock = new();
    private readonly List<LogEntry> _entries = [];
    private readonly StringBuilder _line = new();
    private FileStream? _file;
    private bool _isFirst;
    private long _extra;
    private int _repeats;

    public override bool IsThreadSafe => true;

    public LogPrivacy Privacy => privacy;

    /// <summary>The folder with the log files. Null before <see cref="Open"/>.</summary>
    public string? Folder { get; private set; }

    /// <summary>Why nothing is being written to a file. Null if all is well.</summary>
    public string? Problem { get; private set; }

    /// <summary>A number that is different after every change, for code that checks from time to time.</summary>
    public long Changes { get; private set; }

    /// <summary>All entries since the app started, newest last.</summary>
    public IReadOnlyList<LogEntry> Entries
    {
        get
        {
            lock (_lock)
            {
                return [.. _entries];
            }
        }
    }

    /// <summary>Starts writing to a file, beginning with everything logged so far.</summary>
    /// <param name="folder">Created if it does not exist.</param>
    /// <param name="about">The app's version, and the system it runs on.</param>
    /// <param name="isFirst">False if another copy of the app is also using the folder. The files are then left where they are.</param>
    /// <param name="canTellEnd">False where the system ends apps without notifying them, as phones do. A missing end then means nothing.</param>
    public void Open(string folder, string about, bool isFirst = true, bool canTellEnd = true)
    {
        lock (_lock)
        {
            (Folder, _isFirst) = (folder, isFirst);
            var before = _entries.ToList();
            _entries.Clear();
            _repeats = 0;
            bool ended = true;
            try
            {
                Directory.CreateDirectory(folder);
                ended = !isFirst || !canTellEnd || HasEnded(Path.Combine(folder, FileName));
                _file = OpenFile();
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException)
            {
                Problem = privacy.Clean(error.Message);
            }

            Write(LogLevel.Information, isFirst ? $"Started: {about}" : $"Started beside another copy that does not answer: {about}");
            if (!ended)
            {
                Write(LogLevel.Warning, "The app did not end as usual the last time: it crashed, or was stopped from outside. The end of what it wrote then is just above this start in the file.");
            }

            foreach (var entry in before)
            {
                Add(entry);
            }
        }
    }

    /// <summary>Records that the app ended normally. Without this, the next start reports that something went wrong.</summary>
    public void End()
    {
        lock (_lock)
        {
            TellRepeats();
            if (_isFirst)
            {
                Write(LogLevel.Information, EndMark);
            }

            _file?.Dispose();
            _file = null;
        }
    }

    public void Write(LogLevel level, string text)
    {
        text = text.Trim();
        if (text.Length == 0)
        {
            return;
        }

        text = privacy.Clean(text);
        Add(new LogEntry(time.GetUtcNow(), level, text.Length > LongestText ? $"{text[..LongestText]}…" : text));
    }

    /// <summary>The end of the log files, including earlier sessions, or of the entries in memory if there are no files. Starts with a whole line.</summary>
    /// <param name="characters">The maximum length.</param>
    public string Tail(int characters)
    {
        lock (_lock)
        {
            string text;
            int wanted = characters + 1; // one extra, to tell whether something is cut off
            try
            {
                string folder = Problem is null && Folder is { } known ? known : throw new FileNotFoundException();
                text = ReadEnd(Path.Combine(folder, FileName), wanted);
                if (text.Length < wanted && File.Exists(Path.Combine(folder, OldFileName)))
                {
                    text = ReadEnd(Path.Combine(folder, OldFileName), wanted - text.Length) + text;
                }
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException)
            {
                text = string.Concat(_entries.Select(Format));
            }

            if (_repeats > 0)
            {
                text += Repeats();
            }

            if (text.Length <= characters)
            {
                return text;
            }

            text = text[^characters..];
            return text[(text.IndexOf('\n', StringComparison.Ordinal) + 1)..];
        }
    }

    public override void TraceEvent(TraceEventCache? eventCache, string source, TraceEventType eventType, int id, string? message) => Write(LevelOf(eventType), message ?? "");

    public override void TraceEvent(TraceEventCache? eventCache, string source, TraceEventType eventType, int id, string? format, params object?[]? args) =>
        Write(LevelOf(eventType), args is { Length: > 0 } && format is not null ? string.Format(CultureInfo.InvariantCulture, format, args) : format ?? "");

    public override void Write(string? message)
    {
        lock (_lock)
        {
            _line.Append(message);
        }
    }

    /// <summary>Called by Avalonia, which only logs when something is wrong. Binding messages are left out: the docking library causes some at every start, they
    /// mean nothing to players, and
    /// they can quote text from the screen. A debugger still shows them.</summary>
    public override void WriteLine(string? message)
    {
        string text;
        lock (_lock)
        {
            text = _line.Append(message).ToString();
            _line.Clear();
        }

        if (!text.StartsWith("[Binding]", StringComparison.Ordinal))
        {
            Write(LogLevel.Warning, text);
        }
    }

    protected override void Dispose(bool disposing)
    {
        lock (_lock)
        {
            _file?.Dispose();
            _file = null;
        }

        base.Dispose(disposing);
    }

    private static LogLevel LevelOf(TraceEventType type) => type switch
    {
        TraceEventType.Critical or TraceEventType.Error => LogLevel.Error,
        TraceEventType.Warning => LogLevel.Warning,
        _ => LogLevel.Information,
    };

    private static string Format(LogEntry entry)
    {
        string level = entry.Level switch { LogLevel.Error => "ERROR", LogLevel.Warning => "WARN ", _ => "INFO " };
        string text = entry.Text.ReplaceLineEndings("\n").Replace("\n", "\n    ", StringComparison.Ordinal);
        return string.Create(CultureInfo.InvariantCulture, $"{entry.Time.UtcDateTime:yyyy-MM-dd HH:mm:ss.fff}Z {level} {text}\n");
    }

    /// <summary>Whether the app has written a file before, and its last entry says that the app ended.</summary>
    private static bool HasEnded(string path) => !File.Exists(path) || ReadEnd(path, 1000).TrimEnd() is var end && (end.Length == 0 || end.EndsWith(EndMark, StringComparison.Ordinal));

    private static string ReadEnd(string path, int characters)
    {
        using var file = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);

        // Each char of a string takes at most three bytes. If this starts in the middle of a character, it is in a line that is cut off anyway.
        file.Seek(-Math.Min(file.Length, characters * 3L), SeekOrigin.End);
        using var reader = new StreamReader(file, Encoding.UTF8);
        string text = reader.ReadToEnd();
        return text.Length > characters ? text[^characters..] : text;
    }

    private FileStream OpenFile() => new(Path.Combine(Folder!, FileName), FileMode.OpenOrCreate, FileAccess.Write, FileShare.ReadWrite, bufferSize: 0);

    private void Add(LogEntry entry)
    {
        lock (_lock)
        {
            Changes++;
            if (_entries is [.., var last] && last.Level == entry.Level && last.Text == entry.Text)
            {
                // For example, a data source that is unavailable for hours. It must not push everything else out.
                _entries[^1] = last with { Times = last.Times + entry.Times };
                _repeats += entry.Times;
                return;
            }

            TellRepeats();
            _entries.Add(entry);
            if (_entries.Count > MostEntries)
            {
                _entries.RemoveRange(0, MostEntries / 10);
            }

            Save(Format(entry));
            if (entry.Times > 1)
            {
                _repeats = entry.Times - 1;
            }
        }
    }

    private void TellRepeats()
    {
        if (_repeats > 0)
        {
            Save(Repeats());
            _repeats = 0;
        }
    }

    private string Repeats() => string.Create(CultureInfo.InvariantCulture, $"    (and {_repeats} more times)\n");

    /// <summary>Saves immediately, because a crash may come next.</summary>
    private void Save(string text)
    {
        if (_file is null)
        {
            return;
        }

        try
        {
            if (_isFirst && _file.Length > most + _extra)
            {
                BeginNext();
            }

            // A copy of the app that could not start may have written here too.
            _file.Seek(0, SeekOrigin.End);
            _file.Write(Encoding.UTF8.GetBytes(text));
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            // For example, a full disk. This cannot be logged, so the panel reports it.
            Problem = privacy.Clean(error.Message);
            _file?.Dispose();
            _file = null;
        }
    }

    private void BeginNext()
    {
        _file!.Dispose();
        _file = null;
        try
        {
            File.Move(Path.Combine(Folder!, FileName), Path.Combine(Folder!, OldFileName), overwrite: true);
            _extra = 0;
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            _extra += most; // another program is reading it, so try again later
        }

        _file = OpenFile();
    }
}
