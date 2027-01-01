using SkiaSharp;

namespace SMTx.Map;

/// <summary>
/// The background under systems, in the colour of whoever holds them or of what is happening there. In the schematic layout it fills each system's area, and the gaps
/// surrounded by a single colour, with a line where the colour changes. Elsewhere, and over a game that has to stay visible, it is a patch around each system, and
/// neighbouring patches of the same colour join up. A highlighted owner also has a bright outline.
/// </summary>
internal sealed class BackgroundLayer : MapLayer
{
    private const float Reach = 11, ReachOfDot = 5, Rim = 2.5f;
    private const byte EdgeStrength = 150, InnerEdgeStrength = 90;
    private AreaMesh? _areas;
    private LineMesh? _edges, _outline, _gates, _rimGates;
    private SpriteMesh? _places, _rimPlaces;
    private float _scale;
    private bool _edgesShown;

    /// <summary>The background as whole areas. Only for layouts that have areas.</summary>
    public static ((AreaCorner[] Corners, SKColor Colour)[] Areas, Line[] Edges) Filled(MapGeometry geometry, MapValues mapValues)
    {
        var colours = ColoursOf(geometry, mapValues);
        var (gaps, closed) = GapsOf(geometry, colours);
        var edges = new List<Line>();
        foreach (var (system, colour) in colours)
        {
            var corners = geometry.Areas[system];
            for (int k = 0; k < corners.Length; k++)
            {
                // A different strength of the same colour is still the same owner or event. Between two colours, only one of them draws the line.
                int beyond = corners[k].Beyond;
                bool known = colours.TryGetValue(beyond, out var other);
                if ((!known && !closed.Contains((system, k))) || (known && other.WithAlpha(0) != colour.WithAlpha(0) && system < beyond))
                {
                    edges.Add(new Line(corners[k].Place, corners[(k + 1) % corners.Length].Place, colour.WithAlpha(EdgeStrength), 1.2f));
                }
                else if (known && geometry.Scene.Warzone is not null && system < beyond)
                {
                    // In a warzone each system counts, not an owner's territory as a whole.
                    edges.Add(new Line(corners[k].Place, corners[(k + 1) % corners.Length].Place, colour.WithAlpha(InnerEdgeStrength), 1));
                }
            }
        }

        return ([.. colours.SelectMany(pair => geometry.AreaPieces[pair.Key].Select(piece => (piece, pair.Value))), .. gaps], [.. edges]);
    }

    /// <summary>The gaps surrounded by a single colour, and the sides of the areas that face them.</summary>
    private static (List<(AreaCorner[] Corners, SKColor Colour)> Pieces, HashSet<(int System, int Side)> Sides) GapsOf(MapGeometry geometry, Dictionary<int, SKColor> colours)
    {
        var pieces = new List<(AreaCorner[], SKColor)>();
        var sides = new HashSet<(int, int)>();
        foreach (var gap in geometry.Gaps)
        {
            if (colours.TryGetValue(gap.Sides[0].System, out var colour)
                && gap.Sides.All(side => colours.TryGetValue(side.System, out var other) && other.WithAlpha(0) == colour.WithAlpha(0)))
            {
                pieces.AddRange(gap.Pieces.Select(piece => (piece, colour)));
                sides.UnionWith(gap.Sides);
            }
        }

        return (pieces, sides);
    }

    /// <summary>The line around the highlighted areas, drawn from the inside so that it also appears at the edge of the map.</summary>
    public static Line[] Outline(MapGeometry geometry, MapTheme theme, MapValues mapValues)
    {
        var colours = ColoursOf(geometry, Outlined(mapValues));
        var closed = GapsOf(geometry, colours).Sides;
        return
        [
            .. colours.SelectMany(place => geometry.Areas[place.Key] is var corners
                ? corners.Select((corner, k) => (corner.Beyond, Side: k, Line: new Line(corner.Place, corners[(k + 1) % corners.Length].Place, Bright(place.Value, theme), Rim)))
                    .Where(edge => !colours.ContainsKey(edge.Beyond) && !closed.Contains((place.Key, edge.Side))).Select(edge => edge.Line)
                : []),
        ];
    }

