using SkiaSharp;
using SMTx.Core.Maps;

namespace SMTx.Map.Tests;

public sealed class TravelLayerTests : IDisposable
{
    private static readonly SystemId Jita = new(30000142), Perimeter = new(30000144), Tama = new(30002813), Hidden = new(1);
    private static readonly SKSize View = new(640, 480);
    private readonly MapGeometry _geometry = Shared.Geometry(LayoutKind.Schematic);
    private readonly SpriteAtlas _atlas = SpriteAtlas.Create(Shared.Geometries, MapTheme.Dark, 1);
    private readonly MapNavigator _navigator = new(Shared.Geometries);
    private readonly MapRenderer _renderer = new();
    private readonly SKSurface _surface = SKSurface.Create(new SKImageInfo(640, 480));

    public TravelLayerTests()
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
    public void Stops_have_a_number_at_every_zoom_level()
    {
        var travel = new TravelMarks { Route = [new(Jita, Perimeter, true), new(Perimeter, Tama, false), new(Hidden, Jita, true)], Stops = [Perimeter, Tama, Perimeter, Hidden] };
        var (lines, jumps, pins) = RouteLayer.Items(_geometry, MapTheme.Dark, _atlas, travel);
        Assert.Equal(2, jumps.Length);
        Assert.True(lines.Length > 3); // the connection that is not a gate is dashed
        foreach (float scale in Scales())
        {
            Assert.Equal(4, pins.Count(sprite => scale >= sprite.From && scale < sprite.Until)); // a pin and its number for each of two systems
        }
    }

    [Fact]
    public void A_bridge_that_is_off_looks_different_without_its_colour()
    {
        int on = BridgeLayer.Items(_geometry, MapTheme.Dark, _atlas, new TravelMarks { Bridges = [new(Jita, Tama, false)] }).Lines.Length;
        var (lines, running, _) = BridgeLayer.Items(_geometry, MapTheme.Dark, _atlas, new TravelMarks { Bridges = [new(Jita, Tama, true), new(Jita, Hidden, false)] });
        Assert.InRange(lines.Length, 1, on - 1);
        Assert.Empty(running);
    }

    [Fact]
    public void Signs_of_one_system_stand_side_by_side()
    {
        var signs = BridgeLayer.Items(_geometry, MapTheme.Dark, _atlas, new TravelMarks { Gateways = [new(Jita, GatewayKind.Thera), new(Jita, GatewayKind.Cyno), new(Hidden, GatewayKind.Turnur)] }).Signs;
        float scale = DetailLevels.StartOf(DetailLevel.Region, _geometry.Layout) * 1.1f;
        var here = signs.Where(sprite => scale >= sprite.From && scale < sprite.Until).ToList();
        Assert.Equal(2, here.Count);
        Assert.False(here[0].Box.IntersectsWith(here[1].Box));
        Assert.NotEqual(here[0].Picture, here[1].Picture);
    }

    [Fact]
    public void Reach_is_marked_in_both_layouts_and_where_it_starts_looks_different()
    {
        var travel = new TravelMarks { Reach = [new(Tama, true), new(Perimeter, false)], Origins = [Jita] };
        foreach (var kind in Enum.GetValues<LayoutKind>())
        {
            var frames = ReachLayer.Items(Shared.Geometry(kind), MapTheme.Dark, _atlas, travel);
            Assert.Equal(9, frames.Length);
            Assert.NotEqual(frames[0].Picture, frames[^3].Picture);
            Assert.True(frames[3].Tint.Alpha < frames[0].Tint.Alpha);
        }
    }

    [Fact]
    public void Planned_jumps_are_lines_between_framed_systems()
    {
        var travel = new TravelMarks { Jumps = [Tama, Perimeter, Hidden, Jita] };
        Assert.NotEmpty(ReachLayer.Lines(_geometry, MapTheme.Dark, travel));
        Assert.Equal(9, ReachLayer.Items(_geometry, MapTheme.Dark, _atlas, travel).Length);
        byte[] empty = Draw();
        _navigator.Travel = travel;
        Assert.NotEqual(empty, Draw());
    }

    [Fact]
    public void What_could_take_the_place_of_a_stop_has_corners_of_its_own()
    {
        var travel = new TravelMarks { Jumps = [Tama, Jita], Others = [Perimeter], Reach = [new(Perimeter, true)] };
        var frames = ReachLayer.Items(_geometry, MapTheme.Dark, _atlas, travel);
        Assert.Equal(9, frames.Length); // the jump range is not drawn over it
        Assert.Equal((MapTheme.Dark.Route, MapTheme.Dark.Reach), (frames[0].Tint, frames[^1].Tint));
        Assert.NotEqual(frames[0].Picture, frames[^3].Picture);
        _navigator.Travel = travel with { Others = [] };
        byte[] before = Draw();
        _navigator.Travel = travel;
        Assert.NotEqual(before, Draw());
    }

    [Fact]
    public void Planned_jumps_are_numbered_except_for_the_start_and_where_the_route_has_a_pin()
    {
        var (_, _, pins) = RouteLayer.Items(_geometry, MapTheme.Dark, _atlas, new TravelMarks { Jumps = [Tama, Jita, Perimeter] });
        Assert.DoesNotContain(pins, pin => pin.Tint == MapTheme.Dark.Route);
        int both = pins.Count(pin => pin.Tint == MapTheme.Dark.Reach);
        Assert.True(both > 0);
        (_, _, pins) = RouteLayer.Items(_geometry, MapTheme.Dark, _atlas, new TravelMarks { Jumps = [Tama, Jita, Perimeter], Stops = [Jita] });
        Assert.Equal(both, pins.Count(pin => pin.Tint == MapTheme.Dark.Reach) + pins.Count(pin => pin.Tint == MapTheme.Dark.Route));
        Assert.Contains(pins, pin => pin.Tint == MapTheme.Dark.Route);
    }

    [Fact]
    public void The_route_is_seen_with_every_value_and_its_dots_move()
    {
        // Close enough to see the gate between the two boxes, whatever the font.
        _navigator.ZoomBy(2, new(View.Width / 2, View.Height / 2));
        _navigator.Advance(TimeSpan.Zero);
        _navigator.Advance(TimeSpan.FromSeconds(1));
        byte[] empty = Draw();
        _navigator.Travel = new TravelMarks { Route = [new(Jita, Perimeter, true)], Stops = [Perimeter], MovesRoute = true };
        byte[] first = Draw(0.2f);
        Assert.NotEqual(empty, first);
        Assert.Equal(first, Draw(0.2f));
        Assert.NotEqual(first, Draw(0.7f));
        foreach (var valueKind in Enum.GetValues<ValueKind>())
        {
            _navigator.MapValues = new MapValues(valueKind, [], [], []);
            Assert.NotEqual(Draw(0.2f), Draw(0.7f));
        }

        _navigator.Travel = TravelMarks.None;
        _navigator.MapValues = MapValues.Security;
        Assert.Equal(empty, Draw());
    }

    private IEnumerable<float> Scales() => new[] { 0.0001f, 0.3f, 1, 3, 100 }.Select(times => times * DetailLevels.StartOf(DetailLevel.Region, _geometry.Layout));

    private byte[] Draw(float phase = 0)
    {
        _surface.Canvas.Clear();
        _renderer.Draw(_surface.Canvas, null, _navigator.CreateFrame(MapTheme.Dark, 1, phase), View);
        using var image = _surface.Snapshot();
        using var pixels = image.PeekPixels() ?? throw new InvalidOperationException();
        return pixels.GetPixelSpan().ToArray();
    }
}
