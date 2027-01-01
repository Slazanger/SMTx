using SkiaSharp;

namespace SMTx.Map;

/// <summary>
/// Finds the scale from which each mark can be shown without covering another. Marks keep their size on screen while the distances
/// between them grow, so two that touch separate at one exact scale. This means it can be worked out once per
/// layout, and names never flicker while zooming. Marks that are placed first get the first choice.
/// </summary>
/// <param name="earliest">No mark is needed below this scale.</param>
/// <param name="reach">The furthest a mark can extend from its system, in pixels.</param>
public sealed class Declutter(MapLayout layout, float earliest, SKSize reach)
{
    private readonly List<Placed>?[] _placed = new List<Placed>?[layout.Points.Length];
    private readonly List<int> _near = [];

    /// <param name="Box">In pixels around the system.</param>
    public readonly record struct Placed(int System, SKRect Box, float From);

    /// <summary>The scale from which two boxes no longer touch.</summary>
    public static float ApartFrom(SKPoint placeA, SKRect boxA, SKPoint placeB, SKRect boxB)
    {
        return Math.Min(
            Axis(placeB.X - placeA.X, boxA.Left, boxA.Right, boxB.Left, boxB.Right),
            Axis(placeB.Y - placeA.Y, boxA.Top, boxA.Bottom, boxB.Top, boxB.Bottom));

        // Along each axis, the mark that starts out ahead has to clear the other's far side.
        static float Axis(float distance, float lowA, float highA, float lowB, float highB) =>
            distance > 0 ? Math.Max((highA - lowB) / distance, 0)
            : distance < 0 ? Math.Max((highB - lowA) / -distance, 0)
            : lowB >= highA || highB <= lowA ? 0 : float.PositiveInfinity;
    }

    /// <summary>Reserves space that later marks have to avoid.</summary>
    public void Add(int system, SKRect box, float from) => (_placed[system] ??= []).Add(new Placed(system, box, from));

    /// <summary>Places one mark in whichever of its possible boxes can be shown soonest. If several are equal, the first wins.</summary>
    public Placed Place(ReadOnlySpan<(int System, SKRect Box)> candidates)
    {
        var best = new Placed(candidates[0].System, candidates[0].Box, float.PositiveInfinity);
        foreach (var (system, box) in candidates)
        {
            float from = FitsFrom(system, box, best.From);
            if (from < best.From)
            {
                best = new Placed(system, box, from);
                if (from <= earliest)
                {
                    break;
                }
            }
        }

        if (!float.IsPositiveInfinity(best.From))
        {
            Add(best.System, best.Box, best.From);
        }

        return best;
    }

    /// <summary>True if nothing blocks a box soon after the earliest scale.</summary>
    public bool IsFree(int system, SKRect box) => FitsFrom(system, box, float.PositiveInfinity) <= earliest * 1.3f;

    /// <summary>Moves a placed mark to the first box that is better and can be shown just as soon. The mark stays where it is if there is none.</summary>
    public Placed Move(int system, SKRect from, ReadOnlySpan<SKRect> boxes, Func<SKRect, bool> isBetter)
    {
        var own = _placed[system]!;
        int at = own.FindIndex(mark => mark.Box == from);
        var before = own[at];
        own.RemoveAt(at);
        foreach (var box in boxes)
        {
            if (isBetter(box) && FitsFrom(system, box, float.PositiveInfinity) <= before.From)
            {
                before = before with { Box = box };
                break;
            }
        }

        own.Add(before);
        return before;
    }

    public Placed Place(int system, params ReadOnlySpan<SKRect> boxes)
    {
        var candidates = new (int, SKRect)[boxes.Length];
        for (int i = 0; i < boxes.Length; i++)
        {
            candidates[i] = (system, boxes[i]);
        }

        return Place(candidates);
    }

    private float FitsFrom(int system, SKRect box, float giveUp)
    {
        var place = layout.Points[system];
        float x = 2 * reach.Width / earliest, y = 2 * reach.Height / earliest;
        _near.Clear();
        layout.Find(new SKRect(place.X - x, place.Y - y, place.X + x, place.Y + y), _near);
        float from = earliest;
        foreach (int j in _near)
        {
            foreach (var other in _placed[j] ?? [])
            {
                // A mark that only appears once the two have separated is not in the way.
                float apart = ApartFrom(place, box, layout.Points[j], other.Box);
                if (apart > other.From && apart > from)
                {
                    from = apart;
                    if (from >= giveUp)
                    {
                        return from;
                    }
                }
            }
        }

        return from;
    }
}
