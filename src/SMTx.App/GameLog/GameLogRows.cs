using System.Collections.Immutable;
using System.Collections.ObjectModel;
using System.Text.RegularExpressions;
using CommunityToolkit.Mvvm.ComponentModel;
using SMTx.App.Resources;
using SMTx.Core.Alerts;
using SMTx.Core.ClientLogs;

namespace SMTx.App.GameLog;

/// <summary>Part of a message, to be shown in its own way.</summary>
/// <param name="IsValue">The number that the message is about.</param>
public sealed record GameLogWord(string Text, bool IsValue);

/// <summary>What a row of the game log is about: an event, or several that say the same.</summary>
public abstract class GameLogRow : ObservableObject
{
    /// <summary>The event, or the last of several.</summary>
    public abstract GameLogItem Newest { get; }

    /// <summary>It is one of several, which are open.</summary>
    public abstract bool IsPart { get; }

    /// <summary>How many there are and when they were. Null for a single event.</summary>
    public virtual string? Repeats => null;

    public virtual bool IsGroup => false;

    public virtual bool IsExpanded { get => false; set { } }

    /// <summary>All of it as a text, for what does not fit and for screen readers.</summary>
    public abstract string Summary { get; }
}

/// <summary>One event. Everything about it is worked out once, when it arrives.</summary>
public sealed partial class GameLogItem : GameLogRow
{
    private readonly bool _eveTime;
    private GameLogGroup? _group;

    /// <param name="id">Goes up with every event, and stays the same when the item is made again.</param>
    /// <param name="eveTime">Its times are EVE's.</param>
    public GameLogItem(long id, GameLine line, bool eveTime)
    {
        (Id, Line, _eveTime) = (id, line, eveTime);
        Time = TimeText("T");
        Category = GameLogLook.Of(line);
        CategoryName = GameLogLook.NameOf(Category);
        IsImportant = AlertEngine.TriggerOf(line) is not null;
        Words = WordsOf(line.Text, Category);
    }

    public long Id { get; }

    public GameLine Line { get; }

    public DateTimeOffset When => Line.Time;

    public string Character => Line.Listener;

    /// <summary>The message as EVE wrote it, without its markup.</summary>
    public string Text => Line.Text;

    public string Time { get; }

    /// <summary>With the date.</summary>
    public string FullTime => _eveTime ? Strings.Format(Strings.EveTime, TimeText("G")) : TimeText("G");

    public GameLogCategory Category { get; }

    public string CategoryName { get; }

    /// <summary>Decloaked or under attack.</summary>
    public bool IsImportant { get; }

    /// <summary>The same text in parts. Nothing of it is changed.</summary>
    public ImmutableArray<GameLogWord> Words { get; }

    /// <summary>What EVE calls the event itself.</summary>
    public string Kind => Strings.Format(Strings.LogKind, Line.Kind);

    /// <summary>The text whatever numbers are in it. Messages with the same one are similar.</summary>
    public string Pattern => field ??= Digits().Replace(Text, "#");

    /// <summary>The filters let it through.</summary>
    internal bool IsShown { get; set; }

    /// <summary>The events it is together with. Null if it stands alone.</summary>
    internal GameLogGroup? Group
    {
        get => _group;
        set
        {
            if (SetProperty(ref _group, value))
            {
                OnPropertyChanged(nameof(IsPart));
            }
        }
    }

    public override GameLogItem Newest => this;

    public override bool IsPart => _group is not null;

    public override string Summary => $"{Time} · {Character} · {CategoryName}\n{Text}";

    /// <summary>For pasting elsewhere.</summary>
    public string WithTime => $"{FullTime} · {Character} · {Text}";

    /// <summary>Only the percentage of a price warning is certain to be what the message is about.</summary>
    private static ImmutableArray<GameLogWord> WordsOf(string text, GameLogCategory category)
    {
        if (category != GameLogCategory.Market || Percentage().Match(text) is not { Success: true } match)
        {
            return [new(text, false)];
        }

        return [new(text[..match.Index], false), new(match.Value, true), new(text[(match.Index + match.Length)..], false)];
    }

    private string TimeText(string format) => (_eveTime ? When.ToUniversalTime() : When.ToLocalTime()).ToString(format, Strings.Culture);

    [GeneratedRegex(@"\d[\d.,]*\s?%")]
    private static partial Regex Percentage();

    [GeneratedRegex(@"\d+")]
    private static partial Regex Digits();
}

/// <summary>The same message of the same character, several times in a short while. It stays the same object when more come, so that it stays open.</summary>
public sealed class GameLogGroup : GameLogRow
{
    private readonly List<GameLogItem> _items = [];
    private bool _isExpanded;

    internal GameLogGroup(GameLogItem first, GameLogItem second)
    {
        Add(first);
        Add(second);
    }

    /// <summary>The newest first.</summary>
    public IReadOnlyList<GameLogItem> Items => _items;

