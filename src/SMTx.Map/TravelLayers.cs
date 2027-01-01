using SkiaSharp;
using SMTx.Core.Maps;

namespace SMTx.Map;

/// <summary>Dots that run along lines to show the direction of travel. Drawn one by one, because they move in every frame and there are only a few.</summary>
internal sealed class RunningDots : IDisposable
{
    private readonly SKPaint _paint = new() { IsAntialias = true };
    private SKPoint[] _from = [], _to = [];

    public void Set(IReadOnlyList<Line> lines, SKColor colour) => (_from, _to, _paint.Color) = ([.. lines.Select(line => line.A)], [.. lines.Select(line => line.B)], colour);

    /// <param name="phase">How far the dots are along each line, from 0 to 1.</param>
    public void Draw(SKCanvas canvas, MapFrame frame, float phase, float radius)
    {
        float place = frame.Camera.Scale * frame.PixelScale;
        for (int i = 0; i < _from.Length; i++)
        {
            SKPoint a = _from[i], b = _to[i];
            canvas.DrawCircle((a.X + ((b.X - a.X) * phase)) * place, (a.Y + ((b.Y - a.Y) * phase)) * place, radius * frame.PixelScale, _paint);
        }
    }

    public void Dispose() => _paint.Dispose();
}

/// <summary>
/// The route: a strong line, dashed where it does not use a stargate, and a numbered pin above each stop and each planned jump. Shown at every zoom level.
/// </summary>
internal sealed class RouteLayer : MapLayer
{
    private readonly RunningDots _dots = new();
    private LineMesh? _lines;
    private SpriteMesh? _pins;

    public static (Line[] Lines, Line[] Jumps, Sprite[] Pins) Items(MapGeometry geometry, MapTheme theme, SpriteAtlas atlas, TravelMarks travel)
    {
        var points = geometry.Layout.Points;
        var lines = new List<Line>();
        var jumps = new List<Line>();
        foreach (var jump in travel.Route)
        {
            int from = geometry.Scene.IndexOf(jump.From), to = geometry.Scene.IndexOf(jump.To);
            if (from < 0 || to < 0)
            {
                continue;
            }

            jumps.Add(new Line(points[from], points[to], theme.Route, 3));
            if (jump.IsGate)
            {
                lines.Add(jumps[^1]);
            }
            else
            {
                Dashes.Add(lines, points[from], points[to], theme.Route, geometry.Layout.Spacing / 5, 3);
            }
        }

        var pins = new List<Sprite>();
        var numbers = travel.Stops.Select((stop, index) => (System: geometry.Scene.IndexOf(stop), Number: index + 1)).Where(stop => stop.System >= 0);

        // A system that the route passes through twice shows the number of the next visit.
        var taken = numbers.DistinctBy(stop => stop.System).Reverse().ToList();
        taken.ForEach(stop => Pin(stop.System, stop.Number, theme.Route));

        // A ship's jumps are numbered in the same way, except where the route already has a pin. The start has none.
        var there = taken.Select(stop => stop.System).ToHashSet();
        foreach (var (system, number) in travel.Jumps.Select((stop, index) => (System: geometry.Scene.IndexOf(stop), Number: index)).Skip(1).Where(stop => stop.System >= 0 && !there.Contains(stop.System)).DistinctBy(stop => stop.System))
        {
            Pin(system, number, theme.Reach);
        }

        return ([.. lines], [.. jumps], [.. pins]);

        void Pin(int system, int number, SKColor colour)
        {
            string text = number > MapGeometry.LargestCount ? $"{MapGeometry.LargestCount}+" : $"{number}";
            var size = geometry.Text.Measure(text, TextStyle.Value);
            foreach (var body in geometry.Bodies(system))
            {
                var box = geometry.PinBox(system, body.Box);
                pins.Add(new Sprite(geometry.Layout.Points[system], box, atlas.Shape(SpriteAtlas.Shapes.Pin), colour, body.From, body.Until));
                var head = SKRect.Create(box.Left, box.Top, box.Width, box.Height * 0.8f);
                pins.Add(TextSprite(atlas, geometry.Layout.Points[system], Around(head, size), text, TextStyle.Value, SKColors.White, body.From, body.Until) with { Tint = MapTheme.TextOn(colour) });
            }
        }
    }

    public override void DrawBackground(SKCanvas canvas, SKPaint atlas, SKPaint plain) => _lines?.Draw(canvas, plain);

    public override void DrawMotion(SKCanvas canvas, MapFrame frame)
    {
        if (frame.Travel.MovesRoute)
        {
            _dots.Draw(canvas, frame, frame.Phase, 3.5f);
        }
    }

    public override void Draw(SKCanvas canvas, SKPaint atlas, SKPaint plain) => _pins?.Draw(canvas, atlas);

