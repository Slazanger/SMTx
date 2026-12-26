using SkiaSharp;
using SMTx.Core.Intel;
using SMTx.Core.Maps;

namespace SMTx.Map.Tests;

public sealed class LiveLayerTests : IDisposable
{
    private static readonly SystemId Jita = new(30000142), Perimeter = new(30000144), Hidden = new(1);
    private static readonly SKSize View = new(640, 480);
    private readonly MapGeometry _geometry = Shared.Geometry(LayoutKind.Schematic);
    private readonly SpriteAtlas _atlas = SpriteAtlas.Create(Shared.Geometries, MapTheme.Dark, 1);
    private readonly MapNavigator _navigator = new(Shared.Geometries);
    private readonly MapRenderer _renderer = new();
    private readonly SKSurface _surface = SKSurface.Create(new SKImageInfo(640, 480));

    public LiveLayerTests()
    {
        _navigator.Resize(View);
        _navigator.ShowRegion(new(10000002), animate: false);
    }

    public void Dispose()
    {
        _renderer.Dispose();
        _surface.Dispose();
        _atlas.Dispose();
    }

    [Fact]
    public void A_report_shows_at_every_zoom_level_and_exactly_once()
    {
        var (glows, badges) = IntelLayer.Items(_geometry, MapTheme.Dark, _atlas, Hostiles(new HostileMark(Jita, IntelAge.Fresh, 3)));

        foreach (float scale in new[] { 0.0001f, 0.3f, 1, 3, 100 }.Select(times => times * DetailLevels.StartOf(DetailLevel.Region, _geometry.Layout)))
        {
            Assert.Single(glows, sprite => scale >= sprite.From && scale < sprite.Until);
            Assert.Equal(2, badges.Count(sprite => scale >= sprite.From && scale < sprite.Until)); // the badge and its number
        }
    }

    [Fact]
    public void Age_shows_in_the_shape_not_only_in_the_colour()
    {
        var pictures = Enum.GetValues<IntelAge>().Select(age =>
        {
            var (glows, badges) = IntelLayer.Items(_geometry, MapTheme.Dark, _atlas, Hostiles(new HostileMark(Jita, age)));
            return (Glow: glows.Length > 0 ? glows[0].Tint.Alpha : (byte)0, badges[0].Picture);
        }).ToList();

        Assert.True(pictures[0].Glow > pictures[1].Glow && pictures[1].Glow > 0 && pictures[2].Glow == 0);
        Assert.Equal(pictures[0].Picture, pictures[1].Picture);
        Assert.NotEqual(pictures[0].Picture, pictures[2].Picture);
    }

    [Fact]
    public void Clear_has_a_mark_of_its_own_that_goes_away_first()
    {
        var (glows, badges) = IntelLayer.Items(_geometry, MapTheme.Dark, _atlas, Hostiles(new HostileMark(Jita, IntelAge.Stale, IsClear: true)));
        Assert.Empty(glows);
        Assert.All(badges, badge => Assert.Equal((_atlas.Shape(SpriteAtlas.Shapes.ClearBadge), MapTheme.Dark.Clear), (badge.Picture, badge.Tint)));
        Assert.Empty(IntelLayer.Items(_geometry, MapTheme.Dark, _atlas, Hostiles(new HostileMark(Jita, IntelAge.Historic, IsClear: true))).Badges);
    }

    [Fact]
    public void Systems_that_are_not_on_the_map_are_left_out() =>
        Assert.Empty(IntelLayer.Items(_geometry, MapTheme.Dark, _atlas, Hostiles(new HostileMark(Hidden, IntelAge.Fresh))).Badges);

    [Theory]
    [InlineData(null, false, "!")]
    [InlineData(1, false, "1")]
    [InlineData(99, false, "99")]
    [InlineData(100, false, "99+")]
    [InlineData(5, true, "?")]
    public void The_badge_says_how_many_or_what_is_not_known(int? count, bool guess, string text) =>
        Assert.Equal(text, IntelLayer.TextOf(new HostileMark(Jita, IntelAge.Fresh, count, IsGuess: guess)));

