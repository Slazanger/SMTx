namespace SMTx.App.Events;

/// <summary>Keeps the rows of a list while what they are made from is the same, so that nothing is drawn again for nothing.</summary>
public sealed class EventCache
{
    private Dictionary<long, (object From, EventItem Item)> _before = [], _now = [];

    /// <summary>A new list begins. Rows that it does not ask for are forgotten.</summary>
    public void Start() => (_before, _now) = (_now, []);

    /// <param name="from">Everything that the row depends on, compared as a value.</param>
    public EventItem Get(long id, object from, Func<EventItem> make)
    {
        var item = _before.TryGetValue(id, out var made) && made.From.Equals(from) ? made.Item : make();
        _now[id] = (from, item);
        return item;
    }
}
