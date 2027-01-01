using Avalonia;

namespace SMTx.App.Maps;

/// <param name="Moved">How far the midpoint between the fingers moved.</param>
/// <param name="Factor">How much further apart the fingers are, as a factor.</param>
internal readonly record struct Pinch(Vector Moved, double Factor, Point Middle);

/// <summary>Tracks the fingers on the map. Only the first two count; any others are ignored.</summary>
internal sealed class Fingers
{
    // Any closer than this, and a small movement would cause a huge zoom.
    private const double Closest = 24;

    private readonly List<(int Id, Point At)> _down = [];

    public int Count => _down.Count;

    /// <summary>The finger's position, if there is exactly one.</summary>
    public Point? Only => _down.Count == 1 ? _down[0].At : null;

    public void Press(int id, Point at)
    {
        _down.RemoveAll(finger => finger.Id == id);
        _down.Add((id, at));
    }

    /// <summary>Null if the move does not change a two-finger gesture.</summary>
    public Pinch? Move(int id, Point at)
    {
        int index = _down.FindIndex(finger => finger.Id == id);
        if (index < 0)
        {
            return null;
        }

        if (index > 1 || _down.Count < 2)
        {
            _down[index] = (id, at);
            return null;
        }

        var (middle, apart) = Look();
        _down[index] = (id, at);
        var (middleNow, apartNow) = Look();
        return new Pinch(middleNow - middle, apartNow / apart, middleNow);
    }

    /// <summary>False if that finger was not on the map.</summary>
    public bool Release(int id) => _down.RemoveAll(finger => finger.Id == id) > 0;

    private (Point Middle, double Apart) Look()
    {
        var (one, other) = (_down[0].At, _down[1].At);
        return (new Point((one.X + other.X) / 2, (one.Y + other.Y) / 2), Math.Max(Point.Distance(one, other), Closest));
    }
}
