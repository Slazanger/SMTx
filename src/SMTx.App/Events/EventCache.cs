namespace SMTx.App.Events;

/// <summary>Keeps a list's rows while their underlying data is unchanged, so that nothing is redrawn unnecessarily.</summary>
public sealed class EventCache
{
    private Dictionary<long, (object From, EventItem Item)> _before = [], _now = [];

    /// <summary>Starts a new list. Rows that are not requested for it are discarded.</summary>
    public void Start() => (_before, _now) = (_now, []);

    /// <param name="from">Everything that the row depends on, compared by value.</param>
    public EventItem Get(long id, object from, Func<EventItem> make)
    {
        var item = _before.TryGetValue(id, out var made) && made.From.Equals(from) ? made.Item : make();
        _now[id] = (from, item);
        return item;
    }
}
