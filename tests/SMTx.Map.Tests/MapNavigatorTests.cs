using SkiaSharp;
using SMTx.Core.Maps;

namespace SMTx.Map.Tests;

public sealed class MapNavigatorTests
{
    private static readonly SystemId Jita = new(30000142);
    private static readonly RegionId TheForge = new(10000002);
    private readonly MapNavigator _navigator = new(Shared.Geometries);

    public MapNavigatorTests() => _navigator.Resize(new SKSize(1280, 800));

    [Fact]
    public void Starts_with_the_whole_map() => Assert.Equal(DetailLevel.Universe, _navigator.Level);

    [Fact]
    public void Zooming_keeps_the_map_still_under_the_pointer_all_the_way()
    {
        var pointer = new SKPoint(300, 200);
        var before = _navigator.Camera.ToMap(pointer, _navigator.View);

        _navigator.ZoomBy(4, pointer);
        for (int ms = 0; _navigator.Moving; ms += 16)
        {
            _navigator.Advance(TimeSpan.FromMilliseconds(ms));
            var now = _navigator.Camera.ToMap(pointer, _navigator.View);
            Assert.InRange(SKPoint.Distance(before, now) * _navigator.Camera.Scale, 0, 0.5f);
        }
    }

    [Fact]
    public void Zoom_steps_add_up_during_the_animation()
    {
        float start = _navigator.Camera.Scale;
        _navigator.ZoomBy(2, new(640, 400));
        _navigator.Advance(TimeSpan.Zero);
        _navigator.Advance(TimeSpan.FromMilliseconds(30));
        _navigator.ZoomBy(2, new(640, 400));
        Finish();

        Assert.Equal(start * 4, _navigator.Camera.Scale, 0.001f);
        Assert.False(_navigator.Moving);
    }

    [Fact]
    public void Switching_layout_keeps_the_selected_system_in_place_and_the_level()
    {
        _navigator.ShowRegion(TheForge, animate: false);
        _navigator.Select(Jita);
        int jita = Shared.Scene.IndexOf(Jita);
        var pixel = _navigator.Camera.ToView(_navigator.Geometry.Layout.Points[jita], _navigator.View);
        var level = _navigator.Level;

        _navigator.SwitchTo(LayoutKind.Geographic);

        var after = _navigator.Camera.ToView(_navigator.Geometry.Layout.Points[jita], _navigator.View);
        Assert.InRange(SKPoint.Distance(pixel, after), 0, 0.5f);
        Assert.Equal(level, _navigator.Level);
        Assert.Equal(Jita, _navigator.Selected);
    }

    [Theory]
    [InlineData(LayoutKind.Schematic)]
    [InlineData(LayoutKind.Geographic)]
    public void A_click_finds_the_system_and_its_name(LayoutKind kind)
    {
        _navigator.SwitchTo(kind);
        _navigator.ShowRegion(TheForge, animate: false);
        _navigator.ZoomBy(2, new(640, 400));
        Finish();
        int found = 0;
        for (int i = 0; i < Shared.Scene.Systems.Length; i++)
        {
            var at = _navigator.Camera.ToView(_navigator.Geometry.Layout.Points[i], _navigator.View);
            if (at.X is < 0 or > 1280 || at.Y is < 0 or > 800)
            {
                continue;
            }

            Assert.Equal(i, _navigator.SystemAt(at));
            var name = _navigator.Geometry.Names[i];
            if (name.IsShownAt(_navigator.Camera.Scale))
            {
                Assert.Equal(i, _navigator.SystemAt(new(at.X + name.Box.MidX, at.Y + name.Box.MidY)));
                found++;
            }
        }

        Assert.True(found > 5);
    }

    [Fact]
    public void An_exit_label_leads_to_the_system_beyond()
    {
        var geometry = _navigator.Geometry;
        int index = Array.FindIndex(geometry.Exits, exit => Shared.Scene.Systems[exit.From].Id == Jita);
        var exit = geometry.Exits[index];
        _navigator.ShowSystem(Jita);
        Finish();
        var box = (exit.Short.IsShownAt(_navigator.Camera.Scale) ? exit.Short : exit.Long).Box;
        var at = _navigator.Camera.ToView(geometry.Layout.Points[exit.From], _navigator.View);

        var beyond = _navigator.ExitAt(new(at.X + box.MidX, at.Y + box.MidY));

        Assert.Equal(Shared.Scene.Systems[exit.To].Id, beyond);
        Assert.NotEqual(TheForge, Shared.Scene.Data[beyond!.Value].Region);
        Assert.Contains(geometry.Scene.Data[Shared.Scene.Data[beyond.Value].Region].Name.English, exit.ShortText, StringComparison.Ordinal);
    }

    [Fact]
    public void Other_options_keep_the_place_and_the_selection()
    {
        _navigator.ShowSystem(Jita);
        Finish();
        var camera = _navigator.Camera;

        _navigator.Replace(new MapGeometrySet(Shared.Scene, new MapText(NameLanguage.Chinese, 1.3f), new MapOptions(SystemMarkers.None)));

        Assert.Equal((camera, Jita), (_navigator.Camera, _navigator.Selected!.Value));
        Assert.All(_navigator.Geometry.Icons, Assert.Empty);
    }

    [Fact]
    public void Dragging_cannot_lose_the_map()
    {
        _navigator.PanBy(1_000_000, -1_000_000);

        var bounds = _navigator.Geometry.Layout.Bounds;
        Assert.Equal(new SKPoint(bounds.Left, bounds.Bottom), _navigator.Camera.Centre);
    }

    private void Finish()
    {
        _navigator.Advance(TimeSpan.Zero);
        _navigator.Advance(TimeSpan.FromSeconds(5));
    }
}
