using SkiaSharp;
using SMTx.Core.Maps;

namespace SMTx.Map;

public enum LayoutKind
{
    /// <summary>CCP's 2D map. Easy to follow, but distances mean nothing.</summary>
    Schematic,

    /// <summary>The real positions, seen from above. Height is lost.</summary>
    Geographic,
}

/// <summary>Two systems connected by gates, as indexes into <see cref="MapScene.Systems"/>.</summary>
public readonly record struct SceneGate(int A, int B, GateKind Kind);

public enum GateKind
{
    WithinConstellation,
    BetweenConstellations,
    BetweenRegions,

    /// <summary>From Zarzakh to the four systems with an ancient Jove gate.</summary>
    Jove,
}

/// <summary>What a map is about: all of New Eden, or a single region or warzone with the systems next to it.</summary>
public readonly record struct MapPart(RegionId? Region = null, Warzone? Warzone = null)
{
    public bool IsWhole => Region is null && Warzone is null;

    public static implicit operator MapPart(RegionId? region) => new(region);

    public static implicit operator MapPart(Warzone warzone) => new(Warzone: warzone);
}

/// <summary>The systems and gates that are drawn. Layers use a system's index in this list and never store coordinates.</summary>
public sealed class MapScene
{
    private static readonly SystemId Zarzakh = new(30100000);

    private readonly Dictionary<SystemId, int> _indexes;

    private readonly HashSet<SystemId> _fought;

    /// <param name="part">The region or warzone that the scene is about, if any. For a warzone, the data must include its map.</param>
    public MapScene(MapData data, MapPart part = default)
    {
        (Data, Part) = (data, part);
        Warzone = part.Warzone is { } zone ? data.Find(zone) ?? throw new ArgumentException($"There is no map of {zone}.", nameof(part)) : null;
        _fought = [.. (Warzone?.Places ?? []).Where(place => place.IsInside).Select(place => place.System)];
        Systems = [.. data.Systems.Where(system => !data[system.Region].Hidden)];
        _indexes = Systems.Select((system, index) => (system.Id, index)).ToDictionary(pair => pair.Id, pair => pair.index);
        Gates = [.. data.Gates.Where(gate => _indexes.ContainsKey(gate.A) && _indexes.ContainsKey(gate.B)).Select(ToScene)];
        GateCounts = new int[Systems.Length];
        foreach (var gate in Gates)
        {
            GateCounts[gate.A]++;
            GateCounts[gate.B]++;
        }

        Schematic = new MapLayout(LayoutKind.Schematic, [.. Systems.Select(s => new SKPoint((float)s.Schematic.X, (float)s.Schematic.Y))]);
        Geographic = new MapLayout(LayoutKind.Geographic, [.. Systems.Select(s => new SKPoint((float)(s.Position.X / 1e15), (float)(-s.Position.Z / 1e15)))]);
    }

    public MapData Data { get; }

    public MapPart Part { get; }

    /// <summary>
    /// The single region that the scene is about. Systems in other regions are only included because a gate or bridge leads to them. Null for the whole map and
    /// other parts of it.
    /// </summary>
    public RegionId? Region => Part.Region;

    /// <summary>The warzone that the scene is about. Null for all other scenes.</summary>
    public WarzoneMap? Warzone { get; }

    public SolarSystem[] Systems { get; }

    public SceneGate[] Gates { get; }

    public int[] GateCounts { get; }

    public MapLayout Schematic { get; }

    public MapLayout Geographic { get; }

    public MapLayout this[LayoutKind kind] => kind == LayoutKind.Schematic ? Schematic : Geographic;

    /// <summary>A system's index in <see cref="Systems"/>, or -1 if it is not on the map.</summary>
    public int IndexOf(SystemId id) => _indexes.GetValueOrDefault(id, -1);

    /// <summary>Whether a system is only next to the region or warzone that the scene is about.</summary>
    public bool IsOutside(int system) => Region is { } region ? Systems[system].Region != region : Warzone is not null && !_fought.Contains(Systems[system].Id);

    private SceneGate ToScene(Gate gate)
    {
        int a = _indexes[gate.A], b = _indexes[gate.B];
        var kind = gate.A == Zarzakh || gate.B == Zarzakh ? GateKind.Jove
            : Systems[a].Region != Systems[b].Region ? GateKind.BetweenRegions
            : Systems[a].Constellation != Systems[b].Constellation ? GateKind.BetweenConstellations
            : GateKind.WithinConstellation;
        return new SceneGate(a, b, kind);
    }
}

/// <summary>Each system's position in one layout, with an index for finding the systems near a point.</summary>
public sealed class MapLayout
{
    private readonly SKPoint[] _points;
    private readonly PointGrid _grid;

