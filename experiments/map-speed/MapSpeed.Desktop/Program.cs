using Avalonia;
using MapSpeed;
using SkiaSharp;

internal static class Program
{
    // --gpu <part of name>   use that graphics card (Windows only)
    // --software             draw without a graphics card
    // --wayland              use Avalonia's native Wayland support instead of XWayland (Linux)
    // --pictures <folder>    save close-ups of each way of refreshing, instead of running the test
    [STAThread]
    private static void Main(string[] args)
    {
        if (args is ["--pictures", string folder])
        {
            SavePictures(folder);
            return;
        }

        var windows = new Win32PlatformOptions();
        var linux = new X11PlatformOptions { EnableSessionManagement = false };
        var mac = new AvaloniaNativePlatformOptions();
        if (args is ["--gpu", string name])
        {
            windows.GraphicsAdapterSelectionCallback = adapters =>
            {
                int index = adapters.ToList().FindIndex(a => a.Description?.Contains(name, StringComparison.OrdinalIgnoreCase) == true);
                Console.WriteLine($"Adapters: {string.Join(", ", adapters.Select(a => a.Description))}");
                return index >= 0 ? index : throw new ArgumentException($"No graphics card matches \"{name}\"");
            };
        }
        else if (args is ["--software"])
        {
            windows.RenderingMode = [Win32RenderingMode.Software];
            linux.RenderingMode = [X11RenderingMode.Software];
            mac.RenderingMode = [AvaloniaNativeRenderingMode.Software];
        }

        var builder = AppBuilder.Configure<MapSpeedApp>();
        builder = args is ["--wayland"]
            ? builder.UseSkia().UseHarfBuzz().UseWayland()
            : builder.UsePlatformDetect().With(windows).With(linux).With(mac);
        builder.StartWithClassicDesktopLifetime([]);
    }

    private static void SavePictures(string folder)
    {
        Directory.CreateDirectory(folder);
        var map = new MapData();
        foreach (var refresh in Enum.GetValues<Refresh>())
        {
            using var surface = SKSurface.Create(new SKImageInfo(700, 450));
            using var mesh = new MapMesh(map, 1);
            foreach (float zoom in new[] { 1.1f, 9.4f }) // built for the first, then zoomed to the second
            {
                surface.Canvas.Clear(SKColors.Black);
                mesh.Draw(surface.Canvas, null, SKMatrix.CreateScaleTranslation(zoom, zoom, 350, 225), refresh);
            }

            using var data = surface.Snapshot().Encode(SKEncodedImageFormat.Png, 90);
            File.WriteAllBytes(Path.Combine(folder, $"{refresh}.png"), data.ToArray());
        }
    }
}
