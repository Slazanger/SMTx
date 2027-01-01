using SkiaSharp;
using SMTx.Core.Intel;

namespace SMTx.Map;

/// <summary>
/// The danger zone. In the schematic layout it has an outline, which also shows up on a background of any colour, and thin lines along gates that connect its
/// separate parts. Elsewhere, and over a game, it is the background under its systems and the gates between them. Muted, because a report inside it matters more.
/// </summary>
internal sealed class DangerLayer : MapLayer
{
    private const float Reach = 8, ReachOfDot = 4;
    private const byte Strength = 60, AreaStrength = 20, OutlineStrength = 210, LinkStrength = 130;
    private AreaMesh? _areas;
    private LineMesh? _outline, _gates;
    private SpriteMesh? _places;
    private float _scale;

    /// <summary>The zone as one area. Only for layouts that have areas.</summary>
    public static ((AreaCorner[] Corners, SKColor Colour)[] Areas, Line[] Outline, Line[] Links) Filled(MapGeometry geometry, MapTheme theme, LiveMarks live)
    {
        var inside = live.Danger.Select(geometry.Scene.IndexOf).Where(i => i >= 0).ToHashSet();
        var (area, line) = (theme.DangerZone.WithAlpha(AreaStrength), theme.DangerZone.WithAlpha(OutlineStrength));
        var outline = new List<Line>();
        foreach (int system in inside)
        {
            var corners = geometry.Areas[system];
            for (int k = 0; k < corners.Length; k++)
            {
                if (!inside.Contains(corners[k].Beyond))
                {
                    outline.Add(new Line(corners[k].Place, corners[(k + 1) % corners.Length].Place, line, 1.8f));
                }
            }
        }

        // Systems connected by a gate are often far apart in this layout. Without these lines the zone would fall to pieces.
        var points = geometry.Layout.Points;
        var links = new List<Line>();
        foreach (var gate in geometry.Scene.Gates)
        {
            if (inside.Contains(gate.A) && inside.Contains(gate.B) && !geometry.IsFar(gate) && !geometry.Areas[gate.A].Any(corner => corner.Beyond == gate.B))
            {
                links.Add(new Line(points[gate.A], points[gate.B], theme.DangerZone.WithAlpha(LinkStrength), 1.5f));
            }
        }

        return ([.. inside.SelectMany(system => geometry.AreaPieces[system].Select(piece => (piece, area)))], [.. outline], [.. links]);
    }

    public static (Line[] Gates, Sprite[] Places) Items(MapGeometry geometry, MapTheme theme, SpriteAtlas atlas, LiveMarks live)
    {
        if (live.Danger.IsEmpty)
        {
            return ([], []);
        }

        var inside = live.Danger.Select(geometry.Scene.IndexOf).Where(i => i >= 0).ToHashSet();
        var colour = theme.DangerZone.WithAlpha(Strength);
        var gates = geometry.Scene.Gates.Where(gate => inside.Contains(gate.A) && inside.Contains(gate.B) && !geometry.IsFar(gate))
            .Select(gate => new Line(geometry.Layout.Points[gate.A], geometry.Layout.Points[gate.B], colour, Reach));
        var places = inside.SelectMany(i => geometry.Bodies(i).Select(body =>
        {
            var box = body.Box;
            float reach = body.From > 0 ? Reach : ReachOfDot;
            box.Inflate(reach, reach);
            return new Sprite(geometry.Layout.Points[i], box, atlas.Shape(SpriteAtlas.Shapes.Background), colour, body.From, body.Until);
        }));
        return ([.. gates], [.. places]);
    }

    public override void DrawBackground(SKCanvas canvas, SKPaint atlas, SKPaint plain)
    {
        _areas?.Draw(canvas, plain, _scale);
        _outline?.Draw(canvas, plain);
        _gates?.Draw(canvas, plain);
        _places?.Draw(canvas, atlas);
    }

    protected override bool NeedsItems(MapFrame before, MapFrame now) => base.NeedsItems(before, now) || before.Live.Danger != now.Live.Danger || before.IsSeeThrough != now.IsSeeThrough;

    protected override void MakeItems(MapFrame frame, SpriteAtlas atlas)
    {
        if (frame.Geometry.Areas.Length > 0 && !frame.IsSeeThrough)
        {
            var (areas, outline, links) = Filled(frame.Geometry, frame.Theme, frame.Live);
            (_areas, _outline) = (new AreaMesh(areas), new LineMesh([.. outline, .. links]));
            return;
        }

        var (gates, places) = Items(frame.Geometry, frame.Theme, atlas, frame.Live);
        (_gates, _places) = (new LineMesh(gates), new SpriteMesh(places));
    }