    public override void Dispose()
    {
        base.Dispose();
        _dots.Dispose();
    }

    protected override bool NeedsItems(MapFrame before, MapFrame now) => base.NeedsItems(before, now) || before.Travel.Route != now.Travel.Route || before.Travel.Stops != now.Travel.Stops || before.Travel.Jumps != now.Travel.Jumps;

    protected override void MakeItems(MapFrame frame, SpriteAtlas atlas)
    {
        var (lines, jumps, pins) = Items(frame.Geometry, frame.Theme, atlas, frame.Travel);
        (_lines, _pins) = (new LineMesh(lines), new SpriteMesh(pins));
        _dots.Set(jumps, MapTheme.Mix(frame.Theme.Route, MapTheme.TextOn(frame.Theme.Background), 0.75f));
    }

    protected override void Build(MapFrame frame, bool snap)
    {
        _lines!.Build(frame.Camera.Scale, frame.PixelScale);
        _pins!.Build(frame.Camera.Scale, frame.PixelScale, snap, resting: snap);
    }

    protected override void DisposeMeshes()
    {
        _lines?.Dispose();
        _pins?.Dispose();
    }
}

/// <summary>Jump bridges as dashed lines, with longer gaps if they are not to be used, and signs on the left of systems with a wormhole or beacon.</summary>
internal sealed class BridgeLayer : MapLayer
{
    private readonly RunningDots _dots = new();
    private LineMesh? _lines;
    private SpriteMesh? _signs;

    public static (Line[] Lines, Line[] Running, Sprite[] Signs) Items(MapGeometry geometry, MapTheme theme, SpriteAtlas atlas, TravelMarks travel)
    {
        var points = geometry.Layout.Points;
        var lines = new List<Line>();
        var running = new List<Line>();
        foreach (var bridge in travel.Bridges)
        {
            int a = geometry.Scene.IndexOf(bridge.A), b = geometry.Scene.IndexOf(bridge.B);
            if (a < 0 || b < 0)
            {
                continue;
            }

            Dashes.Add(lines, points[a], points[b], bridge.IsOff ? theme.Bridge.WithAlpha(110) : theme.Bridge, geometry.Layout.Spacing / 6, bridge.IsOff ? 1 : 1.6f, bridge.IsOff ? 4 : 2);
            if (!bridge.IsOff)
            {
                running.Add(new Line(points[a], points[b], theme.Bridge, 1));
            }
        }

        var signs = new List<Sprite>();
        float wide = DetailLevels.StartOf(DetailLevel.WideRegion, geometry.Layout);
        foreach (var here in travel.Gateways.Distinct().GroupBy(gateway => geometry.Scene.IndexOf(gateway.System)).Where(group => group.Key >= 0))
        {
            foreach (var (gateway, place) in here.OrderBy(gateway => gateway.Kind).Select((gateway, place) => (gateway, place)))
            {
                foreach (var body in geometry.Bodies(here.Key).Where(body => body.Until > wide))
                {
                    signs.Add(new Sprite(points[here.Key], geometry.SignBox(here.Key, body.Box, place), atlas.Shape(SpriteAtlas.Shapes.Gateway(gateway.Kind)),
                        gateway.Kind == GatewayKind.Cyno ? theme.Reach : theme.Wormhole, Math.Max(body.From, wide), body.Until));
                }
            }
        }

        return ([.. lines], [.. running], [.. signs]);
    }

    public override void DrawBackground(SKCanvas canvas, SKPaint atlas, SKPaint plain) => _lines?.Draw(canvas, plain);

    public override void DrawMotion(SKCanvas canvas, MapFrame frame)
    {
        if (frame.Travel.MovesBridges)
        {
            // Back and forth, because a bridge leads both ways.
            _dots.Draw(canvas, frame, 1 - Math.Abs(1 - (frame.Phase * 2)), 2.5f);
        }
    }

    public override void Draw(SKCanvas canvas, SKPaint atlas, SKPaint plain) => _signs?.Draw(canvas, atlas);

    public override void Dispose()
    {
        base.Dispose();
        _dots.Dispose();
    }

    protected override bool NeedsItems(MapFrame before, MapFrame now) => base.NeedsItems(before, now) || before.Travel.Bridges != now.Travel.Bridges || before.Travel.Gateways != now.Travel.Gateways;

    protected override void MakeItems(MapFrame frame, SpriteAtlas atlas)
    {
        var (lines, running, signs) = Items(frame.Geometry, frame.Theme, atlas, frame.Travel);
        (_lines, _signs) = (new LineMesh(lines), new SpriteMesh(signs));
        _dots.Set(running, frame.Theme.Bridge);
    }

    protected override void Build(MapFrame frame, bool snap)
    {
        _lines!.Build(frame.Camera.Scale, frame.PixelScale);
        _signs!.Build(frame.Camera.Scale, frame.PixelScale, snap, resting: snap);
    }

