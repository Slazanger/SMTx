using SkiaSharp;

namespace SMTx.Map;

/// <summary>Everything one frame is drawn from. Never changes once made, so the render thread can read it safely.</summary>
/// <param name="PixelScale">Physical pixels for each device-independent one.</param>
/// <param name="Zooming">The scale is still changing, so sharp text matters less than smooth movement.</param>
public sealed record MapFrame(
    MapGeometrySet Geometries, LayoutKind Layout, MapTheme Theme, MapCamera Camera, float PixelScale, bool Zooming = false, int Selected = -1, int Hovered = -1)
{
    public LiveMarks Live { get; init; } = LiveMarks.None;

    public MapGeometry Geometry => Geometries[Layout];
}

/// <summary>
/// One kind of mark with its own meshes. <see cref="NeedsItems"/> says when they have to be made again; in between only
/// their positions follow the zoom.
/// </summary>
internal abstract class MapLayer : IDisposable
{
    private (float Scale, bool Snap) _builtFor;
    private MapFrame? _madeFrom;

    /// <summary>How often the items were made and the positions rebuilt, for tests.</summary>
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

    /// <summary>Draws what lies under every system.</summary>
    public virtual void DrawGround(SKCanvas canvas, SKPaint atlas, SKPaint plain)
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
}

/// <summary>Stargates. Gates that leave a constellation or region differ in width as well as colour.</summary>
internal sealed class GateLayer : MapLayer
{
    private LineMesh? _mesh;

    public static Line[] Items(MapGeometry geometry, MapTheme theme)
    {
        var points = geometry.Layout.Points;
        var gates = geometry.Scene.Gates;
        var lines = new List<Line>(gates.Length);

        // The long lines between regions go first, under the others.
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
                    AddDashed(lines, points[gate.A], points[gate.B], theme.ConstellationGate, geometry.Layout.Spacing / 4, geometry.IsFar(gate));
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

    private static void AddDashed(List<Line> lines, SKPoint a, SKPoint b, SKColor colour, float dash, bool far)
    {
        int count = Math.Max((int)(SKPoint.Distance(a, b) / dash) | 1, 1);
        for (int i = 0; i < count; i += 2)
        {
            lines.Add(new Line(At(i), At(i + 1), colour, 1.1f, far));
        }

        SKPoint At(int step) => new(a.X + ((b.X - a.X) * step / count), a.Y + ((b.Y - a.Y) * step / count));
    }

    public override void DrawGround(SKCanvas canvas, SKPaint atlas, SKPaint plain) => _mesh?.Draw(canvas, plain);

    protected override void MakeItems(MapFrame frame, SpriteAtlas atlas) => _mesh = new LineMesh(Items(frame.Geometry, frame.Theme));

    protected override void Build(MapFrame frame, bool snap) => _mesh!.Build(frame.Camera.Scale, frame.PixelScale, FarStrength(frame));

    // Labels at the systems take over from the long lines, which would only cross other regions.
    private static float FarStrength(MapFrame frame)
    {
        float region = DetailLevels.StartOf(DetailLevel.Region, frame.Geometry.Layout);
        return Math.Clamp(1.75f - (frame.Camera.Scale / region), 0.22f, 1);
    }

    protected override void DisposeMeshes() => _mesh?.Dispose();
}

/// <summary>The borders of constellations, and the selected one picked out. Under everything else.</summary>
internal sealed class ConstellationLayer : MapLayer
{
    private LineMesh? _borders, _highlight;
    private bool _bordersShown;

    public static Line[] Borders(MapGeometry geometry, MapTheme theme) => geometry.Options.ConstellationBorders
        ? [.. geometry.Borders.Select(piece => new Line(piece.A, piece.B, theme.ConstellationBorder, 1))]
        : [];

    /// <summary>The border of the selected system's constellation, and its gates, which is all the geographic layout has.</summary>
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

    public override void DrawGround(SKCanvas canvas, SKPaint atlas, SKPaint plain)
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
        // On the whole map they would be a grey mush, and the most expensive thing on it.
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

/// <summary>The systems themselves: dots, pills with a value, then cards.</summary>
internal sealed class SystemLayer : MapLayer
{
    private SpriteMesh? _dots, _marks;

