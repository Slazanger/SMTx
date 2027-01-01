using SkiaSharp;

namespace SMTx.Map;

/// <summary>Everything that one frame is drawn from. Immutable, so the render thread can read it safely.</summary>
/// <param name="PixelScale">Physical pixels per device-independent pixel.</param>
/// <param name="Zooming">The scale is still changing, so sharp text matters less than smooth movement.</param>
public sealed record MapFrame(
    MapGeometrySet Geometries, LayoutKind Layout, MapTheme Theme, MapCamera Camera, float PixelScale, bool Zooming = false, int Selected = -1, int Hovered = -1)
{
    public LiveMarks Live { get; init; } = LiveMarks.None;

    public MapValues MapValues { get; init; } = MapValues.Security;

    public TravelMarks Travel { get; init; } = TravelMarks.None;

    /// <summary>Something behind the map shows through, so no background is drawn.</summary>
    public bool IsSeeThrough { get; init; }

    /// <summary>How far the running dots are along their lines, from 0 to 1.</summary>
    public float Phase { get; init; }

    public MapGeometry Geometry => Geometries[Layout];
}

/// <summary>
/// One kind of mark with its own meshes. <see cref="NeedsItems"/> says when they have to be recreated; in between, only
/// their positions follow the zoom.
/// </summary>
internal abstract class MapLayer : IDisposable
{
    private (float Scale, bool Snap) _builtFor;
    private MapFrame? _madeFrom;

    /// <summary>How often the items were created and the positions rebuilt, for tests.</summary>
    public int ItemsMade { get; private set; }

    public int Rebuilt { get; private set; }

    public void Update(MapFrame frame, SpriteAtlas atlas, bool newAtlas)
    {
        bool make = _madeFrom is null || newAtlas || NeedsItems(_madeFrom, frame);
        if (make)
        {
            DisposeMeshes();
            MakeItems(frame, atlas);
            ItemsMade++;
        }

        var wanted = (frame.Camera.Scale, !frame.Zooming);
        if (make || wanted != _builtFor)
        {
            Build(frame, snap: !frame.Zooming);
            _builtFor = wanted;
            Rebuilt++;
        }

        _madeFrom = frame;
    }

    /// <summary>Draws whatever lies beneath all systems.</summary>
    public virtual void DrawBackground(SKCanvas canvas, SKPaint atlas, SKPaint plain)
    {
    }

    /// <summary>Draws whatever moves from frame to frame, above the background. Must not allocate any objects.</summary>
    public virtual void DrawMotion(SKCanvas canvas, MapFrame frame)
    {
    }

    /// <summary>Draws marks next to systems that have no text of their own, and that any system's name may cover.</summary>
    public virtual void DrawUnderNames(SKCanvas canvas, SKPaint atlas)
    {
    }

    public virtual void Draw(SKCanvas canvas, SKPaint atlas, SKPaint plain)
    {
    }

    public virtual void Dispose() => DisposeMeshes();

    protected virtual bool NeedsItems(MapFrame before, MapFrame now) => before.Geometry != now.Geometry || before.Theme != now.Theme;

    protected abstract void MakeItems(MapFrame frame, SpriteAtlas atlas);

    protected abstract void Build(MapFrame frame, bool snap);

    protected abstract void DisposeMeshes();

    protected static Sprite TextSprite(SpriteAtlas atlas, SKPoint place, SKRect box, string text, TextStyle style, SKColor colour, float from, float until)
    {
        box.Inflate(SpriteAtlas.Halo, SpriteAtlas.Halo);
        return new Sprite(place, box, atlas.Text(text, style, colour), SKColors.White, from, until);
    }

    protected static SKRect Around(SKRect box, SKSize size) =>
        SKRect.Create(box.MidX - (size.Width / 2), box.MidY - (size.Height / 2), size.Width, size.Height);
}

/// <summary>Stargates. Gates that leave a constellation or region differ in width as well as in colour.</summary>
internal sealed class GateLayer : MapLayer
{
    private LineMesh? _mesh;

