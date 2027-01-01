using SkiaSharp;

namespace SMTx.Map;

/// <summary>
/// Kills on the left of a system, away from its name, in a square badge to contrast with the round one for hostiles. A crosshair on a gate for a gatecamp. A
/// line along a gang's path, stronger where it was last seen, with the gang's size on the left of that system.
/// </summary>
internal sealed class KillLayer : MapLayer
{
    private const float GlowReachOfDot = 7;
    private SpriteMesh? _glows, _camps, _badges;
    private LineMesh? _ways;

    /// <param name="showCounts">Off when each system's value is already the number of kills.</param>
    public static (Line[] Ways, Sprite[] Glows, Sprite[] Camps, Sprite[] Badges) Items(
        MapGeometry geometry, MapTheme theme, SpriteAtlas atlas, LiveMarks live, TravelMarks travel, bool showCounts)
    {
        var points = geometry.Layout.Points;
        var ways = new List<Line>();
        var glows = new List<Sprite>();
        var camps = new List<Sprite>();
        var badges = new List<Sprite>();
        foreach (var mark in live.Kills)
        {
            if (geometry.Scene.IndexOf(mark.System) is not (>= 0 and var system))
            {
                continue;
            }

            // When zoomed out there is no room for numbers, but a glow still shows where something is happening.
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
                AddBadge(points[system], geometry.KillBox(system, body.Box), body, SpriteAtlas.Shapes.KillBadge, text, MapTheme.TextOn(theme.Kill), fromRight: true);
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
                    var place = points[system];
                    camps.AddRange(geometry.CampBoxes(system, body with { From = Math.Max(body.From, wide) }, points[gate] - points[system])
                        .Select(mark => new Sprite(place, mark.Box, atlas.Shape(SpriteAtlas.Shapes.Camp), theme.Hostile, mark.From, mark.Until)));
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
                int signs = travel.Gateways.Distinct().Count(gateway => geometry.Scene.IndexOf(gateway.System) == last);
                foreach (var body in new[] { geometry.Pills[last], geometry.Cards[last] })
                {
                    AddBadge(points[last], geometry.GangBox(last, body.Box, signs), body, SpriteAtlas.Shapes.HollowKillBadge, CountText(gang.Pilots), MapTheme.Mix(theme.Kill, SKColors.White, 0.4f), fromRight: true);
                }
            }
        }

        return ([.. ways], [.. glows], [.. camps], [.. badges]);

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

    public override void DrawBackground(SKCanvas canvas, SKPaint atlas, SKPaint plain)
    {
        _ways?.Draw(canvas, plain);
        _glows?.Draw(canvas, atlas);
    }

    public override void DrawUnderNames(SKCanvas canvas, SKPaint atlas) => _camps?.Draw(canvas, atlas);

    public override void Draw(SKCanvas canvas, SKPaint atlas, SKPaint plain) => _badges?.Draw(canvas, atlas);

    protected override bool NeedsItems(MapFrame before, MapFrame now) =>
        base.NeedsItems(before, now) || before.Live.Kills != now.Live.Kills || before.Live.Camps != now.Live.Camps || before.Live.Gangs != now.Live.Gangs || before.MapValues.Kind != now.MapValues.Kind
        || before.Travel.Gateways != now.Travel.Gateways;

    protected override void MakeItems(MapFrame frame, SpriteAtlas atlas)
    {
        var (ways, glows, camps, badges) = Items(frame.Geometry, frame.Theme, atlas, frame.Live, frame.Travel, frame.MapValues.Kind != ValueKind.Intel);
        (_ways, _glows, _camps, _badges) = (new LineMesh(ways), new SpriteMesh(glows), new SpriteMesh(camps), new SpriteMesh(badges));
    }

    protected override void Build(MapFrame frame, bool snap)
    {
        _ways!.Build(frame.Camera.Scale, frame.PixelScale);
        _glows!.Build(frame.Camera.Scale, frame.PixelScale, snap: false, resting: snap);
        _camps!.Build(frame.Camera.Scale, frame.PixelScale, snap, resting: snap);
        _badges!.Build(frame.Camera.Scale, frame.PixelScale, snap, resting: snap);
    }

    protected override void DisposeMeshes()
    {
        _ways?.Dispose();
        _glows?.Dispose();
        _camps?.Dispose();
        _badges?.Dispose();
    }

    private static string CountText(int count) => count > MapGeometry.LargestCount ? $"{MapGeometry.LargestCount}+" : $"{Math.Max(count, 1)}";
}

/// <summary>
/// The player's own marks: a flag in their chosen colour on the right of a system, clear of its name, at every level. Next to it, a house and a clone for
/// their characters.
/// </summary>
internal sealed class BookmarkLayer : MapLayer
{
    private SpriteMesh? _flags;

    public static Sprite[] Items(MapGeometry geometry, MapTheme theme, SpriteAtlas atlas, LiveMarks live) =>
    [
        .. live.Bookmarks.Select(mark => (mark.System, Shape: SpriteAtlas.Shapes.Flag, mark.Colour))
            .Concat(live.Clones.OrderByDescending(mark => mark.IsHome).Select(mark => (mark.System, Shape: mark.IsHome ? SpriteAtlas.Shapes.Home : SpriteAtlas.Shapes.Clone, Colour: theme.Character)))
            .GroupBy(mark => geometry.Scene.IndexOf(mark.System)).Where(here => here.Key >= 0)
            .SelectMany(here => here.SelectMany((mark, place) => geometry.Bodies(here.Key).Select(body => new Sprite(
                geometry.Layout.Points[here.Key], geometry.FlagBox(here.Key, body.Box, place), atlas.Shape(mark.Shape), mark.Colour, body.From, body.Until)))),
    ];

    public override void Draw(SKCanvas canvas, SKPaint atlas, SKPaint plain) => _flags?.Draw(canvas, atlas);

    protected override bool NeedsItems(MapFrame before, MapFrame now) => base.NeedsItems(before, now) || before.Live.Bookmarks != now.Live.Bookmarks || before.Live.Clones != now.Live.Clones;

    protected override void MakeItems(MapFrame frame, SpriteAtlas atlas) => _flags = new SpriteMesh(Items(frame.Geometry, frame.Theme, atlas, frame.Live));

    protected override void Build(MapFrame frame, bool snap) => _flags!.Build(frame.Camera.Scale, frame.PixelScale, snap, resting: snap);

    protected override void DisposeMeshes() => _flags?.Dispose();
}
