using Avalonia;
using SMTx.App;

namespace SMTx.Desktop;

internal static class Program
{
    // Avalonia needs a single-threaded apartment on Windows.
    [STAThread]
    public static int Main(string[] args) => BuildAvaloniaApp().StartWithClassicDesktopLifetime(args);

    // Also used by the Avalonia previewer, which finds it by name.
    public static AppBuilder BuildAvaloniaApp() =>
        AppBuilder.Configure<SmtxApplication>()
            .UsePlatformDetect()
            .LogToTrace();
}