    [Fact]
    public void The_badge_rarely_covers_a_name()
    {
        float scale = DetailLevels.StartOf(DetailLevel.Region, _geometry.Layout) * 1.6f;
        int[] all = [.. Enumerable.Range(0, _geometry.Names.Length).Where(i => _geometry.Names[i].IsShownAt(scale))];
        Assert.DoesNotContain(all, i => Covers(i, i));

        // The map uses the font of the system. Those of Linux are wider: 11% on Ubuntu, 4% on Windows.
        Assert.InRange(all.Count(i => all.Any(j => Covers(j, i))), 0, all.Length / (OperatingSystem.IsWindows() ? 20 : 8));

        bool Covers(int badgeOf, int nameOf)
        {
            // Text does not fill the height of its box.
            var (badge, name) = (_geometry.BadgeBox(badgeOf, _geometry.Pills[badgeOf].Box), _geometry.Names[nameOf].Box);
            name.Inflate(0, -3.5f);
            var away = _geometry.Layout.Points[badgeOf] - _geometry.Layout.Points[nameOf];
            badge.Offset(away.X * scale, away.Y * scale);
            return badge.IntersectsWith(name);
        }
    }

    [Fact]
    public void The_danger_zone_covers_its_systems_and_the_gates_between_them()
    {
        var (gates, places) = DangerLayer.Items(_geometry, MapTheme.Dark, _atlas, LiveMarks.None with { Danger = [Jita, Perimeter] });
        Assert.Single(gates);
        Assert.Equal(6, places.Length); // three zoom levels each
    }

    [Fact]
    public void The_danger_zone_has_one_line_around_all_of_it()
    {
        int jita = Shared.Scene.IndexOf(Jita);
        var corners = _geometry.Areas[jita];
        var next = Shared.Scene.Systems[corners.First(corner => corner.Beyond >= 0).Beyond].Id;
        Assert.Equal(corners.Length, Lines(Jita));
        Assert.Equal(Lines(Jita) + Lines(next) - 2, Lines(Jita, next)); // none between the two
        Assert.Equal(0, Lines());

        int Lines(params SystemId[] zone) => DangerLayer.Filled(_geometry, MapTheme.Dark, LiveMarks.None with { Danger = [.. zone] }).Outline.Length;
    }

    [Fact]
    public void Gates_join_only_the_separate_parts_of_the_danger_zone()
    {
        var gates = Shared.Scene.Gates.Where(gate => gate.Kind == GateKind.WithinConstellation).ToList();
        var near = gates.First(gate => Touch(gate));
        var apart = gates.First(gate => !Touch(gate));
        Assert.Empty(Links(near));
        Assert.Single(Links(apart));

        bool Touch(SceneGate gate) => _geometry.Areas[gate.A].Any(corner => corner.Beyond == gate.B);
        Line[] Links(SceneGate gate) => DangerLayer.Filled(_geometry, MapTheme.Dark, LiveMarks.None with { Danger = [Shared.Scene.Systems[gate.A].Id, Shared.Scene.Systems[gate.B].Id] }).Links;
    }

    [Theory]
    [InlineData(LayoutKind.Schematic, false, true)]
    [InlineData(LayoutKind.Schematic, true, false)]
    [InlineData(LayoutKind.Geographic, false, false)]
    public void The_danger_zone_is_an_area_in_the_schematic_layout_but_never_over_a_game(LayoutKind layout, bool seeThrough, bool isArea)
    {
        using var renderer = new MapRenderer();
        using var bitmap = new SKBitmap(640, 480);
        using var canvas = new SKCanvas(bitmap);
        int jita = Shared.Scene.IndexOf(Jita);

        // Half way to a corner of the area, zoomed in so far that this is well away from the card.
        var corner = _geometry.Areas[jita][0].Place - _geometry.Layout.Points[jita];
        var camera = new MapCamera(Shared.Geometry(layout).Layout.Points[jita] + new SKPoint(corner.X / 2, corner.Y / 2), 1000 / _geometry.Layout.Spacing);
        var frame = new MapFrame(Shared.Geometries, layout, MapTheme.Dark, camera, 1) { IsSeeThrough = seeThrough };
        renderer.Draw(canvas, null, frame, new SKSize(640, 480));
        var before = bitmap.GetPixel(320, 240);
        canvas.Clear();
        renderer.Draw(canvas, null, frame with { Live = LiveMarks.None with { Danger = [Jita] } }, new SKSize(640, 480));
        Assert.Equal(isArea, bitmap.GetPixel(320, 240) != before);
    }

