using System.Net;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Threading;
using Avalonia.VisualTree;
using SkiaSharp;
using SMTx.App.Live;
using SMTx.App.Maps;
using SMTx.App.World;
using SMTx.Core.Maps;
using SMTx.Map;
using SMTx.Tests.Shared;

namespace SMTx.App.Tests.World;

public sealed class OwnerKeyTests
{
    private static readonly SKColor Green = SKColor.FromHsl(120, 60, 50), Grey = new(0xFF808080);
    private readonly FakeWeb _web = FakeNewEden.Make();

    [Fact]
    public void An_alliance_has_the_colour_of_its_logo_on_the_map()
    {
        PutLogo(1, Grey);
        PutLogo(99000001, Green);
        PutLogo(99000002, Grey); // the default logo that everybody starts with
        var app = new TestApp(web: _web);
        var map = Show(app);

        Assert.InRange(HueOf(ColourAt(map, FakeNewEden.Claimed)), 115, 125);
        Assert.Equal(ValueColours.OfOwner(99000002), ColourAt(map, FakeNewEden.Next));
        Assert.Equal(ValueColours.OfFaction(new(500001)), ColourAt(map, FakeNewEden.Jita));
    }

    [Fact]
    public void Without_any_logo_the_colour_is_made_up()
    {
        PutLogo(99000001, Green); // there is no default logo to compare it with
        var app = new TestApp(web: _web);
        Assert.Equal(ValueColours.OfOwner(99000001), ColourAt(Show(app), FakeNewEden.Claimed));
    }

    [Fact]
    public void Grey_logos_are_told_from_each_other()
    {
        PutLogo(1, Green);
        PutLogo(99000001, Grey);
        PutLogo(99000002, Grey);
        var app = new TestApp(web: _web);
        var map = Show(app);
        var (one, other) = (ColourAt(map, FakeNewEden.Claimed), ColourAt(map, FakeNewEden.Next));
        Assert.All([one, other], colour => Assert.Equal((colour.Red, colour.Red), (colour.Green, colour.Blue)));
        Assert.NotEqual(one, other);
    }

    [Fact]
    public void A_faction_has_the_colour_of_its_logo_unless_it_is_an_empire()
    {
        byte[] green = PictureOf(Green);
        byte[]? logo = null;
        var colours = new OwnerColours(_ => null, _ => logo, TimeProvider.System);
        FactionId mordu = new(500018), caldari = new(500001);
        Assert.Equal(ValueColours.OfOwner(500018), colours.Of(mordu));

        logo = green;
        Assert.InRange(HueOf(colours.Of(mordu)), 115, 125);
        Assert.Equal(ValueColours.OfFaction(caldari), colours.Of(caldari));
    }