    protected override void DisposeMeshes()
    {
        _lines?.Dispose();
        _signs?.Dispose();
    }
}

/// <summary>Corners around every system within jump range, and a full frame around the system the range starts from. Never a circle, which would be wrong in
/// most layouts.
/// The planned jumps are dotted lines between full frames. Possible replacements for a jump's system have corners in the route's colour.</summary>
internal sealed class ReachLayer : MapLayer
{
    private const float Space = 4;
    private LineMesh? _lines;
    private SpriteMesh? _frames;

    public static Line[] Lines(MapGeometry geometry, MapTheme theme, TravelMarks travel)
    {
        var lines = new List<Line>();
        var points = geometry.Layout.Points;
        foreach (var (from, to) in travel.Jumps.Zip(travel.Jumps.Skip(1)))
        {
            if (geometry.Scene.IndexOf(from) is >= 0 and var a && geometry.Scene.IndexOf(to) is >= 0 and var b)
            {
                Dashes.Add(lines, points[a], points[b], theme.Reach, geometry.Layout.Spacing / 12, 2.5f);
            }
        }

        return [.. lines];
    }

    public static Sprite[] Items(MapGeometry geometry, MapTheme theme, SpriteAtlas atlas, TravelMarks travel)
    {
        var frames = new List<Sprite>();
        // A system has only one set of corners. Showing the alternatives matters more than showing what is in range.
        var others = travel.Others.ToHashSet();
        foreach (var other in travel.Others)
        {
            Add(other, corners: true, theme.Route);
        }

        foreach (var mark in travel.Reach.Where(mark => !others.Contains(mark.System)))
        {
            Add(mark.System, corners: true, mark.IsShared ? theme.Reach : theme.Reach.WithAlpha(110));
        }

        foreach (var origin in travel.Origins.Concat(travel.Jumps).Distinct())
        {
            Add(origin, corners: false, theme.Reach);
        }

        return [.. frames];

        void Add(SystemId id, bool corners, SKColor colour)
        {
            if (geometry.Scene.IndexOf(id) is not (>= 0 and var system))
            {
                return;
            }

            foreach (var (body, size) in new[] { (geometry.Dots[system], FrameSize.Dot), (geometry.Pills[system], FrameSize.Pill), (geometry.Cards[system], FrameSize.Card) })
            {
                var box = body.Box;
                box.Inflate(Space, Space);
                frames.Add(new Sprite(geometry.Layout.Points[system], box, atlas.Shape(SpriteAtlas.Shapes.Frame(size, corners)), colour, body.From, body.Until));
            }
        }
    }

    public override void DrawBackground(SKCanvas canvas, SKPaint atlas, SKPaint plain)
    {
        _lines?.Draw(canvas, plain);
        _frames?.Draw(canvas, atlas);
    }

    protected override bool NeedsItems(MapFrame before, MapFrame now) => base.NeedsItems(before, now) || before.Travel.Reach != now.Travel.Reach || before.Travel.Origins != now.Travel.Origins || before.Travel.Jumps != now.Travel.Jumps
        || before.Travel.Others != now.Travel.Others;

    protected override void MakeItems(MapFrame frame, SpriteAtlas atlas) =>
        (_lines, _frames) = (new LineMesh(Lines(frame.Geometry, frame.Theme, frame.Travel)), new SpriteMesh(Items(frame.Geometry, frame.Theme, atlas, frame.Travel)));

    protected override void Build(MapFrame frame, bool snap)
    {
        _lines!.Build(frame.Camera.Scale, frame.PixelScale);
        _frames!.Build(frame.Camera.Scale, frame.PixelScale, snap, resting: snap, growth: Math.Max(frame.Geometry.DotGrowth(frame.Camera.Scale), 0.5f));
    }

    protected override void DisposeMeshes()
    {
        _lines?.Dispose();
        _frames?.Dispose();
    }

    /// <summary>The bodies that a frame fits around.</summary>
    internal enum FrameSize
    {
        Dot,
        Pill,
        Card,
    }
}

internal static class Dashes
{
    /// <param name="step">A dash is as long as <paramref name="dash"/>, and a new one starts every time this many dash lengths have passed.</param>
    public static void Add(List<Line> lines, SKPoint a, SKPoint b, SKColor colour, float dash, float width, int step = 2, bool far = false)
    {
        int count = Math.Max((int)(SKPoint.Distance(a, b) / dash) | 1, 1);
        for (int i = 0; i < count; i += step)
        {
            lines.Add(new Line(At(i), At(i + 1), colour, width, far));
        }

        SKPoint At(int part) => new(a.X + ((b.X - a.X) * part / count), a.Y + ((b.Y - a.Y) * part / count));
    }
}
