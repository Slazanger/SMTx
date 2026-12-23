using Avalonia;
using SMTx.App;
using SMTx.App.Panels;

namespace SMTx.Desktop;

internal static class Program
{
    /// <summary><c>--settings folder</c> keeps settings somewhere else, for a second setup or for testing.</summary>
    // Avalonia needs a single-threaded apartment on Windows.
    [STAThread]
    public static int Main(string[] args)
    {
        int option = Array.IndexOf(args, "--settings");
        string folder = option >= 0 && option + 1 < args.Length
            ? Path.GetFullPath(args[option + 1])
            : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData, Environment.SpecialFolderOption.DoNotVerify), "SMTx");
        return Configure(AppBuilder.Configure(() => new SmtxApplication(folder, Capabilities.ClientLogs))).StartWithClassicDesktopLifetime(args);
    }

    // Used by the Avalonia previewer, which finds it by name.
    public static AppBuilder BuildAvaloniaApp() => Configure(AppBuilder.Configure<SmtxApplication>());

    private static AppBuilder Configure(AppBuilder builder) => builder.UsePlatformDetect().LogToTrace();
}
