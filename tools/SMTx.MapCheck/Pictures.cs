using System.Diagnostics;
using System.Globalization;
using SkiaSharp;
using SMTx.Core.Maps;
using SMTx.Map;

namespace SMTx.MapCheck;

/// <summary>Draws regions without a window, for looking at many of them quickly. Also counts the names that do not fit.</summary>
internal static class Pictures
{
    private static readonly SKSize View = new(1280, 800);

    public static int Draw(string[] names, bool live, bool background = false)
    {
        var start = Stopwatch.GetTimestamp();
        MapData data;
        using (var stream = File.OpenRead(Path.Combine("data", "map.json")))
        {
            data = MapDataFile.Read(stream);
        }

        double read = Stopwatch.GetElapsedTime(start).TotalMilliseconds;
        start = Stopwatch.GetTimestamp();
        var navigator = new MapNavigator(new MapGeometrySet(new MapScene(data), new MapText(NameLanguage.English, 1), new MapOptions()));
        navigator.Live = live ? LiveSample.Around(data, LiveSample.Jita, 30) : LiveMarks.None;
        navigator.Travel = live ? LiveSample.Travel(data, LiveSample.Jita, 12) : TravelMarks.None;
        navigator.MapValues = live ? LiveSample.ValuesOf(data, ValueKind.Sovereignty) : background ? MapValues.Security with { Background = LiveSample.ValuesOf(data, ValueKind.Security).Background } : MapValues.Security;
        Console.WriteLine(string.Create(CultureInfo.InvariantCulture,
            $"Reading the map: {read:0} ms. Placing every mark in both layouts: {Stopwatch.GetElapsedTime(start).TotalMilliseconds:0} ms."));

        string folder = Path.Combine("artifacts", "map-pictures");
        Directory.CreateDirectory(folder);
        using var renderer = new MapRenderer();
        navigator.Resize(View);
        foreach (var kind in Enum.GetValues<LayoutKind>())
        {
            navigator.SwitchTo(kind);
            navigator.ShowAll(animate: false);
            Save(navigator, renderer, folder, $"{kind}-Universe");
            foreach (var region in data.Regions.Where(r => !r.Hidden && (names.Length == 0 || names.Contains(r.Name.English))))
            {
                navigator.ShowRegion(region.Id, animate: false);
                navigator.Live = live ? LiveSample.Around(data, data.Systems.First(system => system.Region == region.Id).Id, 12) : LiveMarks.None;
                navigator.Travel = live ? LiveSample.Travel(data, data.Systems.First(system => system.Region == region.Id).Id, 12) : TravelMarks.None;
                if (background)
                {
                    // Once with background colours below it and once without.
                    navigator.Live = LiveMarks.None with { Danger = LiveSample.Around(data, data.Systems.First(system => system.Region == region.Id).Id, 0).Danger };
                    var mapValues = navigator.MapValues;
                    navigator.MapValues = MapValues.Security;
                    Save(navigator, renderer, folder, $"{kind}-{region.Name.English}-danger");
                    navigator.MapValues = mapValues;
                }

                Save(navigator, renderer, folder, $"{kind}-{region.Name.English}");

                float scale = navigator.Camera.Scale;
                var systems = Enumerable.Range(0, navigator.Scene.Systems.Length).Where(i => navigator.Scene.Systems[i].Region == region.Id).ToList();
                int named = systems.Count(i => navigator.Geometry.Names[i].IsShownAt(scale) || navigator.Geometry.Cards[i].IsShownAt(scale));
                Console.WriteLine($"{kind,-10} {region.Name.English,-22} {navigator.Level,-10} {named,4} of {systems.Count,3} names");

                if (names.Length > 0)
                {
                    navigator.ZoomBy(1.8f, new SKPoint(View.Width / 2, View.Height / 2));
                    Finish(navigator);
                    Save(navigator, renderer, folder, $"{kind}-{region.Name.English}-closer");
                    navigator.ZoomBy(3f, new SKPoint(View.Width / 2, View.Height / 2));
                    Finish(navigator);
                    Save(navigator, renderer, folder, $"{kind}-{region.Name.English}-closest");
                }
            }
        }

        Console.WriteLine($"Pictures are in {Path.GetFullPath(folder)}");
        return 0;
    }

