using SMTx.Core.Characters;
using SMTx.Core.ClientLogs;
using SMTx.Core.Maps;

namespace SMTx.Eve.ClientLogs;

/// <summary>A chat channel that has a log file.</summary>
/// <param name="LastStarted">When a client last joined it.</param>
public sealed record LoggedChannel(string Name, DateTimeOffset LastStarted);

/// <summary>What one look at the logs brought.</summary>
/// <param name="Problem">Why something could not be read, in the operating system's words. Null if all is well.</param>
/// <param name="Following">How many files are followed.</param>
/// <param name="Active">The characters whose clients wrote something, even if it was not of interest, and when.</param>
public sealed record LogNews(IReadOnlyList<LogEntry> Entries, string? Problem, int Following, IReadOnlyList<LogActivity> Active);

/// <summary>A client was running at some time, because it wrote to a log then.</summary>
public sealed record LogActivity(string Listener, CharacterId? Id, DateTimeOffset Time);

/// <summary>
/// Follows the logs of every EVE client of one player. Not safe for several threads: <see cref="ClientLogService"/> calls it from one loop.
/// </summary>
public sealed class ClientLogReader : IDisposable
{
    /// <summary>EVE restarts every 24 hours, so no session lasts longer. Two hours more for clocks that are off.</summary>
    private static readonly TimeSpan LongestSession = TimeSpan.FromHours(26);

    private static readonly TimeSpan BetweenListings = TimeSpan.FromSeconds(1);

    /// <summary>Players have tens of thousands of old logs, so the folders are only listed when they changed, and now and then to be sure.</summary>
    private static readonly TimeSpan BetweenUnaskedListings = TimeSpan.FromSeconds(30);

    private readonly string _folder;
    private readonly SystemNames _names;
    private readonly TimeProvider _time;
    private readonly Dictionary<string, Followed> _files = [];
    private readonly HashSet<string> _uninteresting = [];
    private readonly List<string> _lines = [];
    private Func<string, bool> _wantsChannel;
    private DateTimeOffset _nextListing = DateTimeOffset.MinValue;
    private DateTimeOffset _listed = DateTimeOffset.MinValue;
    private (DateTime Chat, DateTime Game) _changed;
    private bool _existing = true, _listAgain = true;
    private string? _listingProblem;

    /// <param name="folder">EVE's "logs" folder, which holds "Chatlogs" and "Gamelogs".</param>
    /// <param name="wantsChannel">Which chat channels to read, by name. Local is always read, for the characters' locations.</param>
    public ClientLogReader(string folder, Func<string, bool> wantsChannel, SystemNames names, TimeProvider time) =>
        (_folder, _wantsChannel, _names, _time) = (folder, wantsChannel, names, time);

    /// <summary>Reads other channels from now on. What they already hold counts as old.</summary>
    public void Want(Func<string, bool> channel)
    {
        _wantsChannel = channel;
        _uninteresting.Clear();
        foreach (var (path, file) in _files.Where(pair => pair.Value.Header is { } header && !Wants(header, pair.Value.IsChat)).ToList())
        {
            file.Dispose();
            _files.Remove(path);
        }

        _existing = _listAgain = true;
        _nextListing = DateTimeOffset.MinValue;
    }

    public LogNews Poll()
    {
        var now = _time.GetUtcNow();
        if (now >= _nextListing || _nextListing - now > BetweenListings)
        {
            if (NeedsListing(now))
            {
                _listingProblem = FindFiles(now);
                _listed = now;
            }

            _nextListing = now + BetweenListings;
        }

        var entries = new List<LogEntry>();
        string? problem = _listingProblem;
        var active = new List<LogActivity>();
        foreach (var (path, file) in _files.ToList())
        {
            // One file that cannot be read must not stop the others.
            try
            {
                bool old = file.IsOld;
                if (Read(file, now, entries) && file.Header is { Listener.Length: > 0 } read)
                {
                    active.Add(new LogActivity(read.Listener, file.Character, old && file.LastWritten < now ? file.LastWritten : now));
                }
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException)
            {
                file.Close();
                if (!File.Exists(path))
                {
                    _files.Remove(path);
                }
                else
                {
                    problem ??= error.Message;
                }
            }

            if (file.Header is { } header && !Wants(header, file.IsChat))
            {
                file.Dispose();
                _files.Remove(path);
                _uninteresting.Add(path);
            }
        }

        return new LogNews(entries, problem, _files.Count, active);
    }