    public static Line[] Items(MapGeometry geometry, MapTheme theme)
    {
        var points = geometry.Layout.Points;
        var gates = geometry.Scene.Gates;
        var lines = new List<Line>(gates.Length);

        // The long lines between regions are drawn first, beneath the others.
        foreach (var kind in new[] { GateKind.Jove, GateKind.BetweenRegions, GateKind.BetweenConstellations, GateKind.WithinConstellation })
        {
            foreach (var gate in gates)
            {
                if (gate.Kind != kind)
                {
                    continue;
                }

                if (kind == GateKind.Jove)
                {
                    Dashes.Add(lines, points[gate.A], points[gate.B], theme.ConstellationGate, geometry.Layout.Spacing / 4, 1.1f, far: geometry.IsFar(gate));
                    continue;
                }

                if (geometry.Scene.IsOutside(gate.A) && geometry.Scene.IsOutside(gate.B))
                {
                    // Only shows that the two are connected. Otherwise the line would look like part of the region.
                    lines.Add(new(points[gate.A], points[gate.B], theme.RegionGate.WithAlpha(70), 0.9f));
                    continue;
                }

                lines.Add(kind switch
                {
                    GateKind.BetweenRegions => new(points[gate.A], points[gate.B], theme.RegionGate.WithAlpha(150), 0.9f, geometry.IsFar(gate)),
                    GateKind.BetweenConstellations => new(points[gate.A], points[gate.B], theme.ConstellationGate, 1.3f),
                    _ => new(points[gate.A], points[gate.B], theme.Gate, 1.1f),
                });
            }
        }

        return [.. lines];
    }

    public override void DrawBackground(SKCanvas canvas, SKPaint atlas, SKPaint plain) => _mesh?.Draw(canvas, plain);

    protected override void MakeItems(MapFrame frame, SpriteAtlas atlas) => _mesh = new LineMesh(Items(frame.Geometry, frame.Theme));

    protected override void Build(MapFrame frame, bool snap) => _mesh!.Build(frame.Camera.Scale, frame.PixelScale, FarStrength(frame), Growth(frame));

    /// <summary>Thin on the whole map, where thousands of lines are close together, growing thicker until a region fills the screen.</summary>
    private static float Growth(MapFrame frame) =>
        1 + (0.6f * Math.Clamp(frame.Camera.Scale / DetailLevels.StartOf(DetailLevel.Region, frame.Geometry.Layout), 0, 1));

    // Labels next to the systems take over from the long lines, which would only cross other regions.
    private static float FarStrength(MapFrame frame)
    {
        float region = DetailLevels.StartOf(DetailLevel.Region, frame.Geometry.Layout);
        return Math.Clamp(1.75f - (frame.Camera.Scale / region), 0.22f, 1);
    }

    protected override void DisposeMeshes() => _mesh?.Dispose();
}

/// <summary>Constellation borders, with the selected constellation highlighted. Beneath everything else.</summary>
internal sealed class ConstellationLayer : MapLayer
{
    private LineMesh? _borders, _highlight;
    private bool _bordersShown;

    public static Line[] Borders(MapGeometry geometry, MapTheme theme) => geometry.Options.ConstellationBorders
        ? [.. geometry.Borders.Select(piece => new Line(piece.A, piece.B, theme.ConstellationBorder, 1))]
        : [];

    /// <summary>The border of the selected system's constellation, and its gates, which are all that the geographic layout has.</summary>
    public static Line[] Highlight(MapGeometry geometry, MapTheme theme, int selected)
    {
        if (selected < 0)
        {
            return [];
        }

        int chosen = geometry.ConstellationOf[selected];
        var points = geometry.Layout.Points;
        var lines = new List<Line>();
        foreach (var piece in geometry.Borders)
        {
            if (piece.Own == chosen || piece.Other == chosen)
            {
                lines.Add(new Line(piece.A, piece.B, theme.ConstellationHighlight, 1.4f));
            }
        }

        foreach (var gate in geometry.Scene.Gates)
        {
            if (geometry.ConstellationOf[gate.A] == chosen && geometry.ConstellationOf[gate.B] == chosen)
            {
                lines.Add(new Line(points[gate.A], points[gate.B], theme.ConstellationHighlight.WithAlpha(150), 3));
            }
        }

        return [.. lines];
    }

    public override void DrawBackground(SKCanvas canvas, SKPaint atlas, SKPaint plain)
    {
        if (_bordersShown)
        {
            _borders?.Draw(canvas, plain);
        }

        _highlight?.Draw(canvas, plain);
    }

    protected override bool NeedsItems(MapFrame before, MapFrame now) =>
        base.NeedsItems(before, now) || Chosen(before) != Chosen(now);

    protected override void MakeItems(MapFrame frame, SpriteAtlas atlas)
    {
        _borders = new LineMesh(Borders(frame.Geometry, frame.Theme));
        _highlight = new LineMesh(Highlight(frame.Geometry, frame.Theme, frame.Selected));
    }

