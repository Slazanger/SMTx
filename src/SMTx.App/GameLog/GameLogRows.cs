using System.Collections.Immutable;
using System.Collections.ObjectModel;
using System.Text.RegularExpressions;
using CommunityToolkit.Mvvm.ComponentModel;
using SMTx.App.Resources;
using SMTx.Core.Alerts;
using SMTx.Core.ClientLogs;

namespace SMTx.App.GameLog;

/// <summary>A part of a message that is styled separately.</summary>
/// <param name="IsValue">Whether this is the number that the message is about.</param>
public sealed record GameLogWord(string Text, bool IsValue);

/// <summary>The subject of a game log row: one event, or several with the same message.</summary>
public abstract class GameLogRow : ObservableObject
{
    /// <summary>The event itself, or the latest of several.</summary>
    public abstract GameLogItem Newest { get; }

    /// <summary>Whether this is one event of an expanded group.</summary>
    public abstract bool IsPart { get; }

    /// <summary>The number of events and when they happened. Null for a single event.</summary>
    public virtual string? Repeats => null;

    public virtual bool IsGroup => false;

    public virtual bool IsExpanded { get => false; set { } }

    /// <summary>The whole row as text, for screen readers and for anything that does not fit.</summary>
    public abstract string Summary { get; }
}

/// <summary>One event. Everything about it is worked out once, when it arrives.</summary>
public sealed partial class GameLogItem : GameLogRow
{
    private readonly bool _eveTime;
    private GameLogGroup? _group;

    /// <param name="id">Increases with every event, and stays the same when the item is recreated.</param>
    /// <param name="eveTime">Whether times are shown in EVE time.</param>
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

    /// <summary>EVE's original message, without its markup.</summary>
    public string Text => Line.Text;

    public string Time { get; }

    /// <summary>The time including the date.</summary>
    public string FullTime => _eveTime ? Strings.Format(Strings.EveTime, TimeText("G")) : TimeText("G");

    public GameLogCategory Category { get; }

    public string CategoryName { get; }

    /// <summary>Whether the character was decloaked or is under attack.</summary>
    public bool IsImportant { get; }

    /// <summary>The same text split into parts. Nothing in it is changed.</summary>
    public ImmutableArray<GameLogWord> Words { get; }

    /// <summary>EVE's own name for the kind of event.</summary>
    public string Kind => Strings.Format(Strings.LogKind, Line.Kind);

    /// <summary>The text with its numbers masked. Messages with the same pattern are similar.</summary>
    public string Pattern => field ??= Digits().Replace(Text, "#");

    /// <summary>Whether the event passes the filters.</summary>
    internal bool IsShown { get; set; }

    /// <summary>The group that the event belongs to. Null if it stands alone.</summary>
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

    /// <summary>Only the percentage in a price warning is certain to be the value that the message is about.</summary>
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

/// <summary>The same message from the same character, repeated within a short time. It remains the same object when more arrive, so that it stays open.</summary>
public sealed class GameLogGroup : GameLogRow
{
    private readonly List<GameLogItem> _items = [];
    private bool _isExpanded;

    internal GameLogGroup(GameLogItem first, GameLogItem second)
    {
        Add(first);
        Add(second);
    }

    /// <summary>Newest first.</summary>
    public IReadOnlyList<GameLogItem> Items => _items;

    public override GameLogItem Newest => _items[0];

    public override bool IsPart => false;

    public override bool IsGroup => true;

    public override string Repeats => $"{Strings.Format(Strings.LogRepeats, _items.Count)} · {_items[^1].Time} – {_items[0].Time}";

    public override string Summary => $"{Newest.Summary}\n{Repeats}";

    /// <summary>Only changed by <see cref="GameLogFeed"/>, because the rows below have to come and go with it.</summary>
    public override bool IsExpanded
    {
        get => _isExpanded;
        set => SetProperty(ref _isExpanded, value);
    }

    internal void Add(GameLogItem item)
    {
        _items.Insert(0, item);
        item.Group = this;
        NotifyChanged();
    }

    internal void Remove(GameLogItem item)
    {
        _items.Remove(item);
        item.Group = null;
        if (_items.Count > 0)
        {
            NotifyChanged();
        }
    }

    private void NotifyChanged()
    {
        OnPropertyChanged(nameof(Newest));
        OnPropertyChanged(nameof(Repeats));
        OnPropertyChanged(nameof(Summary));
    }
}

/// <summary>
/// The rows of the game log, newest first. Adding or removing an event only affects its own row: the others are neither regrouped nor redrawn. Every event is in exactly
/// one row, or in one group.
/// </summary>
public sealed class GameLogFeed
{
    private readonly Dictionary<(string Character, string Text), GameLogRow> _latest = [];

    /// <summary>The IDs of the events in groups that the player opened, so that a group is still open when a filter brings it back.</summary>
    private readonly HashSet<long> _open = [];

    private GameLogSettings _settings = new();

    /// <summary>Replaced with a new collection after <see cref="Reset"/>.</summary>
    public ObservableCollection<GameLogRow> Rows { get; private set; } = [];

    /// <summary>Starts again with the given events.</summary>
    /// <param name="events">Oldest first.</param>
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

    /// <summary>Adds a new event at the top, grouped with recent events that have the same message.</summary>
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

    /// <summary>Called when an event is no longer kept. It may not have a row.</summary>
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