    public MapLayout(LayoutKind kind, SKPoint[] points)
    {
        Kind = kind;
        _points = points;
        Bounds = BoundsOf(points);
        _grid = new PointGrid(points, Bounds);
        Spacing = MedianSpacing();
    }

    public LayoutKind Kind { get; }

    public ReadOnlySpan<SKPoint> Points => _points;

    public SKRect Bounds { get; }

    /// <summary>The usual distance between neighbouring systems. Zoom levels are measured in it, so they mean the same in both layouts.</summary>
    public float Spacing { get; }

    public static SKRect BoundsOf(IEnumerable<SKPoint> points)
    {
        float left = float.MaxValue, top = float.MaxValue, right = float.MinValue, bottom = float.MinValue;
        foreach (var point in points)
        {
            left = Math.Min(left, point.X);
            top = Math.Min(top, point.Y);
            right = Math.Max(right, point.X);
            bottom = Math.Max(bottom, point.Y);
        }

        return left > right ? SKRect.Empty : new SKRect(left, top, right, bottom);
    }

    /// <summary>Adds the systems inside a rectangle to <paramref name="found"/>.</summary>
    public void Find(SKRect area, List<int> found) => _grid.Find(area, found);

    public int Nearest(SKPoint place)
    {
        int best = -1;
        float distance = float.MaxValue;
        for (int i = 0; i < _points.Length; i++)
        {
            float d = SKPoint.DistanceSquared(place, _points[i]);
            if (d < distance)
            {
                (best, distance) = (i, d);
            }
        }

        return best;
    }

    private float MedianSpacing()
    {
        if (_points.Length < 2)
        {
            return 1;
        }

        var nearest = new float[_points.Length];
        var near = new List<int>();
        float start = MathF.Sqrt(Math.Max(Bounds.Width * Bounds.Height, 1) / _points.Length);
        for (int i = 0; i < _points.Length; i++)
        {
            float best = float.MaxValue;
            for (float reach = start; best > reach && reach < 4 * (Bounds.Width + Bounds.Height + start); reach *= 2)
            {
                near.Clear();
                Find(new SKRect(_points[i].X - reach, _points[i].Y - reach, _points[i].X + reach, _points[i].Y + reach), near);
                foreach (int j in near)
                {
                    if (j != i)
                    {
                        best = Math.Min(best, SKPoint.Distance(_points[i], _points[j]));
                    }
                }
            }

            nearest[i] = best;
        }

        Array.Sort(nearest);
        return Math.Max(nearest[nearest.Length / 2], 1e-3f);
    }

    private sealed class PointGrid
    {
        private readonly SKPoint[] _points;
        private readonly SKRect _bounds;
        private readonly float _cell;
        private readonly int _columns, _rows;
        private readonly int[] _starts, _items;

        public PointGrid(SKPoint[] points, SKRect bounds)
        {
            _points = points;
            _bounds = bounds;
            _cell = Math.Max(MathF.Sqrt(Math.Max(bounds.Width * bounds.Height, 1) * 2 / Math.Max(points.Length, 1)), 1e-3f);
            _columns = (int)(bounds.Width / _cell) + 1;
            _rows = (int)(bounds.Height / _cell) + 1;
            _starts = new int[(_columns * _rows) + 1];
            foreach (var point in points)
            {
                _starts[Cell(point) + 1]++;
            }

            for (int i = 1; i < _starts.Length; i++)
            {
                _starts[i] += _starts[i - 1];
            }

            _items = new int[points.Length];
            int[] next = [.. _starts];
            for (int i = 0; i < points.Length; i++)
            {
                _items[next[Cell(points[i])]++] = i;
            }
        }

        public void Find(SKRect area, List<int> found)
        {
            int left = Column(area.Left), right = Column(area.Right), top = Row(area.Top), bottom = Row(area.Bottom);
            for (int row = top; row <= bottom; row++)
            {
                for (int i = _starts[(row * _columns) + left]; i < _starts[(row * _columns) + right + 1]; i++)
                {
                    var point = _points[_items[i]];
                    if (point.X >= area.Left && point.X <= area.Right && point.Y >= area.Top && point.Y <= area.Bottom)
                    {
                        found.Add(_items[i]);
                    }
                }
            }
        }

        private int Cell(SKPoint point) => (Row(point.Y) * _columns) + Column(point.X);

        private int Column(float x) => (int)Math.Clamp((x - _bounds.Left) / _cell, 0, _columns - 1);

        private int Row(float y) => (int)Math.Clamp((y - _bounds.Top) / _cell, 0, _rows - 1);
    }
}
