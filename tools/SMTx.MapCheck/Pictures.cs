using System.Diagnostics;
using System.Globalization;
using SkiaSharp;
using SMTx.Core.Maps;
using SMTx.Map;

namespace SMTx.MapCheck;

/// <summary>Draws regions without a window, for looking at many of them quickly. Also counts names that do not fit.</summary>
internal static class Pictures
{
    private static readonly SKSize View = new(1280, 800);

    public static int Draw(string[] names, bool live)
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
        navigator.Lens = live ? LiveSample.Lens(data, LensKind.Sovereignty) : LensView.Security;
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
        using var image = surface.Snapshot();
        using var png = image.Encode(SKEncodedImageFormat.Png, 90);
        using var file = File.Create(Path.Combine(folder, name.Replace(' ', '-') + ".png"));
        png.SaveTo(file);
    }
}