    protected override void Build(MapFrame frame, bool snap)
    {
        // On the whole map the borders would be a grey mush, and the most expensive thing to draw.
        _bordersShown = frame.Camera.Scale >= DetailLevels.StartOf(DetailLevel.WideRegion, frame.Geometry.Layout);
        if (_bordersShown)
        {
            _borders!.Build(frame.Camera.Scale, frame.PixelScale);
        }

        _highlight!.Build(frame.Camera.Scale, frame.PixelScale);
    }

    protected override void DisposeMeshes()
    {
        _borders?.Dispose();
        _highlight?.Dispose();
    }

    private static int Chosen(MapFrame frame) => frame.Selected < 0 ? -1 : frame.Geometry.ConstellationOf[frame.Selected];
}

/// <summary>The parts of system cards that are the same for every value: the card's background and the name. The value goes on top.</summary>
internal sealed class CardLayer : MapLayer
{
    private SpriteMesh? _cards;

    public static Sprite[] Items(MapGeometry geometry, MapTheme theme, SpriteAtlas atlas)
    {
        var systems = geometry.Scene.Systems;
        var marks = new List<Sprite>(systems.Length * 2);
        for (int i = 0; i < systems.Length; i++)
        {
            var (place, card) = (geometry.Layout.Points[i], geometry.Cards[i]);
            marks.Add(new Sprite(place, card.Box, atlas.Shape(systems[i].NpcStations > 0 ? SpriteAtlas.Shapes.SquareCard : SpriteAtlas.Shapes.Card), SKColors.White, card.From, card.Until));
            string name = systems[i].Name.In(geometry.Text.Language);
            var size = geometry.Text.Measure(name, TextStyle.SystemName);
            var box = geometry.CardNameBox(i, size);
            float halo = SpriteAtlas.Halo * box.Height / size.Height;
            box.Inflate(halo, halo);
            marks.Add(TextSprite(atlas, place, box, name, TextStyle.SystemName, theme.SystemName, card.From, card.Until) with { Box = box });
        }

        return [.. marks];
    }

    public override void Draw(SKCanvas canvas, SKPaint atlas, SKPaint plain) => _cards?.Draw(canvas, atlas);

    protected override void MakeItems(MapFrame frame, SpriteAtlas atlas) => _cards = new SpriteMesh(Items(frame.Geometry, frame.Theme, atlas));

    protected override void Build(MapFrame frame, bool snap) => _cards!.Build(frame.Camera.Scale, frame.PixelScale, snap, resting: snap);

    protected override void DisposeMeshes() => _cards?.Dispose();
}

/// <summary>Markers for permanent things, on the bottom edge of systems.</summary>
internal sealed class IconLayer : MapLayer
{
    private SpriteMesh? _icons;

    public static Sprite[] Items(MapGeometry geometry, MapTheme theme, SpriteAtlas atlas)
    {
        var marks = new List<Sprite>();
        for (int i = 0; i < geometry.Icons.Length; i++)
        {
            AddIcons(marks, geometry, theme, atlas, geometry.Layout.Points[i], geometry.Icons[i], geometry.Pills[i]);
            AddIcons(marks, geometry, theme, atlas, geometry.Layout.Points[i], geometry.Icons[i], geometry.Cards[i]);
        }

        return [.. marks];
    }

    public override void Draw(SKCanvas canvas, SKPaint atlas, SKPaint plain) => _icons?.Draw(canvas, atlas);

    protected override void MakeItems(MapFrame frame, SpriteAtlas atlas) => _icons = new SpriteMesh(Items(frame.Geometry, frame.Theme, atlas));

    protected override void Build(MapFrame frame, bool snap) => _icons!.Build(frame.Camera.Scale, frame.PixelScale, snap, resting: snap);

    protected override void DisposeMeshes() => _icons?.Dispose();

    private static void AddIcons(List<Sprite> marks, MapGeometry geometry, MapTheme theme, SpriteAtlas atlas, SKPoint place, MarkerIcon[] icons, Mark body)
    {
        // At most three. If there are more, the third space shows how many are left.
        int shown = Math.Min(icons.Length, MapGeometry.MaxIcons), pictures = icons.Length > shown ? shown - 1 : shown;
        for (int i = 0; i < shown; i++)
        {
            var box = geometry.IconBox(body.Box, i, shown);
            if (i < pictures)
            {
                box.Inflate(1, 1);
                marks.Add(new Sprite(place, box, atlas.Shape(SpriteAtlas.Shapes.Icon(icons[i])), MapTheme.Of(icons[i]), body.From, body.Until));
            }
            else
            {
                string more = $"+{icons.Length - pictures}";
                marks.Add(TextSprite(atlas, place, Around(box, geometry.Text.Measure(more, TextStyle.Value)), more, TextStyle.Value, theme.SystemName, body.From, body.Until));
            }
        }
    }
}