    protected override void Build(MapFrame frame, bool snap)
    {
        _scale = frame.Camera.Scale * frame.PixelScale;
        _outline?.Build(frame.Camera.Scale, frame.PixelScale, growth: frame.Geometry.DotGrowth(frame.Camera.Scale));
        _gates?.Build(frame.Camera.Scale, frame.PixelScale);
        _places?.Build(frame.Camera.Scale, frame.PixelScale, snap: false, resting: snap);
    }

    protected override void DisposeMeshes()
    {
        _areas?.Dispose();
        _outline?.Dispose();
        _gates?.Dispose();
        _places?.Dispose();
        (_areas, _outline, _gates, _places) = (null, null, null, null);
    }
}

/// <summary>
/// Hostiles on the right of a system, at the top where there is room, with a glow behind the badge while the report is recent. The badge is filled at first
/// and hollow once the report is
/// old, so that age does not depend on colour. A tick means that somebody reported the system clear.
/// </summary>
internal sealed class IntelLayer : MapLayer
{
    private const float GlowReach = 15, GlowReachOfDot = 8;
    private SpriteMesh? _glows, _badges;

    public static (Sprite[] Glows, Sprite[] Badges) Items(MapGeometry geometry, MapTheme theme, SpriteAtlas atlas, LiveMarks live)
    {
        var glows = new List<Sprite>();
        var badges = new List<Sprite>();

        // The most recent are drawn last, on top of the others.
        foreach (var mark in live.Hostiles.OrderByDescending(mark => mark.Age).ThenByDescending(mark => mark.IsClear))
        {
            int system = geometry.Scene.IndexOf(mark.System);
            if (system < 0 || (mark.IsClear && mark.Age == IntelAge.Historic))
            {
                continue;
            }

            var place = geometry.Layout.Points[system];
            string text = TextOf(mark);
            foreach (var body in geometry.Bodies(system))
            {
                var box = geometry.BadgeBox(system, body.Box);
                if (mark.IsClear)
                {
                    badges.Add(new Sprite(place, box, atlas.Shape(SpriteAtlas.Shapes.ClearBadge), theme.Clear, body.From, body.Until));
                    continue;
                }

                if (mark.Age != IntelAge.Historic)
                {
                    var glow = body.Box;
                    float reach = body.From > 0 ? GlowReach : GlowReachOfDot;
                    glow.Inflate(reach, reach);
                    glows.Add(new Sprite(place, glow, atlas.Shape(SpriteAtlas.Shapes.Glow), theme.Hostile.WithAlpha(mark.Age == IntelAge.Fresh ? (byte)255 : (byte)110), body.From, body.Until));
                }

                bool hollow = mark.Age == IntelAge.Historic;
                var size = geometry.Text.Measure(text, TextStyle.Value);
                box.Right = Math.Max(box.Right, box.Left + size.Width + 6);
                badges.Add(new Sprite(place, box, atlas.Shape(hollow ? SpriteAtlas.Shapes.HollowBadge : SpriteAtlas.Shapes.Badge), theme.Hostile, body.From, body.Until));
                var textBox = SKRect.Create(box.MidX - (size.Width / 2), box.MidY - (size.Height / 2), size.Width, size.Height);
                badges.Add(TextSprite(atlas, place, textBox, text, TextStyle.Value, SKColors.White, body.From, body.Until) with
                {
                    Tint = hollow ? MapTheme.Mix(theme.Hostile, SKColors.White, 0.35f) : MapTheme.TextOn(theme.Hostile),
                });
            }
        }

        return ([.. glows], [.. badges]);
    }

    /// <summary>The number of hostiles, "!" if nobody gave one, or "?" if the system itself is in doubt.</summary>
    public static string TextOf(HostileMark mark) => mark.IsGuess ? "?" : mark.Count is { } count ? count > MapGeometry.LargestCount ? $"{MapGeometry.LargestCount}+" : $"{count}" : "!";

    public override void DrawBackground(SKCanvas canvas, SKPaint atlas, SKPaint plain) => _glows?.Draw(canvas, atlas);

    public override void Draw(SKCanvas canvas, SKPaint atlas, SKPaint plain) => _badges?.Draw(canvas, atlas);

    protected override bool NeedsItems(MapFrame before, MapFrame now) => base.NeedsItems(before, now) || before.Live.Hostiles != now.Live.Hostiles;

    protected override void MakeItems(MapFrame frame, SpriteAtlas atlas)
    {
        var (glows, badges) = Items(frame.Geometry, frame.Theme, atlas, frame.Live);
        (_glows, _badges) = (new SpriteMesh(glows), new SpriteMesh(badges));
    }