    /// <summary>The shapes behind the highlighted patches, which stick out on all sides.</summary>
    public static (Line[] Gates, Sprite[] Places) Rims(MapGeometry geometry, MapTheme theme, SpriteAtlas atlas, MapValues mapValues)
    {
        var outlined = Outlined(mapValues);
        return Items(geometry, atlas, outlined with { Background = [.. outlined.Background.Select(mark => mark with { Colour = Bright(mark.Colour, theme) })] }, Rim);
    }

    private static MapValues Outlined(MapValues mapValues) => mapValues with { Background = [.. mapValues.Background.Where(mark => mark.IsOutlined)] };

    /// <summary>Keeps a little of the original colour, and is easy to see on the scheme's background.</summary>
    private static SKColor Bright(SKColor colour, MapTheme theme) => MapTheme.Mix(colour, theme.Selection, 0.65f);

    /// <summary>The background as patches around the systems.</summary>
    /// <param name="more">How much larger than usual the patches are.</param>
    public static (Line[] Gates, Sprite[] Places) Items(MapGeometry geometry, SpriteAtlas atlas, MapValues mapValues, float more = 0)
    {
        if (mapValues.Background.IsEmpty)
        {
            return ([], []);
        }

        var colours = ColoursOf(geometry, mapValues);
        var layout = geometry.Layout;
        var gates = geometry.Scene.Gates.Where(gate => colours.TryGetValue(gate.A, out var a) && colours.TryGetValue(gate.B, out var b) && a == b && !geometry.IsFar(gate))
            .Select(gate => new Line(layout.Points[gate.A], layout.Points[gate.B], colours[gate.A], Reach + more));
        var places = colours.SelectMany(place => geometry.Bodies(place.Key).Select(body =>
        {
            var box = body.Box;
            float reach = (body.From > 0 ? Reach : ReachOfDot) + more;
            box.Inflate(reach, reach);
            return new Sprite(layout.Points[place.Key], box, atlas.Shape(SpriteAtlas.Shapes.Background), place.Value, body.From, body.Until);
        }));
        return ([.. gates], [.. places]);
    }

    public override void DrawBackground(SKCanvas canvas, SKPaint atlas, SKPaint plain)
    {
        _areas?.Draw(canvas, plain, _scale);
        if (_edgesShown)
        {
            _edges?.Draw(canvas, plain);
        }

        _outline?.Draw(canvas, plain);
        _rimGates?.Draw(canvas, plain);
        _rimPlaces?.Draw(canvas, atlas);
        _gates?.Draw(canvas, plain);
        _places?.Draw(canvas, atlas);
    }

    protected override bool NeedsItems(MapFrame before, MapFrame now) => base.NeedsItems(before, now) || before.MapValues.Background != now.MapValues.Background || before.IsSeeThrough != now.IsSeeThrough
        || (before.Theme != now.Theme && !now.MapValues.Background.IsEmpty);

    protected override void MakeItems(MapFrame frame, SpriteAtlas atlas)
    {
        // Over a game the scheme's background is not drawn, and the game has to stay visible.
        var mapValues = frame.IsSeeThrough ? frame.MapValues : frame.MapValues with { Background = [.. frame.MapValues.Background.Select(mark => mark with { Colour = frame.Theme.SystemBackground(mark.Colour) })] };
        if (frame.Geometry.Areas.Length > 0 && !frame.IsSeeThrough)
        {
            var (areas, edges) = Filled(frame.Geometry, mapValues);
            (_areas, _edges, _outline) = (new AreaMesh(areas), new LineMesh(edges), new LineMesh(Outline(frame.Geometry, frame.Theme, mapValues)));
            return;
        }

        var (gates, places) = Items(frame.Geometry, atlas, mapValues);
        (_gates, _places) = (new LineMesh(gates), new SpriteMesh(places));
        if (!frame.IsSeeThrough)
        {
            // The rim covers whatever is below it, so it is never drawn over a game.
            var (rimGates, rimPlaces) = Rims(frame.Geometry, frame.Theme, atlas, mapValues);
            (_rimGates, _rimPlaces) = (new LineMesh(rimGates), new SpriteMesh(rimPlaces));
        }
    }