    /// <summary>Maps of single regions, with the systems beyond their gates beside them.</summary>
    public static int DrawRegions(string[] names)
    {
        MapData data;
        using (var stream = File.OpenRead(Path.Combine("data", "map.json")))
        {
            data = MapDataFile.Read(stream);
        }

        string folder = Path.Combine("artifacts", "map-pictures");
        Directory.CreateDirectory(folder);
        var whole = new MapScene(data);
        using var renderer = new MapRenderer();
        foreach (var region in data.Regions.Where(r => !r.Hidden && (names.Length == 0 || names.Contains(r.Name.English))))
        {
            var start = Stopwatch.GetTimestamp();
            var cut = RegionMapBuilder.Of(data, region.Id, whole.Schematic.Spacing);
            double placed = Stopwatch.GetElapsedTime(start).TotalMilliseconds;
            var navigator = new MapNavigator(new MapGeometrySet(new MapScene(cut, region.Id), new MapText(NameLanguage.English, 1), new MapOptions()));
            double made = Stopwatch.GetElapsedTime(start).TotalMilliseconds;
            navigator.Resize(View);
            Save(navigator, renderer, folder, $"region-{region.Name.English}");
            var (scene, scale) = (navigator.Scene, navigator.Camera.Scale);
            int unnamed = Enumerable.Range(0, scene.Systems.Length).Count(i => !navigator.Geometry.Names[i].IsShownAt(scale) && !navigator.Geometry.Cards[i].IsShownAt(scale));
            Console.WriteLine(string.Create(CultureInfo.InvariantCulture,
                $"{region.Name.English,-22} {navigator.Level,-10} {scene.Systems.Length,4} systems, {Enumerable.Range(0, scene.Systems.Length).Count(scene.IsOutside),3} beyond, {unnamed,3} without a name. Placed in {placed:0} ms, made in {made:0} ms"));
        }

        Console.WriteLine($"Pictures are in {Path.GetFullPath(folder)}");
        return 0;
    }

    public static int DrawOverlays(string[] names)
    {
        MapData data;
        using (var stream = File.OpenRead(Path.Combine("data", "map.json")))
        {
            data = MapDataFile.Read(stream);
        }

        var jumps = new JumpMap(data);
        string folder = Path.Combine("artifacts", "map-pictures");
        Directory.CreateDirectory(folder);
        foreach (string name in names.Length > 0 ? names : ["1DQ1-A", "Jita"])
        {
            var system = data.Systems.First(system => system.Name.English == name);
            var near = jumps.Within(system.Id, 5);
            var values = near.Select(other => new SystemValue(other.Key, $"{other.Value}", ValueColours.Of(ValueKind.Distance, other.Value / 5.0), data[other.Key].Security.ToShortText())).ToArray();
            foreach (var (what, make, mapValues) in new (string, Func<MapData>, MapValues)[]
            {
                ("region", () => MapExtract.OfRegion(data, system.Region), LiveSample.ValuesOf(data, ValueKind.Ratting)),
                ("near", () => MapExtract.Of(data, near.Keys.ToHashSet()), LiveSample.ValuesOf(data, ValueKind.Ratting)),
                ("rows", () => MapExtract.InRows(data, near, 1), new MapValues(ValueKind.Distance, [.. values], [], [])),
            })
            {
                var start = Stopwatch.GetTimestamp();
                var navigator = new MapNavigator(new MapGeometrySet(new MapScene(make()), new MapText(NameLanguage.English, 1), new MapOptions(ConstellationBorders: false)));
                double made = Stopwatch.GetElapsedTime(start).TotalMilliseconds;
                navigator.Resize(new SKSize(600, 560));
                navigator.Live = LiveSample.Around(data, system.Id, 12);
                navigator.Travel = LiveSample.Travel(data, system.Id, 12) with { Reach = [], Origins = [], Jumps = [] };
                navigator.MapValues = mapValues;
                if (what == "region")
                {
                    navigator.ShowRegion(system.Region, animate: false);
                }

                using var renderer = new MapRenderer();
                using var surface = SKSurface.Create(new SKImageInfo(900, 840));
                surface.Canvas.Clear(new SKColor(0xFF3B5470));
                renderer.Draw(surface.Canvas, null, navigator.CreateFrame(MapTheme.Dark, 1.5f) with { IsSeeThrough = true }, navigator.View);
                Write(surface, folder, $"overlay-{what}-{name}");
                Console.WriteLine(string.Create(CultureInfo.InvariantCulture, $"{name} {what}: {navigator.Scene.Systems.Length} systems, made in {made:0} ms, first drawn in {renderer.LastTimes.Prepare + renderer.LastTimes.Rebuild + renderer.LastTimes.Draw:0} ms"));
            }
        }

        return 0;
    }

    private static void Finish(MapNavigator navigator)
    {
        navigator.Advance(TimeSpan.Zero);
        navigator.Advance(TimeSpan.FromSeconds(10));
    }

    private static void Save(MapNavigator navigator, MapRenderer renderer, string folder, string name)
    {
        const float PixelScale = 1.25f;
        using var surface = SKSurface.Create(new SKImageInfo((int)(View.Width * PixelScale), (int)(View.Height * PixelScale)));
        renderer.Draw(surface.Canvas, null, navigator.CreateFrame(MapTheme.Dark, PixelScale, phase: 0.4f), View);
        Write(surface, folder, name);
    }

    private static void Write(SKSurface surface, string folder, string name)
    {
        using var image = surface.Snapshot();
        using var png = image.Encode(SKEncodedImageFormat.Png, 90);
        using var file = File.Create(Path.Combine(folder, name.Replace(' ', '-') + ".png"));
        png.SaveTo(file);
    }
}
