using System.Collections.Immutable;
using SMTx.App.Settings;
using SMTx.Core.Characters;
using SMTx.Core.ClientLogs;
using SMTx.Core.Intel;
using SMTx.Core.Maps;
using SMTx.Core.Ships;
using SMTx.Core.Sources;
using SMTx.Eve.ClientLogs;
using SMTx.Map;

namespace SMTx.App.Live;

/// <summary>
/// Everything that comes from the player's EVE clients while the app runs: intel, characters and game events. It outlives the shell. Use it on
/// the UI thread; the logs are read on other threads.
/// </summary>
public sealed class LiveData : IDisposable
{
    private static readonly TimeSpan Second = TimeSpan.FromSeconds(1);
    private const int SecondsBetweenSearches = 10, MaxGameLines = 200;

    private readonly ClientLogService _logs;
    private readonly SettingsService _settings;
    private readonly Platform _platform;
    private readonly TimeProvider _time;
    private readonly Action<Action> _onUiThread;
    private readonly JumpMap _jumps;
    private readonly IntelLog _intel;
    private readonly CharacterTracker _characters = new();
    private readonly HashSet<string> _warnings = [];
    private readonly Dictionary<SystemId, Dictionary<SystemId, int>> _distances = [];
    private readonly ITimer _timer;
    private IntelFilters _filters;
    private DateTimeOffset? _moment;
    private int _untilSearch;
    private bool _searching, _disposed;

    /// <param name="onUiThread">Queues an action to run soon on the UI thread.</param>
    public LiveData(MapData map, ShipData ships, SettingsService settings, Platform platform, TimeProvider time, Action<Action> onUiThread)
    {
        (_settings, _platform, _time, _onUiThread) = (settings, platform, time, onUiThread);
        var names = new SystemNames(map);
        _jumps = new JumpMap(map);
        _intel = new IntelLog(new IntelParser(names, new ShipNames(ships)));
        _filters = Logs.ToFilters();
        _logs = new ClientLogService(names, time);
        _logs.Arrived += news => _onUiThread(() => Take(news));
        _logs.StatusChanged += status => _onUiThread(() => ShowStatus(status));
        settings.Changed += OnSettingsChanged;
        _timer = time.CreateTimer(_ => _onUiThread(Tick), null, Second, Second);
        Follow(Logs.Folder);
    }

    /// <summary>Raised when a report comes in or a message is added to one. Not raised for messages from before the app started.</summary>
    public event Action<IntelReport>? Reported;

    /// <summary>Raised for each new line in a game log.</summary>
    public event Action<GameLine>? GameEvent;

    /// <summary>Raised when a character moves or a different one becomes active.</summary>
    public event Action? CharactersChanged;

    /// <summary>Raised when the list of game events changes.</summary>
    public event Action? GameLinesChanged;

    /// <summary>Raised for every message in an intel channel, even if it was filtered out.</summary>
    public event Action? Heard;

    public event Action? IntelChanged;

    public event Action? MarksChanged;

    public event Action? StatusChanged;

    /// <summary>Raised every second.</summary>
    public event Action? Ticked;

    public IntelState Intel => _intel.State;

    public ImmutableArray<Character> Characters => _characters.All;

    /// <summary>Recent lines from the game logs, newest last.</summary>
    public ImmutableArray<GameLine> GameLines { get; private set; } = [];

    /// <summary>The last message in an intel channel, so that the player can check that messages arrive.</summary>
    public ChatLine? LastHeard { get; private set; }

    /// <summary>The character that maps follow: the pinned one, or else the one whose client was used last or that the player picked.</summary>
    public string? Active { get; private set; }

    public Character? ActiveCharacter => _characters.Find(Active);

    /// <summary>The character that the player wants to keep active. They may not have been seen yet.</summary>
    public string? Pinned => Look.Pinned;

    public LiveMarks Marks { get; private set; } = LiveMarks.None;

    /// <summary>Whether the logs currently show where a character is. Safe to call from any thread.</summary>
    public bool HasLogsOf(CharacterId id) =>
        Status.State == SourceState.Live && _characters.All.Any(character => character.Id == id && Now - character.LastSeen < CharacterTracker.Quiet);