    protected override void Build(MapFrame frame, bool snap)
    {
        _scale = frame.Camera.Scale * frame.PixelScale;
        _edgesShown = frame.Camera.Scale >= DetailLevels.StartOf(DetailLevel.WideRegion, frame.Geometry.Layout);
        if (_edgesShown)
        {
            // On the whole map the colours alone say enough.
            _edges?.Build(frame.Camera.Scale, frame.PixelScale);
        }

        // Also on the whole map, where the outline is what makes the owner easy to find.
        _outline?.Build(frame.Camera.Scale, frame.PixelScale);
        float growth = frame.Geometry.DotGrowth(frame.Camera.Scale);
        _gates?.Build(frame.Camera.Scale, frame.PixelScale, growth: growth);
        _rimGates?.Build(frame.Camera.Scale, frame.PixelScale, growth: growth);

        // Shrinks together with the dots. Otherwise neighbours would cover each other when zoomed out, and the background would no longer be muted.
        _places?.Build(frame.Camera.Scale, frame.PixelScale, snap: false, resting: snap, growth);
        _rimPlaces?.Build(frame.Camera.Scale, frame.PixelScale, snap: false, resting: snap, growth);
    }

    protected override void DisposeMeshes()
    {
        _areas?.Dispose();
        _edges?.Dispose();
        _gates?.Dispose();
        _places?.Dispose();
        _outline?.Dispose();
        _rimGates?.Dispose();
        _rimPlaces?.Dispose();
        (_areas, _edges, _outline, _gates, _places, _rimGates, _rimPlaces) = (null, null, null, null, null, null, null);
    }

    private static Dictionary<int, SKColor> ColoursOf(MapGeometry geometry, MapValues mapValues)
    {
        var colours = new Dictionary<int, SKColor>();
        foreach (var mark in mapValues.Background)
        {
            if (geometry.Scene.IndexOf(mark.System) is >= 0 and var i)
            {
                colours[i] = mark.Colour;
            }
        }

        return colours;
    }
}

/// <summary>
/// What a map shows about each system: the dot, the pill and the card's bar in the colour of the value, with the value on them. A value's texts are not
/// known when the atlas is created, so this layer has a small atlas of its own.
/// </summary>
internal sealed class ValueLayer : MapLayer
{
    private readonly SKPaint _textPaint = new();
    private SpriteMesh? _dots, _marks, _texts;
    private SpriteAtlas? _own;