/// <summary>Names of systems, constellations and regions, each at the zoom levels where they are useful.</summary>
internal sealed class NameLayer : MapLayer
{
    private SpriteMesh? _mesh;

    public static Sprite[] Items(MapGeometry geometry, MapTheme theme, SpriteAtlas atlas)
    {
        var systems = geometry.Scene.Systems;
        var points = geometry.Layout.Points;
        var sprites = new List<Sprite>(systems.Length + geometry.ConstellationNames.Length + geometry.RegionNames.Length);
        for (int i = 0; i < systems.Length; i++)
        {
            var mark = geometry.Names[i];
            string name = systems[i].Name.In(geometry.Text.Language);
            if (!geometry.Scene.IsOutside(i))
            {
                sprites.Add(TextSprite(atlas, points[i], mark.Box, name, TextStyle.SystemName, theme.SystemName, mark.From, mark.Until));
                continue;
            }

            // The box has two lines: the name, and the system's region.
            string region = geometry.RegionOf(i);
            var (upper, lower) = (geometry.Text.Measure(name, TextStyle.SystemName), geometry.Text.Measure(region, TextStyle.CardDetail));
            sprites.Add(TextSprite(atlas, points[i], Line(mark.Box, mark.Box.Top, upper), name, TextStyle.SystemName, theme.ExitText, mark.From, mark.Until));
            sprites.Add(TextSprite(atlas, points[i], Line(mark.Box, mark.Box.Bottom - lower.Height, lower), region, TextStyle.CardDetail, theme.ExitText, mark.From, mark.Until));
        }

        foreach (var area in geometry.ConstellationNames)
        {
            sprites.Add(TextSprite(atlas, area.Place, area.Mark.Box, area.Text, TextStyle.ConstellationName, theme.ConstellationName, area.Mark.From, area.Mark.Until));
        }

        foreach (var area in geometry.LocalConstellationNames)
        {
            sprites.Add(TextSprite(atlas, area.Place, area.Mark.Box, area.Text, TextStyle.CardDetail, theme.ConstellationName, area.Mark.From, area.Mark.Until));
        }

        foreach (var exit in geometry.Exits)
        {
            foreach (var (text, mark) in new[] { (exit.ShortText, exit.Short), (exit.LongText, exit.Long) })
            {
                var box = mark.Box;
                box.Inflate(-4, -1);
                var arrow = SKRect.Create(box.Left - 2, box.MidY - (MapGeometry.ExitArrow / 2), MapGeometry.ExitArrow, MapGeometry.ExitArrow);
                sprites.Add(new Sprite(points[exit.From], arrow, atlas.Shape(SpriteAtlas.Shapes.Arrow(exit.Direction)), theme.ExitText, mark.From, mark.Until));
                box.Left += MapGeometry.ExitArrow;
                sprites.Add(TextSprite(atlas, points[exit.From], box, text, TextStyle.CardDetail, theme.ExitText, mark.From, mark.Until));
            }
        }

        foreach (var area in geometry.RegionNames)
        {
            sprites.Add(TextSprite(atlas, area.Place, area.Mark.Box, area.Text, TextStyle.RegionName, theme.RegionName, area.Mark.From, area.Mark.Until));
        }

        return [.. sprites];

        // Aligned towards the system if the box is beside it, otherwise centred.
        static SKRect Line(SKRect box, float top, SKSize size) =>
            SKRect.Create(box.Left > 0 ? box.Left : box.Right < 0 ? box.Right - size.Width : box.MidX - (size.Width / 2), top, size.Width, size.Height);
    }

    public override void Draw(SKCanvas canvas, SKPaint atlas, SKPaint plain) => _mesh?.Draw(canvas, atlas);

    protected override void MakeItems(MapFrame frame, SpriteAtlas atlas) => _mesh = new SpriteMesh(Items(frame.Geometry, frame.Theme, atlas));

    protected override void Build(MapFrame frame, bool snap) => _mesh!.Build(frame.Camera.Scale, frame.PixelScale, snap, resting: snap);

    protected override void DisposeMeshes() => _mesh?.Dispose();
}