    protected override void Build(MapFrame frame, bool snap)
    {
        _glows!.Build(frame.Camera.Scale, frame.PixelScale, snap: false, resting: snap);
        _badges!.Build(frame.Camera.Scale, frame.PixelScale, snap, resting: snap);
    }

    protected override void DisposeMeshes()
    {
        _glows?.Dispose();
        _badges?.Dispose();
    }
}

/// <summary>
/// The player's characters: an outline around the system, with their names beside it. There are only a few, and their names are not known when the
/// atlas is created, so they are drawn one by one.
/// </summary>
internal sealed class CharacterLayer : MapLayer
{
    private const int MaxNames = 3;
    private readonly List<int> _near = [];
    private const float Space = 4, SmallestRing = 7, Corner = 6;
    private readonly SKPaint _line = new() { IsAntialias = true, Style = SKPaintStyle.Stroke }, _fill = new() { IsAntialias = true };
    private readonly List<Group> _groups = [];
    private SKPath? _warning;
    private SKPathEffect? _dashes;
    private MapTheme _theme = MapTheme.Dark;
    private float _pixel = 1;

    public override void DrawUnderNames(SKCanvas canvas, SKPaint atlas)
    {
        foreach (var group in _groups)
        {
            _line.Color = group.IsFleet ? _theme.Fleet : group.IsOnline ? _theme.Character : _theme.ConstellationName;
            _line.StrokeWidth = (group.IsActive ? 2.5f : 1.5f) * _pixel;
            _line.PathEffect = group.IsOnline ? null : _dashes;
            canvas.DrawRoundRect(group.Ring, Corner * _pixel, Corner * _pixel, _line);
            _line.PathEffect = null;
        }
    }

    public override void Draw(SKCanvas canvas, SKPaint atlas, SKPaint plain)
    {
        foreach (var label in _groups.SelectMany(group => group.Labels).Where(label => label.IsShown))
        {
            DrawLabel(canvas, label);
        }
    }

    public override void Dispose()
    {
        base.Dispose();
        _line.Dispose();
        _fill.Dispose();
    }

    protected override bool NeedsItems(MapFrame before, MapFrame now) => base.NeedsItems(before, now) || before.Live.Characters != now.Live.Characters || before.Live.Fleet != now.Live.Fleet;

    protected override void MakeItems(MapFrame frame, SpriteAtlas atlas)
    {
        (_theme, _pixel) = (frame.Theme, frame.PixelScale);
        _dashes = SKPathEffect.CreateDash([4 * _pixel, 3 * _pixel], 0);
        _warning = SKPath.ParseSvgPathData("M0.5 0.08 L0.98 0.92 H0.02 Z");
        float close = DetailLevels.StartOf(DetailLevel.Close, frame.Geometry.Layout);
        float wide = DetailLevels.StartOf(DetailLevel.WideRegion, frame.Geometry.Layout);
        var fleet = frame.Live.Fleet.Select(mark => (System: frame.Geometry.Scene.IndexOf(mark.System), Mark: mark)).Where(mark => mark.System >= 0).ToDictionary(mark => mark.System, mark => mark.Mark);
        foreach (var here in frame.Live.Characters.GroupBy(character => frame.Geometry.Scene.IndexOf(character.System)).Where(group => group.Key >= 0))
        {
            // The active character and those with a warning come first, because not all of them may fit.
            var all = here.OrderByDescending(c => c.IsActive).ThenByDescending(c => c.HasWarning).ThenByDescending(c => c.IsOnline).ThenBy(c => c.Name, StringComparer.Ordinal).ToList();
            int shown = all.Count > MaxNames ? MaxNames - 1 : all.Count;
            var labels = all.Take(shown).Select(c => MakeLabel(frame, c.Name, c, close, float.PositiveInfinity)).ToList();
            if (all.Count > shown)
            {
                labels.Add(MakeLabel(frame, $"+{all.Count - shown}", new CharacterMark(all[0].System, "", all.Skip(shown).Any(c => c.IsOnline)), close, float.PositiveInfinity));
            }

            // One line for all of them until there is enough room.
            var first = all[0] with { HasWarning = all.Any(c => c.HasWarning) };
            float from = first.IsActive || first.HasWarning ? 0 : wide;
            labels.Add(MakeLabel(frame, all.Count > 1 ? $"{first.Name} +{all.Count - 1}".Trim() : first.Name, first, from, close));
            if (fleet.Remove(here.Key, out var others))
            {
                labels.AddRange(FleetLabels(others));
            }

            _groups.Add(new Group(here.Key, all.Any(c => c.IsActive), all.Any(c => c.IsOnline), [.. labels]));
        }

        foreach (var (system, mark) in fleet)
        {
            _groups.Add(new Group(system, false, true, [.. FleetLabels(mark)]) { IsFleet = true });
        }

        IEnumerable<Label> FleetLabels(FleetMark mark) =>
        [
            .. mark.Lines.Split('\n').Select(line => MakeLabel(frame, line, new CharacterMark(mark.System, line), close, float.PositiveInfinity, isFleet: true)),
            MakeLabel(frame, mark.Short, new CharacterMark(mark.System, mark.Short), wide, close, isFleet: true),
        ];
    }

