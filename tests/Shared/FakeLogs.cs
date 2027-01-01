using System.Globalization;
using System.Text;

namespace SMTx.Tests.Shared;

/// <summary>A made-up EVE log folder, written the way the client does it. All names in it are invented.</summary>
internal sealed class FakeLogs : IDisposable
{
    public const string Pilot = "Example Capsuleer", Other = "Second Example";
    public const long PilotId = 90000001, OtherId = 90000002;

    private readonly TimeProvider _time;

    public FakeLogs(TimeProvider time, bool exists = true, string? folder = null)
    {
        _time = time;
        Folder = folder ?? Path.Combine(Path.GetTempPath(), "smtx-tests", Guid.NewGuid().ToString("N"), "logs");
        if (exists)
        {
            Create();
        }
    }

    public string Folder { get; }

    public string Chat => Path.Combine(Folder, "Chatlogs");

    public string Game => Path.Combine(Folder, "Gamelogs");

    public void Create()
    {
        Directory.CreateDirectory(Chat);
        Directory.CreateDirectory(Game);
    }

    /// <summary>A client joins a channel. The file stays open, as in EVE.</summary>
    public FakeLog Join(string channel, string listener = Pilot, long id = PilotId, double hoursAgo = 0)
    {
        var started = _time.GetUtcNow().AddHours(-hoursAgo);
        string channelId = channel == "Local" ? "local" : "player_1234";
        var log = Add(Chat, $"{channel}_{Name(started)}_{id}.txt", Encoding.Unicode);
        log.Raw($"\r\n\r\n        ---------------------------------------------------------------\r\n\r\n          Channel ID:      {channelId}\r\n"
            + $"          Channel Name:    {channel}\r\n          Listener:        {listener}\r\n          Session started: {started:yyyy.MM.dd HH:mm:ss}\r\n"
            + "        ---------------------------------------------------------------\r\n\r\n\r\n");
        return log;
    }

    public FakeLog Play(string listener = Pilot, long id = PilotId, double hoursAgo = 0)
    {
        var started = _time.GetUtcNow().AddHours(-hoursAgo);
        var log = Add(Game, $"{Name(started)}_{id}.txt", new UTF8Encoding(false));
        log.Raw($"------------------------------------------------------------\r\n  Gamelog\r\n  Listener: {listener}\r\n  Session Started: {started:yyyy.MM.dd HH:mm:ss}\r\n"
            + "------------------------------------------------------------\r\n");
        return log;
    }

    public void Dispose()
    {
        string own = Path.GetDirectoryName(Folder)!;
        if (Directory.Exists(own))
        {
            Directory.Delete(own, recursive: true);
        }
    }

    /// <summary>
    /// The reader looks for files when the modification time of their folder has changed. The test clock runs ahead of the real one, so two files that are seconds
    /// apart for the reader can get the same time from the computer.
    /// </summary>
    private FakeLog Add(string folder, string name, Encoding encoding)
    {
        var before = Directory.GetLastWriteTimeUtc(folder);
        var log = new FakeLog(Path.Combine(folder, name), encoding, _time);
        if (Directory.GetLastWriteTimeUtc(folder) <= before)
        {
            Directory.SetLastWriteTimeUtc(folder, before.AddSeconds(2)); // some file systems only store times to the nearest two seconds
        }

        return log;
    }

    private static string Name(DateTimeOffset started) => started.ToString("yyyyMMdd_HHmmss", CultureInfo.InvariantCulture);
}

internal sealed class FakeLog : IDisposable
{
    private readonly FileStream _stream;
    private readonly Encoding _encoding;
    private readonly TimeProvider _time;

    public FakeLog(string path, Encoding encoding, TimeProvider time)
    {
        (Path, _encoding, _time) = (path, encoding, time);
        _stream = new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.ReadWrite | FileShare.Delete);
        _stream.Write(encoding.GetPreamble());
    }

    public string Path { get; }

    public void Say(string sender, string text) => Raw($"\uFEFF[ {_time.GetUtcNow():yyyy.MM.dd HH:mm:ss} ] {sender} > {text}\r\n");

    public void Arrive(string system) => Say("EVE System", $"Channel changed to Local : {system}");

    public void Event(string kind, string text) => Raw($"[ {_time.GetUtcNow():yyyy.MM.dd HH:mm:ss} ] ({kind}) {text}\r\n");

    public void Raw(string text)
    {
        _stream.Write(_encoding.GetBytes(text));
        _stream.Flush();
    }

    /// <summary>Makes reading fail until it is disposed. Only on Windows.</summary>
    public IDisposable Lock()
    {
        const long All = 1 << 20;
#pragma warning disable CA1416 // the tests that use it are skipped elsewhere
        _stream.Lock(0, All);
        return new Unlock(() => _stream.Unlock(0, All));
#pragma warning restore CA1416
    }

    private sealed class Unlock(Action undo) : IDisposable
    {
        public void Dispose() => undo();
    }

    public void Empty() => _stream.SetLength(0);

    public void Dispose() => _stream.Dispose();
}