    [Fact]
    public void News_rebuild_only_the_layer_they_belong_to()
    {
        Draw();
        _navigator.Live = _navigator.Live with { Hostiles = [new(Jita, IntelAge.Fresh)] };
        Draw();
        Assert.Equal([nameof(IntelLayer)], Remade(2));
        _navigator.Live = _navigator.Live with { Characters = [new(Jita, "Example Capsuleer", IsActive: true, HasWarning: true), new(Jita, "Second Example")] };
        Draw();
        Assert.Equal([nameof(CharacterLayer), nameof(IntelLayer)], Remade(2));
        _navigator.Live = _navigator.Live with { Danger = [Jita, Perimeter] };
        Draw();
        Assert.Equal([nameof(DangerLayer), nameof(CharacterLayer), nameof(IntelLayer)], Remade(2));

        IEnumerable<string> Remade(int times) => _renderer.Layers.Where(layer => layer.ItemsMade == times).Select(layer => layer.GetType().Name);
    }

    [Fact]
    public void The_fleet_has_its_own_colour_beside_the_players_characters()
    {
        _navigator.Live = LiveMarks.None with { Characters = [new(Jita, "Example Capsuleer")], Fleet = [new(Jita, "Fleet (2)", "Example One\nExample Two"), new(Perimeter, "Fleet (1)", "Example Three")] };
        Draw();
        using var image = _surface.Snapshot();
        using var pixels = image.PeekPixels();
        var seen = new HashSet<SKColor>();
        for (int y = 0; y < image.Height; y++)
        {
            for (int x = 0; x < image.Width; x++)
            {
                seen.Add(pixels.GetPixelColor(x, y));
            }
        }

        Assert.Contains(MapTheme.Dark.Fleet, seen);
        Assert.Contains(MapTheme.Dark.Character, seen);
    }

    [Fact]
    public void Hostiles_are_drawn_over_everything_else()
    {
        _navigator.Live = new([new(Jita, IntelAge.Fresh)], [new(Perimeter, "A very long name of an example capsuleer")], []);
        Draw();
        using var image = _surface.Snapshot();
        using var pixels = image.PeekPixels();
        var at = _navigator.Camera.ToView(_geometry.Layout.Points[Shared.Scene.IndexOf(Jita)], View);
        var badge = _geometry.BadgeBox(Shared.Scene.IndexOf(Jita), _geometry.BodyAt(Shared.Scene.IndexOf(Jita), _navigator.Camera.Scale));

        Assert.Equal(MapTheme.Dark.Hostile, pixels.GetPixelColor((int)(at.X + badge.Left + 4), (int)(at.Y + badge.MidY)));
    }

    [Fact]
    public void Following_ends_when_the_player_looks_somewhere_else()
    {
        _navigator.IsFollowing = true;
        _navigator.Follow(Perimeter);
        _navigator.Advance(TimeSpan.Zero);
        _navigator.Advance(TimeSpan.FromSeconds(1));
        Assert.Equal(_geometry.Layout.Points[Shared.Scene.IndexOf(Perimeter)], _navigator.Camera.Centre);
        Assert.Null(_navigator.Selected);
        _navigator.ZoomBy(1.2f, new(10, 10));
        Assert.True(_navigator.IsFollowing);

        foreach (var elsewhere in new Action[] { () => _navigator.PanBy(5, 5), () => _navigator.ShowRegion(new(10000043)), () => _navigator.ShowSystem(Jita), () => _navigator.ShowAll() })
        {
            _navigator.IsFollowing = true;
            elsewhere();
            Assert.False(_navigator.IsFollowing);
        }
    }

    [Fact]
    public void Following_outlives_the_first_look_at_the_map()
    {
        var map = new MapNavigator(Shared.Geometries) { IsFollowing = true };
        map.Resize(View);
        Assert.True(map.IsFollowing);
    }

    private static LiveMarks Hostiles(params HostileMark[] marks) => LiveMarks.None with { Hostiles = [.. marks] };

    private void Draw() => _renderer.Draw(_surface.Canvas, null, _navigator.CreateFrame(MapTheme.Dark, 1), View);
}