    [Fact]
    public void Colours_are_kept_over_a_restart()
    {
        string folder = Directory.CreateTempSubdirectory("smtx-colours").FullName;
        try
        {
            PutLogo(1, Grey);
            PutLogo(99000001, Green);
            var app = new TestApp(web: _web, folder: folder);
            var before = ColourAt(Show(app), FakeNewEden.Claimed);
            app.World.Dispose();

            _web.Put("/alliances/99000001/logo?size=64", "", HttpStatusCode.NotFound);
            var next = new TestApp(web: _web, folder: folder);
            Assert.Equal(before, ColourAt(Show(next), FakeNewEden.Claimed));
            next.World.Dispose();
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    [Fact]
    public void The_key_names_who_is_in_view()
    {
        PutLogo(1, Grey);
        PutLogo(99000001, Green);
        var app = new TestApp(web: _web);
        var map = Show(app);
        Assert.Equal(["Caldari State [NPC]", "Example Alliance", "Other Alliance"], map.Owners.Items.Select(item => item.Name).Order(StringComparer.Ordinal));
        var example = map.Owners.Items.Single(item => item.Name == "Example Alliance");
        Assert.Equal((ColourAt(map, FakeNewEden.Claimed), 1, true), (example.Colour, example.Count, example.Logo is not null));

        // The rows of owners who stay in view are kept.
        map.Navigator.ShowRegion(app.Maps.Data[FakeNewEden.Claimed].Region, animate: false);
        Assert.Equal(["Example Alliance", "Other Alliance"], map.Owners.Items.Select(item => item.Name));
        Assert.Same(example, map.Owners.Items[0]);
        map.Navigator.ShowRegion(app.Maps.Data[FakeNewEden.Jita].Region, animate: false);
        Assert.Equal(["Caldari State [NPC]"], map.Owners.Items.Select(item => item.Name));

        // The key waits while the map is moving to another region.
        map.Navigator.ShowRegion(app.Maps.Data[FakeNewEden.Claimed].Region);
        map.Navigator.Advance(TimeSpan.Zero);
        Assert.Equal(["Caldari State [NPC]"], map.Owners.Items.Select(item => item.Name));
        map.Navigator.Advance(TimeSpan.FromSeconds(5));
        Assert.Equal(2, map.Owners.Items.Count);
    }

    [Fact]
    public void The_key_is_only_about_what_has_a_colour()
    {
        var app = new TestApp(web: _web);
        var map = Show(app);
        app.Maps.PickOwner(99000001);
        Assert.Equal([99000001L], map.Owners.Items.Select(item => item.Id));
        app.Maps.PickOwner(null);
        Assert.Equal(3, map.Owners.Items.Count);

        map.Background = map.BackgroundChoices.Single(choice => choice.Value == BackgroundKind.Incursions);
        Assert.False(map.Owners.HasItems);
        map.Navigator.ZoomBy(2, new(400, 300));
        Assert.False(map.Owners.HasItems);
    }

    [Fact]
    public void Only_the_owners_who_are_players_can_be_shown()
    {
        var app = new TestApp(web: _web);
        var map = Show(app);
        Assert.Contains(map.Navigator.MapValues.Background, mark => mark.System == FakeNewEden.Jita);

        var options = app.Options<SovereigntyOptionsViewModel>("sovereignty");
        options.HidesNpcOwners = true;
        Assert.Equal(new[] { FakeNewEden.Claimed, FakeNewEden.Next }.ToHashSet(), map.Navigator.MapValues.Background.Select(mark => mark.System).ToHashSet());
        Assert.Equal(["Example Alliance", "Other Alliance"], map.Owners.Items.Select(item => item.Name).Order(StringComparer.Ordinal));

        // The same applies when the systems have the owner's colour.
        map.Value = map.ValueChoices.Single(choice => choice.Value == ValueKind.Owner);
        Assert.DoesNotContain(map.Navigator.MapValues.Values, value => value.System == FakeNewEden.Jita);

        // An owner that the player asks for is shown anyway.
        app.Maps.HighlightOwner(500001);
        Assert.Contains(map.Navigator.MapValues.Background, mark => mark.System == FakeNewEden.Jita);
        app.Maps.HighlightOwner(null);
        Assert.DoesNotContain(map.Navigator.MapValues.Background, mark => mark.System == FakeNewEden.Jita);

        options.HidesNpcOwners = false;
        Assert.Contains(map.Navigator.MapValues.Background, mark => mark.System == FakeNewEden.Jita);
    }

    [Fact]
    public void The_systems_can_have_the_colours_of_their_owners()
    {
        PutLogo(1, Grey);
        PutLogo(99000001, Green);
        var app = new TestApp(web: _web);
        var map = Show(app);
        var (example, other) = (ColourAt(map, FakeNewEden.Claimed), ColourAt(map, FakeNewEden.Next));
        map.Background = map.BackgroundChoices[0];
        Assert.False(map.Owners.HasItems);

        map.Value = map.ValueChoices.Single(choice => choice.Value == ValueKind.Owner);
        app.Time.Advance(3); // to load the tickers
        Assert.Empty(map.Navigator.MapValues.Background);
        Assert.Equal((example, "EXMPL"), (ValueAt(FakeNewEden.Claimed).Colour, ValueAt(FakeNewEden.Claimed).Extra));
        Assert.NotNull(ValueAt(FakeNewEden.Claimed).Logo);
        Assert.Null(ValueAt(FakeNewEden.Next).Logo); // it has no logo
        Assert.Equal((ValueColours.OfFaction(new(500001)), null), (ValueAt(FakeNewEden.Jita).Colour, ValueAt(FakeNewEden.Jita).Extra));
        Assert.Equal(["Caldari State [NPC]", "Example Alliance", "Other Alliance"], map.Owners.Items.Select(item => item.Name).Order(StringComparer.Ordinal));
        map.Navigator.ShowRegion(app.Maps.Data[FakeNewEden.Jita].Region, animate: false);
        Assert.Equal(["Caldari State [NPC]"], map.Owners.Items.Select(item => item.Name));
        map.Navigator.ShowAll(animate: false);

        // A highlighted owner keeps their colour. The background stays as the player set it.
        app.Maps.HighlightOwner(99000001, show: true);
        Assert.Equal((example, BackgroundKind.None), (ValueAt(FakeNewEden.Claimed).Colour, map.Background.Value));
        Assert.Equal(ValueColours.Quiet(other), ValueAt(FakeNewEden.Next).Colour);
        app.Maps.HighlightOwner(null);
        Assert.Equal(other, ValueAt(FakeNewEden.Next).Colour);

        app.Maps.PickOwner(99000002);
        Assert.Equal(("Only Other Alliance", BackgroundKind.None), (map.PickedOwner, map.Background.Value));
        Assert.All(map.Navigator.MapValues.Values, value => Assert.Equal(other, value.Colour));
        Assert.Equal([99000002L], map.Owners.Items.Select(item => item.Id));
        app.Maps.PickOwner(null);

        map.Value = map.ValueChoices[0];
        Assert.False(map.Owners.HasItems);

        SystemValue ValueAt(SystemId system) => map.Navigator.MapValues.Values.Single(value => value.System == system);
    }

    [AvaloniaFact]
    public void A_click_on_a_row_lets_the_owner_stand_out_until_the_next_one()
    {
        var app = new TestApp(web: _web);
        var map = Show(app);
        var window = new Window { Width = 900, Height = 600, Content = new MapView { DataContext = map } };
        window.Show();
        Dispatcher.UIThread.RunJobs();
        var key = window.GetVisualDescendants().OfType<Border>().Single(border => border.Name == "OwnerKey");
        Assert.Equal(new Point(8, 8), key.Bounds.Position);

        var item = map.Owners.Items.Single(owner => owner.Id == 99000001);
        var row = key.GetVisualDescendants().OfType<Button>().Single(button => button.DataContext == item);
        var middle = row.TranslatePoint(new(row.Bounds.Width / 2, row.Bounds.Height / 2), window)!.Value;
        Click();
        Assert.Equal((99000001L, true, true), (app.Maps.HighlightedOwner, item.IsHighlighted, row.Classes.Contains("selected")));
        Assert.Equal([FakeNewEden.Claimed], map.Navigator.MapValues.Background.Where(mark => mark.IsOutlined).Select(mark => mark.System));

        // A highlighted owner stays in the key when out of view. Otherwise the highlight could not be turned off.
        int all = map.Owners.InView;
        map.Navigator.ShowRegion(app.Maps.Data[FakeNewEden.Jita].Region, animate: false);
        Assert.Equal((0, 1, 2), (item.Count, map.Owners.InView, map.Owners.Items.Count));
        map.Navigator.ShowAll(animate: false);
        Dispatcher.UIThread.RunJobs();
        Assert.Equal(all, map.Owners.InView);

        item.Highlight.Execute(null);
        Assert.Equal((null, false), (app.Maps.HighlightedOwner, item.IsHighlighted));
        Assert.DoesNotContain(map.Navigator.MapValues.Background, mark => mark.IsOutlined);
        window.Close();

        void Click()
        {
            window.MouseDown(middle, MouseButton.Left);
            window.MouseUp(middle, MouseButton.Left);
            Dispatcher.UIThread.RunJobs();
        }
    }

    [AvaloniaFact]
    public void The_key_can_be_closed_and_stays_closed_on_every_map()
    {
        var app = new TestApp(web: _web);
        var map = Show(app);
        var window = new Window { Width = 900, Height = 600, Content = new MapView { DataContext = map } };
        window.Show();
        Dispatcher.UIThread.RunJobs();
        var key = window.GetVisualDescendants().OfType<Border>().Single(border => border.Name == "OwnerKey");
        var rows = key.GetVisualDescendants().OfType<ItemsControl>().Single(list => list.Name == "OwnerKeyList");
        Assert.True(key.IsEffectivelyVisible);
        Assert.Equal(map.Owners.Items.Count, rows.GetRealizedContainers().Count());
        double open = key.Bounds.Height;

        map.IsKeyOpen = false;
        Dispatcher.UIThread.RunJobs();
        Assert.False(rows.IsEffectivelyVisible);
        Assert.InRange(key.Bounds.Height, 1, open - 1);
        Assert.False(app.Panel<MapViewModel>("map-2").IsKeyOpen);

        map.Background = map.BackgroundChoices[0];
        Dispatcher.UIThread.RunJobs();
        Assert.False(key.IsEffectivelyVisible);
        window.Close();
    }

    private static MapViewModel Show(TestApp app)
    {
        var map = app.Panel<MapViewModel>("map");
        map.Navigator.Resize(new(800, 600));
        map.Navigator.ShowAll(animate: false);
        map.Appear(true);
        map.Background = map.BackgroundChoices.Single(choice => choice.Value == BackgroundKind.Owner);
        app.Time.Advance(5);
        return map;
    }

    private static SKColor ColourAt(MapViewModel map, SystemId system) => map.Navigator.MapValues.Background.Single(mark => mark.System == system).Colour.WithAlpha(255);

    private static float HueOf(SKColor colour)
    {
        colour.ToHsl(out float hue, out _, out _);
        return hue;
    }

    private void PutLogo(long alliance, SKColor colour)
    {
        byte[] bytes = PictureOf(colour);
        _web.Put($"/alliances/{alliance}/logo?size=64", _ => new(HttpStatusCode.OK) { Content = new ByteArrayContent(bytes) });
    }

    private static byte[] PictureOf(SKColor colour)
    {
        using var picture = new SKBitmap(64, 64);
        picture.Erase(colour);
        using var file = picture.Encode(SKEncodedImageFormat.Png, 100);
        return file.ToArray();
    }
}