    /// <summary>The state of the logs as a data source.</summary>
    public SourceStatus Status { get; private set; } = new(SourceState.Off);

    /// <summary>The folder that the logs are read from. Null if none was chosen or found.</summary>
    public string? Folder { get; private set; }

    public DateTimeOffset Now => _time.GetUtcNow();

    private LogSettings Logs => _settings.Current.Logs;

    private LiveMapSettings Look => _settings.Current.Live;

    public CharacterSettings SettingsOf(string character) => _settings.Current.Characters?.GetValueOrDefault(character) ?? new();

    public bool HasWarning(string character) => _warnings.Contains(character);

    /// <summary>The online character nearest to a system, and the distance in jumps. Null if there is none, or no route.</summary>
    public (Character Character, int Jumps)? NearestTo(SystemId system)
    {
        (Character, int Jumps)? best = null;
        foreach (var character in _characters.All)
        {
            if (character is { IsOnline: true, System: { } place } && DistancesFrom(place).TryGetValue(system, out int jumps) && !(best?.Jumps <= jumps))
            {
                best = (character, jumps);
            }
        }

        return best;
    }

    /// <summary>The number of gate jumps between two systems. Null if there is no route.</summary>
    public int? JumpsBetween(SystemId? from, SystemId to) => from is { } place && DistancesFrom(place).TryGetValue(to, out int jumps) ? jumps : null;

    /// <summary>Makes the character that the player picked active. If another one is pinned, the pin moves to this one.</summary>
    public void Activate(string character)
    {
        if (Pinned is not null && Pinned != character)
        {
            Pin(character);
        }
        else if (Active != character)
        {
            Active = character;
            NotifyCharactersChanged();
        }
    }

    /// <summary>Keeps a character active. Null lets the active character change again.</summary>
    public void Pin(string? character) => _settings.Change(s => s with { Live = s.Live with { Pinned = character } });

    /// <summary>Called when the player signs a character in or out.</summary>
    public void SignedIn(string name, CharacterId id, bool isSignedIn) => Update(() => _characters.SignedIn(name, id, isSignedIn));

    /// <summary>Called when ESI reports a character's location.</summary>
    public void Located(CharacterId id, SystemId? system, string? place, DateTimeOffset time) => Update(() =>
    {
        if (_characters.Located(id, system, place, time) && _characters.All.FirstOrDefault(character => character.Id == id) is { } moved)
        {
            _warnings.Remove(moved.Name);
        }
    });

    /// <summary>Called when ESI reports whether a character is online.</summary>
    public void Present(CharacterId id, bool isOnline, DateTimeOffset time) => Update(() => _characters.Present(id, isOnline, time));

    /// <summary>Marks a character on the map until they move or the player clears the warning.</summary>
    public void Warn(string character)
    {
        if (_warnings.Add(character))
        {
            NotifyCharactersChanged();
        }
    }

    public void ClearWarning(string character)
    {
        if (_warnings.Remove(character))
        {
            NotifyCharactersChanged();
        }
    }

    public void ClearGameLines()
    {
        GameLines = [];
        GameLinesChanged?.Invoke();
    }

    /// <summary>The chat channels that have logs, most recently used first.</summary>
    public Task<IReadOnlyList<LoggedChannel>> ChannelsAsync(CancellationToken cancel) =>
        Folder is { } folder ? Task.Run(() => ClientLogReader.Channels(folder), cancel) : Task.FromResult<IReadOnlyList<LoggedChannel>>([]);

    /// <summary>Finds old logs that can be deleted. Deletes nothing itself.</summary>
    public Task<OldLogs?> FindOldLogsAsync(int days, CancellationToken cancel) =>
        Folder is { } folder ? Task.Run<OldLogs?>(() => OldLogs.Find(folder, TimeSpan.FromDays(days), Now), cancel) : Task.FromResult<OldLogs?>(null);

    /// <summary>Shows the reports as they were at an earlier moment. Null for now. Characters stay where they are, because their past locations are not kept.</summary>
    public void LookAt(DateTimeOffset? moment)
    {
        if (_moment != moment)
        {
            _moment = moment;
            MakeMarks();
        }
    }