    /// <summary>The chat channels with logs, the ones used last first. For choosing intel channels.</summary>
    public static IReadOnlyList<LoggedChannel> Channels(string folder)
    {
        if (LogFolders.Resolve(folder, "Chatlogs") is not { } chat)
        {
            return [];
        }

        return
        [
            .. Directory.EnumerateFiles(chat, "*.txt").Select(path => LogFileName.Parse(Path.GetFileName(path))).OfType<LogFileName>()
                .Where(name => name.Channel.Length > 0)
                .GroupBy(name => name.Channel, StringComparer.OrdinalIgnoreCase)
                .Select(group => new LoggedChannel(group.Key, group.Max(name => name.Started)))
                .OrderByDescending(channel => channel.LastStarted).ThenBy(channel => channel.Name, StringComparer.OrdinalIgnoreCase),
        ];
    }

    public void Dispose()
    {
        foreach (var file in _files.Values)
        {
            file.Dispose();
        }

        _files.Clear();
    }

    private bool Wants(LogHeader header, bool chat) => header.Listener.Length > 0 && (!chat || header.IsLocal || _wantsChannel(header.Channel));

    private bool NeedsListing(DateTimeOffset now)
    {
        DateTime chat, game;
        try
        {
            (chat, game) = (Changed("Chatlogs"), Changed("Gamelogs"));
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            // The listing will say what is wrong.
            return true;
        }

        // Some file systems keep this time so roughly that a file can be added without changing it. So look once more after a change.
        bool changed = (chat, game) != _changed;
        bool needed = changed || _listAgain || _listingProblem is not null || (now - _listed).Duration() > BetweenUnaskedListings;
        (_changed, _listAgain) = ((chat, game), changed);
        return needed;

        DateTime Changed(string folder) => LogFolders.Resolve(_folder, folder) is { } path ? Directory.GetLastWriteTimeUtc(path) : default;
    }

    /// <summary>Takes up the newest file of each channel and character, and lets go of those from earlier sessions.</summary>
    private string? FindFiles(DateTimeOffset now)
    {
        var newest = new Dictionary<(string Channel, CharacterId? Character, bool Chat), (string Path, LogFileName Name)>();
        bool found = false;
        try
        {
            foreach (var (folder, chat) in new[] { ("Chatlogs", true), ("Gamelogs", false) })
            {
                if (LogFolders.Resolve(_folder, folder) is not { } path)
                {
                    continue;
                }

                found = true;
                foreach (string file in Directory.EnumerateFiles(path, "*.txt"))
                {
                    // An "old" character ID is missing for all, so their files cannot be told apart by it.
                    if (LogFileName.Parse(Path.GetFileName(file)) is not { } name || now - name.Started > LongestSession || chat != name.Channel.Length > 0)
                    {
                        continue;
                    }

                    var key = (name.Channel + (name.Character is null ? file : ""), name.Character, chat);
                    if (!newest.TryGetValue(key, out var other) || name.Started > other.Name.Started)
                    {
                        newest[key] = (file, name);
                    }
                }
            }
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            return error.Message;
        }

        if (!found)
        {
            // Until the folder is there, nothing in it counts as seen.
            return Directory.Exists(_folder) ? null : new DirectoryNotFoundException().Message;
        }

        var wanted = newest.ToDictionary(pair => pair.Value.Path, pair => (pair.Key.Chat, pair.Value.Name));
        foreach (string path in _files.Keys.Where(path => !wanted.ContainsKey(path)).ToList())
        {
            _files[path].Dispose();
            _files.Remove(path);
        }

        foreach (var (path, (chat, name)) in wanted)
        {
            if (!_files.ContainsKey(path) && !_uninteresting.Contains(path))
            {
                _files.Add(path, new Followed(path, chat, name.Character, name.Started, _existing));
            }
        }

        _existing = false;
        return null;
    }