    public override GameLogItem Newest => _items[0];

    public override bool IsPart => false;

    public override bool IsGroup => true;

    public override string Repeats => $"{Strings.Format(Strings.LogRepeats, _items.Count)} · {_items[^1].Time} – {_items[0].Time}";

    public override string Summary => $"{Newest.Summary}\n{Repeats}";

    /// <summary>Only <see cref="GameLogFeed"/> changes it, because the rows below have to come and go with it.</summary>
    public override bool IsExpanded
    {
        get => _isExpanded;
        set => SetProperty(ref _isExpanded, value);
    }

    internal void Add(GameLogItem item)
    {
        _items.Insert(0, item);
        item.Group = this;
        Tell();
    }

    internal void Remove(GameLogItem item)
    {
        _items.Remove(item);
        item.Group = null;
        if (_items.Count > 0)
        {
            Tell();
        }
    }

    private void Tell()
    {
        OnPropertyChanged(nameof(Newest));
        OnPropertyChanged(nameof(Repeats));
        OnPropertyChanged(nameof(Summary));
    }
}

/// <summary>
/// The rows of the game log, the newest first. An event that comes or goes only touches its own row: the others are neither grouped nor drawn again. Every event is in exactly
/// one row, or in one group.
/// </summary>
public sealed class GameLogFeed
{
    private readonly Dictionary<(string Character, string Text), GameLogRow> _latest = [];

    /// <summary>The events of groups that the player opened, by ID, so that a group is still open when a filter brings it back.</summary>
    private readonly HashSet<long> _open = [];

    private GameLogSettings _settings = new();

    /// <summary>Another collection after <see cref="Reset"/>.</summary>
    public ObservableCollection<GameLogRow> Rows { get; private set; } = [];

    /// <summary>Starts again with these events.</summary>
    /// <param name="events">The oldest first.</param>
    public void Reset(IEnumerable<GameLogItem> events, GameLogSettings settings)
    {
        foreach (var item in Rows.OfType<GameLogGroup>().SelectMany(group => group.Items))
        {
            item.Group = null;
        }

        _settings = settings;
        _latest.Clear();
        Rows = [];
        foreach (var item in events)
        {
            Add(item);
        }
    }

    /// <summary>Puts a new event at the top, together with those that say the same if they are recent.</summary>
    public void Add(GameLogItem item)
    {
        if (_settings.WindowOf(item.Category) is not { } window)
        {
            Rows.Insert(0, item);
            return;
        }

        var key = KeyOf(item);
        if (!_latest.TryGetValue(key, out var row) || (item.When - row.Newest.When).Duration() > window)
        {
            Rows.Insert(0, item);
            _latest[key] = item;
        }
        else if (row is GameLogGroup group)
        {
            MoveToTop(group);
            group.Add(item);
            if (group.IsExpanded)
            {
                _open.Add(item.Id);
                Rows.Insert(1, item);
            }
        }
        else
        {
            Rows.Remove(row);
            _latest[key] = group = new GameLogGroup(row.Newest, item);
            Rows.Insert(0, group);
            if (group.Items.Any(member => _open.Contains(member.Id)))
            {
                Toggle(group);
            }
        }
    }

    /// <summary>An event is no longer kept. It need not have a row.</summary>
    public void Remove(GameLogItem item)
    {
        _open.Remove(item.Id);
        var key = KeyOf(item);
        if (item.Group is not { } group)
        {
            if (Rows.Remove(item) && _latest.GetValueOrDefault(key) == item)
            {
                _latest.Remove(key);
            }

            return;
        }

        group.Remove(item);
        if (group.IsExpanded)
        {
            Rows.Remove(item);
        }

        if (group.Items is [var last])
        {
            int at = Rows.IndexOf(group);
            if (group.IsExpanded)
            {
                Rows.RemoveAt(at + 1);
            }

            last.Group = null;
            Rows[at] = last;
            if (_latest.GetValueOrDefault(key) == group)
            {
                _latest[key] = last;
            }
        }
    }

    /// <summary>Opens or closes a group.</summary>
    public void Toggle(GameLogGroup group)
    {
        int at = Rows.IndexOf(group);
        group.IsExpanded = !group.IsExpanded;
        foreach (var item in group.Items)
        {
            if (group.IsExpanded)
            {
                _open.Add(item.Id);
                Rows.Insert(++at, item);
            }
            else
            {
                _open.Remove(item.Id);
                Rows.RemoveAt(at + 1);
            }
        }
    }

    private void MoveToTop(GameLogGroup group)
    {
        int from = Rows.IndexOf(group);
        for (int i = 0; from > 0 && i <= (group.IsExpanded ? group.Items.Count : 0); i++)
        {
            Rows.Move(from + i, i);
        }
    }

    private static (string Character, string Text) KeyOf(GameLogItem item) => (item.Character, item.Text);
}
