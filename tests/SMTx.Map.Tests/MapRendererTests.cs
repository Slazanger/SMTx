using System.Runtime.CompilerServices;
using SkiaSharp;
using SMTx.Core.Maps;

namespace SMTx.Map.Tests;

public sealed class MapRendererTests : IDisposable
{
    private static readonly SKSize View = new(640, 480);
    private readonly MapNavigator _navigator = new(Shared.Geometries);
    private readonly MapRenderer _renderer = new();
    private readonly SKSurface _surface = SKSurface.Create(new SKImageInfo(640, 480));

    public MapRendererTests()
    {
        _navigator.Resize(View);
        _navigator.ShowRegion(new(10000002), animate: false);
    }

    [Fact]
    public void The_image_stays_within_what_graphics_cards_take_even_with_the_largest_text_on_the_sharpest_screen()
    {
        using var atlas = SpriteAtlas.Create(new MapGeometrySet(Shared.Scene, new MapText(NameLanguage.Japanese, 2), new MapOptions()), MapTheme.Dark, 2);

        Assert.InRange(atlas.Height, 1, SpriteAtlas.MostHeight);
        Assert.InRange(atlas.PixelScale, 1, 2);
    }

    [Fact]
    public void The_garbage_collector_never_gets_the_shader_because_it_would_free_the_texture_without_a_graphics_context()
    {
        using var atlas = SpriteAtlas.Create(Shared.Geometries, MapTheme.Dark, 1);
        var shader = Make(atlas);

        GC.Collect();
        GC.WaitForPendingFinalizers();

        Assert.True(shader.IsAlive);

        // Not inlined, so that nothing here keeps a reference to the shader.
        [MethodImpl(MethodImplOptions.NoInlining)]
        static WeakReference Make(SpriteAtlas atlas) => new(atlas.CreateShader(null));
    }

    [Fact]
    public void Panning_and_hovering_rebuild_nothing_and_zooming_moves_the_meshes_only()
    {
        Draw();
        Assert.All(_renderer.Layers, layer => Assert.Equal((1, 1), (layer.ItemsMade, layer.Rebuilt)));

        _navigator.PanBy(37, 12);
        _navigator.Hover(5);
        Draw();
        Assert.All(_renderer.Layers, layer => Assert.Equal((1, 1), (layer.ItemsMade, layer.Rebuilt)));

        _navigator.ZoomBy(1.2f, new(10, 10));
        _navigator.Advance(TimeSpan.Zero);
        _navigator.Advance(TimeSpan.FromMilliseconds(20));
        Draw();
        Assert.All(_renderer.Layers, layer => Assert.Equal((1, 2), (layer.ItemsMade, layer.Rebuilt)));
    }

    [Fact]
    public void Systems_are_drawn_in_their_security_colour_where_the_layout_puts_them()
    {
        // In a view this small, the scale for The Forge is just below the one where values appear.
        _navigator.ZoomBy(1.2f, new(View.Width / 2, View.Height / 2));
        _navigator.Advance(TimeSpan.Zero);
        _navigator.Advance(TimeSpan.FromSeconds(5));
        Draw();
        using var image = _surface.Snapshot();
        using var pixels = image.PeekPixels();
        int jita = Shared.Scene.IndexOf(new(30000142));
        var at = _navigator.Camera.ToView(_navigator.Geometry.Layout.Points[jita], View);

        // Above the number, inside the pill.
        var colour = pixels.GetPixelColor((int)at.X, (int)(at.Y - (_navigator.Geometry.PillSize.Height / 2) + 2.5f));

        Assert.Equal(MapTheme.Of(Shared.Scene.Systems[jita].Security, new MapOptions()), colour);
    }

    [Theory]
    [InlineData("0.9")]
    [InlineData("-0.0")]
    [InlineData("12.5k")]
    public void A_value_stays_inside_its_circle(string value)
    {
        var geometry = _navigator.Geometry;
        var text = geometry.Text.Measure(value, TextStyle.Value);
        var box = geometry.ValueBox(text);

        // The corners of the digits, which are not as tall as their line.
        float x = box.Width / 2, y = box.Height * 0.3f;
        Assert.InRange(MathF.Sqrt((x * x) + (y * y)), 0, (geometry.PillSize.Width / 2) - 1.1f);
        Assert.Equal(text.Width / text.Height, box.Width / box.Height, 0.01f);
    }