    protected override void Build(MapFrame frame, bool snap)
    {
        var geometry = frame.Geometry;
        float scale = frame.Camera.Scale;
        foreach (var group in _groups)
        {
            var place = geometry.Layout.Points[group.System];
            var body = geometry.BodyAt(group.System, scale);
            var ring = body;
            float grow = Math.Max(Space, SmallestRing - (body.Width / 2));
            ring.Inflate(grow, grow);
            group.Ring = OnScreen(ring);

            float width = 0, height = 0;
            foreach (var label in group.Labels)
            {
                label.IsShown = scale >= label.From && scale < label.Until && label.Size.Width > 0;
                if (label.IsShown)
                {
                    (width, height) = (Math.Max(width, label.Size.Width), height + label.Size.Height + 1);
                }
            }

            // Switching sides while zooming would make the names jump.
            if (snap)
            {
                group.Side = 0;
                float best = float.PositiveInfinity;
                for (int side = 0; side < 4; side++)
                {
                    float covered = Covered(geometry, group.System, scale, SideBox(geometry, group.System, scale, ring, side, width, height));
                    if (covered < best)
                    {
                        (group.Side, best) = (side, covered);
                    }
                }
            }

            var box = SideBox(geometry, group.System, scale, ring, group.Side, width, height);
            float top = box.Top;
            foreach (var label in group.Labels)
            {
                if (label.IsShown)
                {
                    float left = group.Side switch { 2 => box.Left, 3 => box.Right - label.Size.Width, _ => box.MidX - (label.Size.Width / 2) };
                    label.Box = OnScreen(SKRect.Create(left, top, label.Size.Width, label.Size.Height));
                    top += label.Size.Height + 1;
                }
            }

            SKRect OnScreen(SKRect box)
            {
                float left = ((place.X * scale) + box.Left) * _pixel, top = ((place.Y * scale) + box.Top) * _pixel;
                return SKRect.Create(snap ? MathF.Round(left) : left, snap ? MathF.Round(top) : top, box.Width * _pixel, box.Height * _pixel);
            }
        }
    }

    /// <summary>The space for names above, below, right or left of a system, clear of its own marks.</summary>
    private static SKRect SideBox(MapGeometry geometry, int system, float scale, SKRect ring, int side, float width, float height)
    {
        var body = geometry.BodyAt(system, scale);
        var own = SKRect.Union(ring, geometry.BadgeBox(system, body));
        own.Bottom = Math.Max(own.Bottom, geometry.KillBox(system, body).Bottom);
        if (geometry.Icons[system].Length > 0)
        {
            own.Bottom = Math.Max(own.Bottom, geometry.IconBox(geometry.BodyAt(system, scale), 0, 1).Bottom);
        }

        if (geometry.Names[system].IsShownAt(scale))
        {
            own.Union(geometry.Names[system].Box);
        }

        own.Inflate(2, 2);
        return side switch
        {
            0 => SKRect.Create(-width / 2, own.Top - height, width, height),
            1 => SKRect.Create(-width / 2, own.Bottom, width, height),
            2 => SKRect.Create(own.Right, -height / 2, width, height),
            _ => SKRect.Create(own.Left - width, -height / 2, width, height),
        };
    }