    public static (Sprite[] Dots, Sprite[] Marks) Items(MapGeometry geometry, MapTheme theme, SpriteAtlas atlas)
    {
        var systems = geometry.Scene.Systems;
        var points = geometry.Layout.Points;
        var dots = new Sprite[systems.Length];
        var marks = new List<Sprite>(systems.Length * 9);
        for (int i = 0; i < systems.Length; i++)
        {
            var system = systems[i];
            var place = points[i];
            var colour = MapTheme.Of(system.Security, geometry.Options);
            bool stations = system.NpcStations > 0;
            var valueColour = MapTheme.TextOn(colour);
            string value = system.Security.ToShortText();
            var valueSize = geometry.Text.Measure(value, TextStyle.Value);

            var dot = geometry.Dots[i];
            var dotBox = dot.Box;
            dotBox.Inflate(1, 1);
            dots[i] = new Sprite(place, dotBox, atlas.Shape(stations ? SpriteAtlas.Shapes.SquareDot : SpriteAtlas.Shapes.Dot), colour, dot.From, dot.Until);

            var pill = geometry.Pills[i];
            marks.Add(new Sprite(place, pill.Box, atlas.Shape(stations ? SpriteAtlas.Shapes.SquarePill : SpriteAtlas.Shapes.Pill), colour, pill.From, pill.Until));
            marks.Add(TextSprite(atlas, place, Around(pill.Box, valueSize), value, TextStyle.Value, valueColour, pill.From, pill.Until));

            var card = geometry.Cards[i];
            var bar = card.Box with { Right = card.Box.Left + geometry.CardBar };
            marks.Add(new Sprite(place, card.Box, atlas.Shape(SpriteAtlas.Shapes.Card), SKColors.White, card.From, card.Until));
            marks.Add(new Sprite(place, bar, atlas.Shape(SpriteAtlas.Shapes.CardBar), colour, card.From, card.Until));
            marks.Add(TextSprite(atlas, place, Around(bar, valueSize), value, TextStyle.Value, valueColour, card.From, card.Until));

            AddIcons(marks, geometry, theme, atlas, place, geometry.Icons[i], pill);

            string name = system.Name.In(geometry.Text.Language);
            string constellation = geometry.Scene.Data[system.Constellation].Name.In(geometry.Text.Language);
            var nameSize = geometry.Text.Measure(name, TextStyle.SystemName);
            var detailSize = geometry.Text.Measure(constellation, TextStyle.CardDetail);
            var nameBox = SKRect.Create(bar.Right + 6, card.Box.Top + 5, nameSize.Width, nameSize.Height);
            var detailBox = SKRect.Create(bar.Right + 6, nameBox.Bottom, detailSize.Width, detailSize.Height);
            marks.Add(TextSprite(atlas, place, nameBox, name, TextStyle.SystemName, theme.SystemName, card.From, card.Until));
            marks.Add(TextSprite(atlas, place, detailBox, constellation, TextStyle.CardDetail, theme.ConstellationName, card.From, card.Until));
            AddIcons(marks, geometry, theme, atlas, place, geometry.Icons[i], card);
        }

        return (dots, [.. marks]);
    }

    private static void AddIcons(List<Sprite> marks, MapGeometry geometry, MapTheme theme, SpriteAtlas atlas, SKPoint place, MarkerIcon[] icons, Mark body)
    {
        // At most three. With more, the third place says how many are left.
        int shown = Math.Min(icons.Length, MapGeometry.MostIcons), pictures = icons.Length > shown ? shown - 1 : shown;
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

    public override void Draw(SKCanvas canvas, SKPaint atlas, SKPaint plain)
    {
        _dots?.Draw(canvas, atlas);
        _marks?.Draw(canvas, atlas);
    }

    protected override void MakeItems(MapFrame frame, SpriteAtlas atlas)
    {
        var (dots, marks) = Items(frame.Geometry, frame.Theme, atlas);
        (_dots, _marks) = (new SpriteMesh(dots), new SpriteMesh(marks));
    }

    protected override void Build(MapFrame frame, bool snap)
    {
        float scale = frame.Camera.Scale;
        _dots!.Build(scale, frame.PixelScale, snap: false, resting: snap, frame.Geometry.DotGrowth(scale));
        _marks!.Build(scale, frame.PixelScale, snap, resting: snap);
    }

    protected override void DisposeMeshes()
    {
        _dots?.Dispose();
        _marks?.Dispose();
    }

    private static SKRect Around(SKRect box, SKSize size) =>
        SKRect.Create(box.MidX - (size.Width / 2), box.MidY - (size.Height / 2), size.Width, size.Height);
}

/// <summary>Names of systems, constellations and regions, each at the zoom level where it helps.</summary>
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
            sprites.Add(TextSprite(atlas, points[i], mark.Box, systems[i].Name.In(geometry.Text.Language), TextStyle.SystemName, theme.SystemName, mark.From, mark.Until));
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
    }

    public override void Draw(SKCanvas canvas, SKPaint atlas, SKPaint plain) => _mesh?.Draw(canvas, atlas);

    protected override void MakeItems(MapFrame frame, SpriteAtlas atlas) => _mesh = new SpriteMesh(Items(frame.Geometry, frame.Theme, atlas));

    protected override void Build(MapFrame frame, bool snap) => _mesh!.Build(frame.Camera.Scale, frame.PixelScale, snap, resting: snap);

    protected override void DisposeMeshes() => _mesh?.Dispose();
}