    private bool Read(Followed file, DateTimeOffset now, List<LogEntry> entries)
    {
        _lines.Clear();
        bool grew = file.Tail.ReadNewLines(_lines);
        ArrivedLine? arrived = null;
        foreach (string line in _lines)
        {
            if (file.Skip > 0)
            {
                file.Skip--;
            }
            else if (file.Header is null)
            {
                file.ReadHeader(line);
                file.LastWritten = file.Started;
            }
            else if (file.IsChat)
            {
                ReadChat(line, file.Header);
            }
            else if (file.Header.Listener.Length > 0 && LogLines.Game(line) is { } game)
            {
                file.LastWritten = game.Time;
                entries.Add(new GameLine(file.Header.Listener, file.Character, When(game.Time), file.IsOld, game.Kind, game.Text, game.Incoming));
            }

            file.LinesRead++;
        }

        if (arrived is not null)
        {
            entries.Add(arrived);
        }

        // Everything after the first look is new.
        if (file.Header is not null)
        {
            file.IsOld = false;
        }

        return grew;

        void ReadChat(string line, LogHeader header)
        {
            if (LogLines.Chat(line) is not { } chat)
            {
                return;
            }

            file.LastWritten = chat.Time;
            if (header.IsLocal)
            {
                // Of old jumps only the last one matters.
                if (LogLines.Arrival(chat.Sender, chat.Text, _names) is { } place)
                {
                    arrived = new ArrivedLine(header.Listener, file.Character, When(chat.Time), file.IsOld, place.System, place.Name);
                }
            }

            if (!LogLines.IsClient(chat.Sender) && _wantsChannel(header.Channel))
            {
                entries.Add(new ChatLine(header.Listener, file.Character, When(chat.Time), file.IsOld, header.Channel, chat.Sender, chat.Text, chat.Time));
            }
        }

        DateTimeOffset When(DateTimeOffset written) => file.IsOld && written < now ? written : now;
    }

    private sealed class Followed(string path, bool chat, CharacterId? character, DateTimeOffset started, bool old) : IDisposable
    {
        private readonly List<string> _head = [];
        private LogTail? _tail;

        public bool IsChat => chat;

        public CharacterId? Character => character;

        public DateTimeOffset Started { get; } = started;

        /// <summary>The time in the last line.</summary>
        public DateTimeOffset LastWritten { get; set; } = started;

        public LogHeader? Header { get; private set; }

        /// <summary>The file was there before we looked, and this is the first look into it.</summary>
        public bool IsOld { get; set; } = old;

        /// <summary>Lines that were read before the file had to be opened again.</summary>
        public int Skip { get; set; }

        public int LinesRead { get; set; }

        public LogTail Tail => _tail ??= new LogTail(path);

        public void ReadHeader(string line)
        {
            _head.Add(line);
            if (_head.Count(LogLines.IsDashes) >= 2)
            {
                Header = LogHeader.Read(_head, chat) ?? new LogHeader("", "", false);
            }
        }

        /// <summary>After an error. The next look opens the file again and goes on after the last line that was read.</summary>
        public void Close()
        {
            _tail?.Dispose();
            _tail = null;

            // It can fail again before all of those were skipped.
            (Skip, LinesRead) = (Skip + LinesRead, 0);
        }

        public void Dispose() => _tail?.Dispose();
    }
}