    /// <param name="own">Holds the value's texts. Null for security, whose texts are in the usual atlas.</param>
    public static (Sprite[] Dots, Sprite[] Marks, Sprite[] Texts) Items(MapGeometry geometry, MapTheme theme, SpriteAtlas atlas, MapValues mapValues, SpriteAtlas? own)
    {
        var systems = geometry.Scene.Systems;
        var points = geometry.Layout.Points;
        var dots = new Sprite[systems.Length];
        var marks = new List<Sprite>(systems.Length * 5);
        var texts = new List<Sprite>();
        var values = mapValues.Values.DistinctBy(value => value.System).ToDictionary(value => value.System);
        var quiet = QuietColour(theme);
        for (int i = 0; i < systems.Length; i++)
        {
            var system = systems[i];
            var place = points[i];
            SystemValue? value = own is not null && values.TryGetValue(system.Id, out var known) ? known : null;
            var colour = theme.Body(own is null ? MapTheme.Of(system.Security, geometry.Options) : value?.Colour ?? quiet);
            bool stations = system.NpcStations > 0;

            var dot = geometry.Dots[i];
            var dotBox = dot.Box;
            dotBox.Inflate(1, 1);
            dots[i] = new Sprite(place, dotBox, atlas.Shape(stations ? SpriteAtlas.Shapes.SquareDot : SpriteAtlas.Shapes.Dot), colour, dot.From, dot.Until);

            var pill = geometry.Pills[i];
            var card = geometry.Cards[i];
            var bar = card.Box with { Right = card.Box.Left + geometry.CardBar };
            marks.Add(new Sprite(place, pill.Box, atlas.Shape(stations ? SpriteAtlas.Shapes.SquarePill : SpriteAtlas.Shapes.Pill), colour, pill.From, pill.Until));
            marks.Add(new Sprite(place, bar, atlas.Shape(stations ? SpriteAtlas.Shapes.SquareCardBar : SpriteAtlas.Shapes.CardBar), colour, card.From, card.Until));

            if (own is null || value is { Text.Length: > 0 })
            {
                string text = value?.Text ?? system.Security.ToShortText();
                var size = geometry.Text.Measure(text, TextStyle.Value);
                var (from, target) = own is null ? (atlas, marks) : (own, texts);
                var fitted = geometry.ValueBox(size);
                float halo = SpriteAtlas.Halo * fitted.Height / size.Height;
                fitted.Inflate(halo, halo);
                target.Add(TextSprite(from, place, fitted, text, TextStyle.Value, MapTheme.TextOn(colour), pill.From, pill.Until) with { Box = fitted });
                target.Add(TextSprite(from, place, Around(bar, size), text, TextStyle.Value, MapTheme.TextOn(colour), card.From, card.Until));
            }

            if (value is { Text.Length: 0, Logo: { } file } && own!.Logo(file) is { } logo)
            {
                // A little to the right, away from the card's round side.
                float side = LogoSize(geometry);
                var box = SKRect.Create(bar.MidX + 1 - (side / 2), bar.MidY - (side / 2), side, side);
                texts.Add(new Sprite(place, box, logo, SKColors.White, card.From, card.Until));
            }

            // Below the name on the card.
            string detail = value?.Extra ?? (geometry.Scene.IsOutside(i) ? geometry.RegionOf(i) : geometry.Scene.Data[system.Constellation].Name.In(geometry.Text.Language));
            var detailSize = geometry.Text.Measure(detail, TextStyle.CardDetail);
            var detailBox = SKRect.Create(bar.Right + 6, card.Box.Top + 5 + geometry.Text.LineHeight(TextStyle.SystemName), detailSize.Width, detailSize.Height);
            if (detail.Length == 0)
            {
                continue;
            }

            if (value?.Extra is null)
            {
                marks.Add(TextSprite(atlas, place, detailBox, detail, TextStyle.CardDetail, geometry.Scene.IsOutside(i) ? theme.ExitText : theme.ConstellationName, card.From, card.Until));
            }
            else
            {
                var (ticker, rest) = PartsOf(value.Value, theme);
                if (ticker is { } mark)
                {
                    var tickerSize = geometry.Text.Measure(mark.Text, TextStyle.CardDetail);
                    texts.Add(TextSprite(own!, place, detailBox with { Right = detailBox.Left + tickerSize.Width }, mark.Text, TextStyle.CardDetail, mark.Colour, card.From, card.Until));
                    detailBox.Left = detailBox.Right - geometry.Text.Measure(rest, TextStyle.CardDetail).Width;
                }

                if (rest.Length > 0)
                {
                    texts.Add(TextSprite(own!, place, detailBox, rest, TextStyle.CardDetail, theme.SystemName, card.From, card.Until));
                }
            }
        }

        if (own is not null)
        {
            var totals = mapValues.Totals.DistinctBy(total => total.Constellation).ToDictionary(total => total.Constellation);
            foreach (var area in geometry.ConstellationNames)
            {
                if (totals.TryGetValue(area.Constellation!.Value, out var total))
                {
                    string text = total.Text;
                    var size = geometry.Text.Measure(text, TextStyle.Value);
                    var box = SKRect.Create(area.Mark.Box.Right + 5, area.Mark.Box.MidY - (size.Height / 2), size.Width, size.Height);
                    texts.Add(TextSprite(own, area.Place, box, text, TextStyle.Value, ColourOf(total, theme), area.Mark.From, area.Mark.Until));
                }
            }
        }

        return (dots, [.. marks], [.. texts]);
    }

    private static float LogoSize(MapGeometry geometry) => geometry.CardBar - 6;

