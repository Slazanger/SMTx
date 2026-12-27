using Avalonia;

namespace SMTx.App.Maps;

/// <param name="Moved">How far the middle between the fingers went.</param>
/// <param name="Factor">How much further apart they are.</param>
internal readonly record struct Pinch(Vector Moved, double Factor, Point Middle);

/// <summary>Where the fingers on the map are. The first two count, and others are left alone.</summary>
internal sealed class Fingers
{
    // Closer than this, a small move would be a huge zoom.
    private const double Closest = 24;

    private readonly List<(int Id, Point At)> _down = [];

    public int Count => _down.Count;

    /// <summary>Where the finger is, if there is just one.</summary>
    public Point? Only => _down.Count == 1 ? _down[0].At : null;

    public void Press(int id, Point at)
    {
        _down.RemoveAll(finger => finger.Id == id);
        _down.Add((id, at));
    }

    /// <summary>Null if it changes nothing for two fingers.</summary>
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
