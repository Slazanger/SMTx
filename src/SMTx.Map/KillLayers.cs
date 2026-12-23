using SkiaSharp;

namespace SMTx.Map;

/// <summary>
/// Kills at the top left of a system, as a square next to the round badge of the hostiles. A sight on a gate for a camp. A line along the way of a gang, stronger
/// where it was last, and its size at the bottom left of that system.
/// </summary>
internal sealed class KillLayer : MapLayer
{
    private const float GlowReachOfDot = 7, CampSize = 13;
    private SpriteMesh? _glows, _badges;
    private LineMesh? _ways;

    /// <param name="showCounts">Off where the value of each system already is the number of kills.</param>
    public static (Line[] Ways, Sprite[] Glows, Sprite[] Badges) Items(MapGeometry geometry, MapTheme theme, SpriteAtlas atlas, LiveMarks live, bool showCounts)
    {
        var points = geometry.Layout.Points;
        var ways = new List<Line>();
        var glows = new List<Sprite>();
        var badges = new List<Sprite>();
        foreach (var mark in live.Kills)
        {
            if (geometry.Scene.IndexOf(mark.System) is not (>= 0 and var system))
            {
                continue;
            }

            // Far away there is no room for numbers, but a glow still says where something happens.
            var dot = geometry.Dots[system];
            var glow = dot.Box;
            glow.Inflate(GlowReachOfDot, GlowReachOfDot);
            glows.Add(new Sprite(points[system], glow, atlas.Shape(SpriteAtlas.Shapes.Glow), theme.Kill.WithAlpha(150), dot.From, dot.Until));
            if (!showCounts)
            {
                continue;
            }

            string text = CountText(mark.Count);
            foreach (var body in new[] { geometry.Pills[system], geometry.Cards[system] })
            {
                AddBadge(points[system], geometry.KillBox(body.Box), body, SpriteAtlas.Shapes.KillBadge, text, MapTheme.TextOn(theme.Kill), fromRight: true);
            }
        }

        float wide = DetailLevels.StartOf(DetailLevel.WideRegion, geometry.Layout);
        foreach (var camp in live.Camps)
        {
            int system = geometry.Scene.IndexOf(camp.System), gate = geometry.Scene.IndexOf(camp.Gate);
            if (system < 0 || gate < 0)
            {
                continue;
            }

            foreach (var body in geometry.Bodies(system))
            {
                if (body.Until > wide)
                {
                    var middle = AtEdge(body.Box, points[gate] - points[system], CampSize / 2);
                    var box = SKRect.Create(middle.X - (CampSize / 2), middle.Y - (CampSize / 2), CampSize, CampSize);
                    badges.Add(new Sprite(points[system], box, atlas.Shape(SpriteAtlas.Shapes.Camp), theme.Hostile, Math.Max(body.From, wide), body.Until));
                }
            }
        }

        foreach (var gang in live.Gangs)
        {
            int[] path = [.. gang.Path.Select(geometry.Scene.IndexOf)];
            for (int i = 1; i < path.Length; i++)
            {
                if (path[i - 1] >= 0 && path[i] >= 0)
                {
                    ways.Add(new Line(points[path[i - 1]], points[path[i]], theme.Kill.WithAlpha((byte)(70 + (130 * i / (path.Length - 1)))), 2 + (2f * i / (path.Length - 1))));
                }
            }

            if (path.Length > 0 && path[^1] is >= 0 and var last)
            {
                foreach (var body in new[] { geometry.Pills[last], geometry.Cards[last] })
                {
                    AddBadge(points[last], geometry.GangBox(body.Box), body, SpriteAtlas.Shapes.HollowKillBadge, CountText(gang.Pilots), MapTheme.Mix(theme.Kill, SKColors.White, 0.4f), fromRight: true);
                }
            }
        }

        return ([.. ways], [.. glows], [.. badges]);

        void AddBadge(SKPoint place, SKRect box, Mark body, string shape, string text, SKColor colour, bool fromRight)
        {
            var size = geometry.Text.Measure(text, TextStyle.Value);
            if (fromRight)
            {
                box.Left = Math.Min(box.Left, box.Right - size.Width - 6);
            }

            badges.Add(new Sprite(place, box, atlas.Shape(shape), theme.Kill, body.From, body.Until));
            badges.Add(TextSprite(atlas, place, Around(box, size), text, TextStyle.Value, SKColors.White, body.From, body.Until) with { Tint = colour });
        }
    }