    [Fact]
    public void Hovering_over_a_system_picks_out_its_gates()
    {
        int jita = Shared.Scene.IndexOf(new(30000142)), perimeter = Shared.Scene.IndexOf(new(30000144));
        var points = _navigator.Geometry.Layout.Points;

        // Close enough to see the gate between the two boxes, whatever the font.
        _navigator.ZoomBy(2, new(View.Width / 2, View.Height / 2));
        _navigator.Advance(TimeSpan.Zero);
        _navigator.Advance(TimeSpan.FromSeconds(1));
        var middle = _navigator.Camera.ToView(new((points[jita].X + points[perimeter].X) / 2, (points[jita].Y + points[perimeter].Y) / 2), View);

        Draw();
        var before = At();
        _navigator.Hover(jita);
        Draw();

        Assert.NotEqual(before, At());

        SKColor At()
        {
            using var image = _surface.Snapshot();
            using var pixels = image.PeekPixels();
            return pixels.GetPixelColor((int)middle.X, (int)middle.Y);
        }
    }

    [Fact]
    public void Gates_that_leave_a_region_are_told_apart()
    {
        var kinds = Shared.Scene.Gates.ToDictionary(g => (Shared.Scene.Systems[g.A].Id.Value, Shared.Scene.Systems[g.B].Id.Value), g => g.Kind);

        Assert.Equal(GateKind.WithinConstellation, kinds[(30000142, 30000144)]); // Jita, Perimeter
        Assert.Equal(GateKind.Jove, kinds.Single(k => k.Key is (30002086, 30100000) or (30100000, 30002086)).Value); // Turnur, Zarzakh
        Assert.Contains(GateKind.BetweenRegions, kinds.Values);
    }

    [Fact]
    public void Selecting_a_system_only_rebuilds_the_constellation_layer()
    {
        Draw();
        _navigator.Select(new(30000142));
        Draw();

        Assert.Equal([nameof(ConstellationLayer)], _renderer.Layers.Where(layer => layer.ItemsMade == 2).Select(layer => layer.GetType().Name));
    }

    [Fact]
    public void Constellation_borders_run_between_constellations_and_only_in_the_schematic_layout()
    {
        var schematic = Shared.Geometry(LayoutKind.Schematic);

        Assert.Empty(Shared.Geometry(LayoutKind.Geographic).Borders);
        Assert.All(schematic.Borders, piece => Assert.NotEqual(piece.Own, piece.Other));

        // Every point on a border is as close to its own constellation as to any other.
        foreach (var piece in schematic.Borders.Where(p => p.Other >= 0).Take(500))
        {
            var middle = new SKPoint((piece.A.X + piece.B.X) / 2, (piece.A.Y + piece.B.Y) / 2);
            Assert.Equal(Nearest(piece.Own), Nearest(piece.Other), schematic.Layout.Spacing * 0.01);

            double Nearest(int constellation) => Enumerable.Range(0, schematic.ConstellationOf.Length)
                .Where(i => schematic.ConstellationOf[i] == constellation).Min(i => SKPoint.Distance(schematic.Layout.Points[i], middle));
        }
    }

    [Fact]
    public void Markers_show_what_the_data_says_and_can_be_turned_off()
    {
        Assert.Equal([MarkerIcon.MarketHub], Shared.Geometry(LayoutKind.Schematic).Icons[Shared.Scene.IndexOf(new(30000142))]);
        var noIce = new MapGeometry(Shared.Scene, LayoutKind.Schematic, Shared.Text, new MapOptions(SystemMarkers.All & ~SystemMarkers.IceBelts));
        Assert.DoesNotContain(noIce.Icons, icons => icons.Contains(MarkerIcon.IceBelt));
        Assert.Contains(noIce.Icons, icons => icons.Contains(MarkerIcon.JoveObservatory));
    }

    [Theory]
    [InlineData(0.9, true, 0xFF2C74E0)]
    [InlineData(0.5, true, 0xFF2C74E0)]
    [InlineData(0.3, true, 0xFFDC6D07)]
    [InlineData(0.3, false, 0xFFCE440F)]
    [InlineData(0.0, false, 0xFF8D3264)]
    [InlineData(-1.0, false, 0xFF1C0A14)]
    [InlineData(-1.0, true, 0xFF8D3264)] // SMT also darkens it here
    public void Security_colours_are_those_of_SMT(double security, bool simple, uint colour) =>
        Assert.Equal(new SKColor(colour), MapTheme.Of(new SecurityStatus(security), new MapOptions(SimpleSecurity: simple)));

    [Fact]
    public void Hidden_regions_are_not_on_the_map() =>
        Assert.Equal(-1, Shared.Scene.IndexOf(Shared.Scene.Data.Systems.First(s => s.Region == new RegionId(10000004)).Id));

    public void Dispose()
    {
        _renderer.Dispose();
        _surface.Dispose();
    }

    private void Draw() => _renderer.Draw(_surface.Canvas, null, _navigator.CreateFrame(MapTheme.Dark, 1), View);
}