    /// <summary>For systems that the value says nothing about.</summary>
    public static SKColor QuietColour(MapTheme theme) => MapTheme.Mix(theme.Background, theme.ConstellationName, 0.4f);

    /// <summary>The extra text of a value, in two parts: the owner's ticker in the colour of its standing, and everything else.</summary>
    private static ((string Text, SKColor Colour)? Ticker, string Others) PartsOf(SystemValue value, MapTheme theme) =>
        value.Ticker is { } mark && value.Extra!.StartsWith(mark.Text, StringComparison.Ordinal) && ValueColours.OfStandingText(mark.Level, IsDark(theme.CardFill)) is { } colour
            ? ((mark.Text, colour), value.Extra[mark.Text.Length..]) : (null, value.Extra!);

    private static SKColor ColourOf(ConstellationTotal total, MapTheme theme) => ValueColours.OfStandingText(total.Level, IsDark(theme.Background)) ?? theme.SystemName;

    private static bool IsDark(SKColor background) => MapTheme.TextOn(background) == SKColors.White;

    /// <summary>A value's texts and logos, each included once. Null for security.</summary>
    public static SpriteAtlas? AtlasFor(MapGeometry geometry, MapTheme theme, MapValues mapValues, float pixelScale) => mapValues.Kind == ValueKind.Security ? null
        : SpriteAtlas.OfTexts(geometry.Text, pixelScale,
        [
            .. mapValues.Values.Select(value => (value.Text, TextStyle.Value, MapTheme.TextOn(theme.Body(value.Colour)), (SKColor?)null)),
            .. mapValues.Values.Where(value => value.Extra is not null).Select(value => PartsOf(value, theme)).SelectMany(parts => new[] { parts.Ticker, (parts.Others, theme.SystemName) })
                .OfType<(string Text, SKColor Colour)>().Where(part => part.Text.Length > 0).Select(part => (part.Text, TextStyle.CardDetail, part.Colour, (SKColor?)null)),
            .. mapValues.Totals.Select(total => (total.Text, TextStyle.Value, ColourOf(total, theme), (SKColor?)theme.Background)),
        ], mapValues.Values.Where(value => value.Text.Length == 0).Select(value => value.Logo).OfType<byte[]>(), LogoSize(geometry));

    public override void Draw(SKCanvas canvas, SKPaint atlas, SKPaint plain)
    {
        _dots?.Draw(canvas, atlas);
        _marks?.Draw(canvas, atlas);
        if (_own is not null)
        {
            _texts?.Draw(canvas, _textPaint);
        }
    }

    public override void Dispose()
    {
        base.Dispose();
        _textPaint.Dispose();
    }

    protected override bool NeedsItems(MapFrame before, MapFrame now) =>
        base.NeedsItems(before, now) || before.MapValues.Kind != now.MapValues.Kind || before.MapValues.Values != now.MapValues.Values || before.MapValues.Totals != now.MapValues.Totals;

    protected override void MakeItems(MapFrame frame, SpriteAtlas atlas)
    {
        _own = AtlasFor(frame.Geometry, frame.Theme, frame.MapValues, frame.PixelScale);
        _textPaint.Shader = _own?.CreateShader(atlas.Gpu);
        var (dots, marks, texts) = Items(frame.Geometry, frame.Theme, atlas, frame.MapValues, _own);
        (_dots, _marks, _texts) = (new SpriteMesh(dots), new SpriteMesh(marks), new SpriteMesh(texts));
    }

    protected override void Build(MapFrame frame, bool snap)
    {
        float scale = frame.Camera.Scale;
        _dots!.Build(scale, frame.PixelScale, snap: false, resting: snap, frame.Geometry.DotGrowth(scale));
        _marks!.Build(scale, frame.PixelScale, snap, resting: snap);
        _texts!.Build(scale, frame.PixelScale, snap, resting: snap);
    }

    protected override void DisposeMeshes()
    {
        _dots?.Dispose();
        _marks?.Dispose();
        _texts?.Dispose();
        _textPaint.Shader = null;
        _own?.Dispose();
        _own = null;
    }
}