    /// <summary>Forgets every report.</summary>
    public void ClearIntel()
    {
        _intel.Clear();
        IntelChanged?.Invoke();
        MakeMarks();
    }

    public void Dispose()
    {
        _disposed = true;
        _timer.Dispose();
        _settings.Changed -= OnSettingsChanged;
        _logs.Dispose();
    }

    private void Follow(string? folder)
    {
        Folder = folder;
        var filters = _filters;
        _logs.Follow(folder, filters.WantsChannel);
        _untilSearch = 0;
        StatusChanged?.Invoke();
        SearchIfNeeded();
    }

    private void SearchIfNeeded()
    {
        if (Folder is not null || _platform.FindLogFolders is not { } find || _searching || --_untilSearch > 0)
        {
            return;
        }

        _searching = true;
        _untilSearch = SecondsBetweenSearches;
        Search();

        async void Search()
        {
            var found = await Task.Run(find);
            _onUiThread(() =>
            {
                _searching = false;
                if (!_disposed && Folder is null && found.Count > 0)
                {
                    Follow(found[0]);
                }
            });
        }
    }

    private void ShowStatus(SourceStatus status)
    {
        if (!_disposed)
        {
            Status = status;
            StatusChanged?.Invoke();
        }
    }

    private void Take(LogNews news)
    {
        if (_disposed)
        {
            return;
        }

        var before = (_characters.All, _intel.State);
        foreach (var active in news.Active)
        {
            _characters.Seen(active.Listener, active.Id, active.Time);
        }

        // Locations first: they decide which system an abbreviated name refers to.
        foreach (var line in news.Entries.OfType<ArrivedLine>())
        {
            if (_characters.Arrived(line) && !line.IsOld)
            {
                _warnings.Remove(line.Listener);
            }
        }

        if (_characters.All != before.All)
        {
            RefreshCharacters();
            NotifyCharactersChanged();
        }

        if (news.Entries.OfType<ChatLine>().Where(chat => _filters.WantsChannel(chat.Channel)).MaxBy(chat => chat.Time) is { } heard && !(heard.Time < LastHeard?.Time))
        {
            LastHeard = heard;
            Heard?.Invoke();
        }

        var reports = new List<IntelReport>();
        foreach (var line in news.Entries.OrderBy(line => line.Time))
        {
            if (line is ChatLine chat && Now - chat.Time < IntelLog.RetentionPeriod && _filters.WantsChannel(chat.Channel)
                && _intel.Add(chat, _filters, _characters.All.IsEmpty ? null : Nearest) is { IsOld: false } report)
            {
                reports.Add(report);
            }
        }

        if (_intel.State != before.State)
        {
            IntelChanged?.Invoke();
            MakeMarks();
        }

        foreach (var report in reports)
        {
            Reported?.Invoke(report);
        }

        var events = news.Entries.OfType<GameLine>().OrderBy(line => line.Time).ToList();
        if (events.Count > 0)
        {
            GameLines = [.. GameLines.Concat(events).TakeLast(MaxGameLines)];
            GameLinesChanged?.Invoke();
        }

        foreach (var line in events)
        {
            GameEvent?.Invoke(line);
        }
    }

    private void Tick()
    {
        if (_disposed)
        {
            return;
        }

        SearchIfNeeded();
        Ticked?.Invoke();
        var before = (_characters.All, Active);
        RefreshCharacters();
        if ((_characters.All, Active) != before)
        {
            NotifyCharactersChanged();
        }

        if (_intel.Forget(Now))
        {
            IntelChanged?.Invoke();
        }

        MakeMarks();
    }

    private void Update(Action change)
    {
        if (_disposed)
        {
            return;
        }

        var before = (_characters.All, Active);
        change();
        RefreshCharacters();
        if ((_characters.All, Active) != before)
        {
            NotifyCharactersChanged();
        }
    }

