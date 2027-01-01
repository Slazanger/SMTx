using System.Collections.Specialized;
using Avalonia;
using Avalonia.Controls;

namespace SMTx.App.Events;

/// <summary>Keeps the rows that the player is reading in the same place on the screen while others come and go.</summary>
internal sealed class ListPlace
{
    private readonly ListBox _list;
    private readonly Func<object, object> _keyOf;
    private readonly Func<bool> _keepsTop;
    private List<(object Key, double Y)>? _place;

    /// <param name="keyOf">A key that stays the same when a row is replaced.</param>
    /// <param name="keepsTop">Whether the rows also stay in place when the list is at its top. If not, new rows appear there.</param>
    public ListPlace(ListBox list, Func<object, object> keyOf, Func<bool>? keepsTop = null)
    {
        (_list, _keyOf, _keepsTop) = (list, keyOf, keepsTop ?? (() => false));
        list.Items.CollectionChanged += (_, e) => Remember(e.Action);
        list.LayoutUpdated += (_, _) => Keep();
    }

    /// <summary>Stops a row that moves elsewhere from taking the player with it.</summary>
    public void LetGo(object row) => _place?.RemoveAll(kept => kept.Key.Equals(_keyOf(row)));

    /// <summary>Records the positions of the rows before the list is laid out with its changes.</summary>
    private void Remember(NotifyCollectionChangedAction change)
    {
        if (change == NotifyCollectionChangedAction.Reset)
        {
            _place = null;
        }
        else if (_place is null && _list.Scroll is { } scroll && (scroll.Offset.Y > 0 || _keepsTop()))
        {
            _place = [.. _list.GetRealizedContainers().Where(row => row.DataContext is not null).Select(row => (_keyOf(row.DataContext!), YOf(row)))
                .Where(row => row.Item2 >= 0 && row.Item2 < scroll.Viewport.Height).OrderBy(row => row.Item2)];
        }
    }

    /// <summary>Moves the first of those rows that still exists back to where it was. This happens before anything is drawn.</summary>
    private void Keep()
    {
        if (_place is not { } place || _list.Scroll is not { } scroll)
        {
            return;
        }

        _place = null;
        var rows = _list.Items.OfType<object>().Select((row, index) => (Key: _keyOf(row), index)).ToDictionary(row => row.Key, row => row.index);
        foreach (var (key, y) in place)
        {
            if (rows.TryGetValue(key, out int index))
            {
                if (_list.ContainerFromIndex(index) is null)
                {
                    _list.ScrollIntoView(index);
                }

                if (_list.ContainerFromIndex(index) is { } row && Math.Abs(YOf(row) - y) > 0.5)
                {
                    scroll.Offset = new Vector(scroll.Offset.X, scroll.Offset.Y + YOf(row) - y);
                }

                return;
            }
        }
    }

    private double YOf(Control row) => row.TranslatePoint(default, _list)?.Y ?? -1;
}
