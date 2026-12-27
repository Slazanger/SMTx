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

/// <param name="Times">How often it was said in a row.</param>
public sealed record LogEntry(DateTimeOffset Time, LogLevel Level, string Text, int Times = 1);

/// <summary>
/// What the app did and what went wrong, for the player and for whoever helps them. Everything that is written with <see cref="Trace"/> ends up here, so no other part of the app
/// has to know it. It stays on this computer, in at most two files, and every line goes through <see cref="LogPrivacy"/>. Safe for several threads.
/// </summary>
/// <param name="most">How many bytes a file may have before the next one is begun.</param>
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

    /// <summary>Where the files are. Null before <see cref="Open"/>.</summary>
    public string? Folder { get; private set; }

    /// <summary>Why nothing is written to a file. Null if all is well.</summary>
    public string? Problem { get; private set; }

    /// <summary>Another number after every change, for those who look now and then.</summary>
    public long Changes { get; private set; }

    /// <summary>Since the start of the app, the newest last.</summary>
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

    /// <summary>Begins to write to a file, with what was said until now.</summary>
    /// <param name="folder">Made if it is not there.</param>
    /// <param name="about">Which version this is, and on what.</param>
    /// <param name="isFirst">False if another copy of the app uses the folder too. Then the files stay where they are.</param>
    /// <param name="canTellEnd">False where the system ends apps without telling them, as phones do. Then a missing end means nothing.</param>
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

    /// <summary>The app ends as it should. Without this, the next start says that something went wrong.</summary>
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

    /// <summary>The end of what is in the files, also from starts before this one, or in memory if there are none. Begins with a whole line.</summary>
    /// <param name="characters">At most this many.</param>
    public string Tail(int characters)
    {
        lock (_lock)
        {
            string text;
            int wanted = characters + 1; // one more tells whether something is cut off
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

    /// <summary>From Avalonia, which only speaks up when something is wrong. Not about bindings: the docking library causes some at every start, they mean nothing to players, and
    /// they can quote what is on the screen. A debugger still shows them.</summary>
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

    /// <summary>The app wrote a file before, and the last thing in it is that it ended.</summary>
    private static bool HasEnded(string path) => !File.Exists(path) || ReadEnd(path, 1000).TrimEnd() is var end && (end.Length == 0 || end.EndsWith(EndMark, StringComparison.Ordinal));

    private static string ReadEnd(string path, int characters)
    {
        using var file = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);

        // A character has at most three bytes for each char of a string. If this begins in the middle of one, it is in a line that is cut off anyway.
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
                // Such as a source that stays away for hours. It must not push everything else out.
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

    /// <summary>At once, because a crash can come next.</summary>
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

            // A copy that could not start may have written here too.
            _file.Seek(0, SeekOrigin.End);
            _file.Write(Encoding.UTF8.GetBytes(text));
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            // Such as a full disk. This cannot be logged, so the panel says it.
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
            _extra += most; // somebody is reading it, so try again later
        }

        _file = OpenFile();
    }
}
