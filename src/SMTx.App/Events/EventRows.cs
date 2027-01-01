using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SMTx.App.Live;
using SMTx.App.Maps;
using SMTx.App.Resources;
using SMTx.App.World;

namespace SMTx.App.Events;

/// <summary>Shows events as rows in one of three ways, and keeps track of the selected row. The panel decides which events there are.</summary>
/// <param name="actions">The actions available for the selected row's system.</param>
/// <param name="save">Saves the mode chosen by the player.</param>
public sealed partial class EventRows(LiveData live, MapWorkspace maps, Navigation navigation, SystemActions actions, EventMode mode, Action<EventMode>? save = null) : ObservableObject
{
    private readonly Dictionary<int, EventGroup> _groups = [];
    private IReadOnlyList<EventItem> _items = [];
    private EventMode _mode = mode;
    private IEventRow? _selected;
    private bool _nearestFirst, _changing;

    public SystemActions Actions { get; } = actions;

    /// <summary>
    /// The contents of the list: the events, or in grouped mode the systems with the events of those that are expanded. Only the differences are applied, so that the list
    /// keeps its place and only draws new rows. Replaced with a new collection when everything moves.
    /// </summary>
    [ObservableProperty]
    public partial ObservableCollection<IEventRow> Rows { get; private set; } = [];

    /// <summary>Selecting a row selects its system on the map, without moving the map.</summary>
    public IEventRow? SelectedRow
    {
        get => _selected;
        set
        {
            // The list briefly loses its selection when the row is replaced or moved.
            if (!_changing && _selected != value)
            {
                _selected = value;
                OnPropertyChanged();
                SelectOnMap();
            }
        }
    }

    public EventMode Mode
    {
        get => _mode;
        set
        {
            if (value != Mode)
            {
                _mode = value;
                save?.Invoke(value);
                OnPropertyChanged();
                OnPropertyChanged(nameof(IsCompact));
                OnPropertyChanged(nameof(IsFeed));
                OnPropertyChanged(nameof(IsGrouped));
                MakeRows(anew: true);
            }
        }
    }

    // For the three buttons. A button being released is ignored: only the one being pressed counts.
    public bool IsCompact
    {
        get => Mode == EventMode.Compact;
        set => Mode = value ? EventMode.Compact : Mode;
    }

    public bool IsFeed
    {
        get => Mode == EventMode.Feed;
        set => Mode = value ? EventMode.Feed : Mode;
    }

    public bool IsGrouped
    {
        get => Mode == EventMode.Grouped;
        set => Mode = value ? EventMode.Grouped : Mode;
    }

    /// <param name="items">In display order.</param>
    /// <param name="nearestFirst">Sorts groups by distance instead of by their newest event.</param>
    /// <param name="anew">The order has changed, so there is no scroll position to keep.</param>
    public void Show(IReadOnlyList<EventItem> items, bool nearestFirst = false, bool anew = false)
    {
        (_items, _nearestFirst) = (items, nearestFirst);
        MakeRows(anew);
    }

    /// <summary>Selects the selected row's system on the map, even if another one has been selected there since.</summary>
    public void SelectOnMap()
    {
        if (_selected?.System is { } system)
        {
            navigation.Select(system);
        }
    }

    /// <summary>Opens or closes a group.</summary>
    public void Toggle(EventGroup group)
    {
        group.IsExpanded = !group.IsExpanded;
        MakeRows(anew: false);
    }

    private void MakeRows(bool anew)
    {
        var wanted = Mode == EventMode.Grouped ? [.. GroupRows()] : new List<IEventRow>(_items);
        var selected = _selected;
        _changing = true;
        try
        {
            if (anew || Rows.Count == 0)
            {
                Rows = new(wanted);
            }
            else
            {
                Update(Rows, wanted);
            }
        }
        finally
        {
            _changing = false;
        }

        // A report that somebody has added to is a new row, but it is still the one the player selected.
        _selected = selected is EventItem item ? wanted.FirstOrDefault(row => row is EventItem other && other.Id == item.Id) : selected is not null && wanted.Contains(selected) ? selected : null;
        OnPropertyChanged(nameof(SelectedRow));
    }

    /// <summary>Changes one list into another in as few steps as possible when most of it stays the same.</summary>
    private static void Update(ObservableCollection<IEventRow> rows, List<IEventRow> wanted)
    {
        var keys = wanted.Select(KeyOf).ToHashSet();
        for (int i = rows.Count - 1; i >= 0; i--)
        {
            if (!keys.Contains(KeyOf(rows[i])))
            {
                rows.RemoveAt(i);
            }
        }

        var there = rows.Select(KeyOf).ToHashSet();
        for (int i = 0; i < wanted.Count; i++)
        {
            object key = KeyOf(wanted[i]);
            if (!there.Contains(key))
            {
                rows.Insert(i, wanted[i]);
                continue;
            }

            int from = i;
            while (!KeyOf(rows[from]).Equals(key))
            {
                from++;
            }

            if (from != i)
            {
                rows.Move(from, i);
            }

            if (!ReferenceEquals(rows[i], wanted[i]))
            {
                rows[i] = wanted[i];
            }
        }

        static object KeyOf(IEventRow row) => row is EventItem item ? item.Id : row;
    }

    private IEnumerable<IEventRow> GroupRows()
    {
        var groups = new List<(EventGroup Group, int Jumps, DateTimeOffset Last, List<EventItem> Items)>();
        foreach (var events in _items.GroupBy(item => item.System))
        {
            // A group that comes back is open if it was open before.
            int key = events.Key?.Value ?? 0;
            if (!_groups.TryGetValue(key, out var group))
            {
                _groups[key] = group = events.Key is { } system ? new(system, maps.Name(system), new RelayCommand(() => navigation.ShowSystem(system))) : new(null, Strings.IntelNoSystem, new RelayCommand(() => { }, () => false));
            }

            var near = events.Key is { } place ? live.NearestTo(place) : null;
            var items = events.OrderByDescending(item => item.When).ToList();
            group.Count = items.Count;
            group.Time = items[0].Time;
            group.Jumps = near is null ? null : Strings.Format(Strings.JumpsShort, near.Value.Jumps);
            group.Kinds = [.. items.GroupBy(item => item.Kind).OrderBy(kind => kind.Key).Select(kind => new KindCount(kind.Key, $"{EventLook.NameOf(kind.Key)} × {kind.Count()}"))];
            group.Summary = string.Join('\n',
            [
                string.Join(" · ", new[] { group.Name, Strings.Format(Strings.EventCount, items.Count), group.Time, near is null ? null : Strings.Format(Strings.JumpsFrom, near.Value.Jumps, near.Value.Character.Name) }.OfType<string>()),
                .. group.Kinds.Select(kind => kind.Name),
            ]);
            groups.Add((group, near?.Jumps ?? int.MaxValue, items[0].When, items));
        }

        var newest = groups.OrderByDescending(group => group.Last);
        foreach (var (group, _, _, items) in _nearestFirst ? newest.OrderBy(group => group.Jumps) : newest)
        {
            yield return group;
            foreach (var item in group.IsExpanded ? items : [])
            {
                yield return item;
            }
        }
    }
}