    private void RefreshCharacters()
    {
        var windows = _platform.EveWindows?.Look();
        _characters.Refresh(Now, windows?.Characters);
        if (_characters.Find(Pinned) is { } pinned)
        {
            Active = pinned.Name;
        }
        else if (Look.FollowWindow && windows?.Focused is { } focused && _characters.Find(focused) is not null)
        {
            Active = focused;
        }

        // There must be an active character, so that maps and distances work without the player choosing one.
        if (_characters.Find(Active) is null)
        {
            Active = _characters.All.Where(character => character.IsOnline).MaxBy(character => character.LastSeen)?.Name;
        }
    }

    private void NotifyCharactersChanged()
    {
        CharactersChanged?.Invoke();
        MakeMarks();
    }

    private void OnSettingsChanged(AppSettings before)
    {
        var (was, now) = (before.Logs, Logs);
        if (was != now)
        {
            _filters = now.ToFilters();
            if (was.Folder != now.Folder)
            {
                _characters.Clear();
                _intel.Clear();
                (GameLines, LastHeard) = ([], null);
                IntelChanged?.Invoke();
                GameLinesChanged?.Invoke();
                Heard?.Invoke();
                NotifyCharactersChanged();
                Follow(now.Folder);
            }
            else if (was.Channels != now.Channels)
            {
                _logs.Want(_filters.WantsChannel);
            }
        }

        if (before.Live.Pinned != Pinned)
        {
            Update(() => { });
        }

        MakeMarks();
    }

    private SystemId? Nearest(IReadOnlySet<SystemId> systems)
    {
        SystemId? best = null;
        int distance = int.MaxValue;
        foreach (var system in systems)
        {
            if (NearestTo(system) is { } near && near.Jumps < distance)
            {
                (best, distance) = (system, near.Jumps);
            }
        }

        return best;
    }

    private Dictionary<SystemId, int> DistancesFrom(SystemId place)
    {
        if (!_distances.TryGetValue(place, out var distances))
        {
            // A character passes through many systems in a day. Older ones are unlikely to be needed again soon.
            if (_distances.Count > 50)
            {
                _distances.Clear();
            }

            _distances.Add(place, distances = _jumps.Within(place, int.MaxValue));
        }

        return distances;
    }

    /// <summary>Rebuilds the map's marks, but keeps every part that has not changed, so that it is not redrawn.</summary>
    private void MakeMarks()
    {
        var (ages, now, layers) = (Look.ToAges(), _moment ?? Now, _settings.Current.Layers);
        ImmutableArray<HostileMark> hostiles =
        [
            .. (_moment is { } past ? Intel.At(past) : Intel).Systems.Select(intel => (Intel: intel, Age: ages.Of(now - intel.Time))).Where(system => system.Age is not null)
                .Select(system => new HostileMark(system.Intel.System, system.Age!.Value, system.Intel.Hostiles, system.Intel.IsClear, system.Intel.IsGuess)),
        ];
        ImmutableArray<CharacterMark> characters =
        [
            .. _characters.All.Where(character => character.System is not null && (character.IsOnline || layers.OfflineCharacters))
                .Select(character => new CharacterMark(
                    character.System!.Value, layers.CharacterNames ? character.Name : "", character.IsOnline, character.Name == Active, _warnings.Contains(character.Name))),
        ];
        var danger = new SortedSet<SystemId>(Comparer<SystemId>.Create((a, b) => a.Value.CompareTo(b.Value)));
        foreach (var character in _characters.All)
        {
            if (character is { IsOnline: true, System: { } place } && SettingsOf(character.Name) is { DangerZone: true } settings)
            {
                danger.UnionWith(DistancesFrom(place).Where(system => system.Value <= settings.DangerJumps).Select(system => system.Key));
            }
        }

        var marks = new LiveMarks(
            Marks.Hostiles.SequenceEqual(hostiles) ? Marks.Hostiles : hostiles,
            Marks.Characters.SequenceEqual(characters) ? Marks.Characters : characters,
            Marks.Danger.SequenceEqual(danger) ? Marks.Danger : [.. danger]);
        if (marks != Marks)
        {
            Marks = marks;
            MarksChanged?.Invoke();
        }
    }
}