    /// <summary>How much a box at a system would hide of other systems. Hiding a system counts for more than hiding a name.</summary>
    private float Covered(MapGeometry geometry, int system, float scale, SKRect box)
    {
        // On the whole map everything is covered, and checking it all would take time.
        if (scale < DetailLevels.StartOf(DetailLevel.WideRegion, geometry.Layout))
        {
            return 0;
        }

        var place = geometry.Layout.Points[system];
        _near.Clear();
        const float Reach = 150;
        geometry.Layout.Find(new SKRect(
            place.X + ((box.Left - Reach) / scale), place.Y + ((box.Top - Reach) / scale), place.X + ((box.Right + Reach) / scale), place.Y + ((box.Bottom + Reach) / scale)), _near);
        float covered = 0;
        foreach (int other in _near)
        {
            if (other != system)
            {
                var away = geometry.Layout.Points[other] - place;
                covered += 3 * Shared(geometry.BodyAt(other, scale));
                covered += 2 * Shared(geometry.BadgeBox(other, geometry.BodyAt(other, scale)));
                covered += geometry.Names[other].IsShownAt(scale) ? Shared(geometry.Names[other].Box) : 0;

                float Shared(SKRect mark)
                {
                    mark.Offset(away.X * scale, away.Y * scale);
                    return mark.IntersectsWith(box) ? (Math.Min(mark.Right, box.Right) - Math.Max(mark.Left, box.Left)) * (Math.Min(mark.Bottom, box.Bottom) - Math.Max(mark.Top, box.Top)) : 0;
                }
            }
        }

        return covered;
    }

    protected override void DisposeMeshes()
    {
        foreach (var label in _groups.SelectMany(group => group.Labels))
        {
            label.Text.Dispose();
        }

        _groups.Clear();
        _warning?.Dispose();
        _dashes?.Dispose();
    }

    private static Label MakeLabel(MapFrame frame, string text, CharacterMark character, float from, float until, bool isFleet = false)
    {
        // Names can be turned off, but a warning still needs its space.
        bool nothing = text.Length == 0 && !character.HasWarning;
        text = text.Length == 0 ? " " : text;
        var size = frame.Geometry.Text.Measure(text, TextStyle.CardDetail);
        using var font = frame.Geometry.Text.CreateFont(TextStyle.CardDetail, text, frame.PixelScale);
        var metrics = font.Metrics;
        float capitals = metrics.CapHeight > 0 ? metrics.CapHeight : font.Size * 0.7f;
        return new Label(character, SKTextBlob.Create(text, font)!, nothing ? SKSize.Empty : new SKSize(size.Width + 8 + (character.HasWarning ? size.Height + 2 : 0), size.Height + 2), capitals, from, until) { IsFleet = isFleet };
    }

    private void DrawLabel(SKCanvas canvas, Label label)
    {
        var (box, character) = (label.Box, label.Character);
        var colour = label.IsFleet ? _theme.Fleet : character.IsOnline ? _theme.Character : _theme.ConstellationName;
        float corner = 3 * _pixel;
        _fill.Color = character.IsActive ? colour : _theme.Background;
        canvas.DrawRoundRect(box, corner, corner, _fill);
        _line.Color = colour;
        _line.StrokeWidth = _pixel;
        if (label.IsFleet)
        {
            // A bar instead of a frame, so that colour is not the only difference from the player's own characters.
            _fill.Color = colour;
            canvas.DrawRect(box.Left, box.Top, 2 * _pixel, box.Height, _fill);
        }
        else
        {
            canvas.DrawRoundRect(box, corner, corner, _line);
        }

        float left = box.Left + (4 * _pixel);
        if (character.HasWarning)
        {
            float size = box.Height - (3 * _pixel);
            canvas.Save();
            canvas.Translate(left, box.Top + (1.5f * _pixel));
            canvas.Scale(size);
            _fill.Color = _theme.Hostile;
            canvas.DrawPath(_warning!, _fill);
            _fill.Color = MapTheme.TextOn(_theme.Hostile);
            canvas.DrawRect(0.45f, 0.36f, 0.1f, 0.3f, _fill);
            canvas.DrawRect(0.45f, 0.72f, 0.1f, 0.1f, _fill);
            canvas.Restore();
            left += box.Height;
        }

        _fill.Color = character.IsActive ? MapTheme.TextOn(colour) : colour;
        canvas.DrawText(label.Text, left, MathF.Round(box.MidY + (label.Capitals / 2)), _fill);
    }

    private sealed class Group(int system, bool active, bool online, Label[] labels)
    {
        public int System => system;

        public bool IsActive => active;

        public bool IsOnline => online;

        /// <summary>None of these are the player's own characters.</summary>
        public bool IsFleet { get; init; }

        public Label[] Labels => labels;

        public SKRect Ring { get; set; }

        /// <summary>Where the names are: above, below, right or left.</summary>
        public int Side { get; set; }
    }

    private sealed class Label(CharacterMark character, SKTextBlob text, SKSize size, float capitals, float from, float until)
    {
        public CharacterMark Character => character;

        public bool IsFleet { get; init; }

        public SKTextBlob Text => text;

        /// <summary>In device-independent pixels.</summary>
        public SKSize Size => size;

        public float Capitals => capitals;

        public float From => from;

        public float Until => until;

        public bool IsShown { get; set; }

        public SKRect Box { get; set; }
    }
}
