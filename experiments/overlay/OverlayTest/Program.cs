using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Themes.Fluent;
using Avalonia.Threading;
using OverlayTest;

// (nothing)      an overlay above a blue window, to try by hand
// --overlay-only just the overlay, to put above EVE. Ctrl+C in the terminal ends it
// --wayland      use Avalonia's native Wayland support instead of XWayland (Linux)
// --self-check   test it without a person (Windows only). Moves the mouse for a moment
// --target       used by --self-check
internal static class Program
{
    [STAThread]
    private static int Main(string[] args)
    {
        var builder = AppBuilder.Configure(() => new App(args));
        builder = args.Contains("--wayland")
            ? builder.UseSkia().UseHarfBuzz().UseWayland()
            : builder.UsePlatformDetect().With(new X11PlatformOptions { EnableSessionManagement = false });
        return builder.StartWithClassicDesktopLifetime([]);
    }
}

internal sealed class App(string[] args) : Application
{
    private const string Help = """
        1. The red box above should be see-through. To its right is an invisible half: the blue should look unbroken.
        2. Click the red box. The count below should go up.
        3. Click here, or on another window. The red box should stay on top and keep counting.
        4. Drag another window, then a full-screen app, under the red box. It should stay on top.
        Close this window to stop.
        """;

    public override void Initialize() => Styles.Add(new FluentTheme());

    public override void OnFrameworkInitializationCompleted()
    {
        var desktop = (IClassicDesktopStyleApplicationLifetime)ApplicationLifetime!;
        if (args.Contains("--target"))
        {
            desktop.MainWindow = SelfCheck.CreateTarget(new PixelPoint(300, 200));
        }
        else if (args.Contains("--self-check"))
        {
            desktop.ShutdownMode = ShutdownMode.OnExplicitShutdown;
            Dispatcher.UIThread.Post(async () => desktop.Shutdown(await SelfCheck.RunAsync() ? 0 : 1));
        }
        else
        {
            var overlay = new OverlayWindow { Position = new(500, 300) };
            overlay.Opened += (_, _) =>
            {
                Console.WriteLine($"System:        {Environment.OSVersion}, session type {Environment.GetEnvironmentVariable("XDG_SESSION_TYPE") ?? "-"}, desktop {Environment.GetEnvironmentVariable("XDG_CURRENT_DESKTOP") ?? "-"}");
                Console.WriteLine($"Window type:   {overlay.TryGetPlatformHandle()?.HandleDescriptor ?? "none"}");
                Console.WriteLine($"Transparency:  asked for Transparent, got {overlay.ActualTransparencyLevel}");
                Console.WriteLine($"Position:      asked for 500, 300, got {overlay.Position}");
                Console.WriteLine($"Click-through: {ClickThrough.Set(overlay, on: true)}");
            };
            if (args.Contains("--overlay-only"))
            {
                desktop.MainWindow = overlay;
            }
            else
            {
                var target = new TargetWindow(Help) { Position = new(420, 220) };
                target.Opened += (_, _) => overlay.Show();
                target.Closed += (_, _) => desktop.Shutdown();
                desktop.MainWindow = target;
            }
        }

        base.OnFrameworkInitializationCompleted();
    }
}