    public override void DrawGround(SKCanvas canvas, SKPaint atlas, SKPaint plain)
    {
        _ways?.Draw(canvas, plain);
        _glows?.Draw(canvas, atlas);
    }

    public override void Draw(SKCanvas canvas, SKPaint atlas, SKPaint plain) => _badges?.Draw(canvas, atlas);

    protected override bool NeedsItems(MapFrame before, MapFrame now) =>
        base.NeedsItems(before, now) || before.Live.Kills != now.Live.Kills || before.Live.Camps != now.Live.Camps || before.Live.Gangs != now.Live.Gangs || before.Lens.Kind != now.Lens.Kind;

    protected override void MakeItems(MapFrame frame, SpriteAtlas atlas)
    {
        var (ways, glows, badges) = Items(frame.Geometry, frame.Theme, atlas, frame.Live, frame.Lens.Kind != LensKind.Intel);
        (_ways, _glows, _badges) = (new LineMesh(ways), new SpriteMesh(glows), new SpriteMesh(badges));
    }

    protected override void Build(MapFrame frame, bool snap)
    {
        _ways!.Build(frame.Camera.Scale, frame.PixelScale);
        _glows!.Build(frame.Camera.Scale, frame.PixelScale, snap: false, resting: snap);
        _badges!.Build(frame.Camera.Scale, frame.PixelScale, snap, resting: snap);
    }

    protected override void DisposeMeshes()
    {
        _ways?.Dispose();
        _glows?.Dispose();
        _badges?.Dispose();
    }

    private static string CountText(int count) => count > MapGeometry.LargestCount ? $"{MapGeometry.LargestCount}+" : $"{Math.Max(count, 1)}";

    /// <summary>Where the line from the middle of a box in some direction leaves it, and a bit further.</summary>
    private static SKPoint AtEdge(SKRect box, SKPoint direction, float further)
    {
        float length = Math.Max(direction.Length, 1e-6f), x = direction.X / length, y = direction.Y / length;
        float reach = Math.Min(Math.Abs(x) < 0.01f ? float.MaxValue : box.Width / 2 / Math.Abs(x), Math.Abs(y) < 0.01f ? float.MaxValue : box.Height / 2 / Math.Abs(y)) + further;
        return new SKPoint(x * reach, y * reach);
    }
}

/// <summary>The player's own marks: a flag in their colour at the bottom right of a system, at every level.</summary>
internal sealed class BookmarkLayer : MapLayer
{
    private SpriteMesh? _flags;

    public static Sprite[] Items(MapGeometry geometry, SpriteAtlas atlas, LiveMarks live) =>
    [
        .. live.Bookmarks.Select(mark => (System: geometry.Scene.IndexOf(mark.System), mark.Colour)).Where(mark => mark.System >= 0)
            .SelectMany(mark => geometry.Bodies(mark.System).Select(body => new Sprite(
                geometry.Layout.Points[mark.System], geometry.FlagBox(mark.System, body.Box), atlas.Shape(SpriteAtlas.Shapes.Flag), mark.Colour, body.From, body.Until))),
    ];

    public override void Draw(SKCanvas canvas, SKPaint atlas, SKPaint plain) => _flags?.Draw(canvas, atlas);

    protected override bool NeedsItems(MapFrame before, MapFrame now) => base.NeedsItems(before, now) || before.Live.Bookmarks != now.Live.Bookmarks;

    protected override void MakeItems(MapFrame frame, SpriteAtlas atlas) => _flags = new SpriteMesh(Items(frame.Geometry, atlas, frame.Live));

    protected override void Build(MapFrame frame, bool snap) => _flags!.Build(frame.Camera.Scale, frame.PixelScale, snap, resting: snap);

    protected override void DisposeMeshes() => _flags?.Dispose();
}
