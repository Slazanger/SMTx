using SMTx.Eve.ClientLogs;

namespace SMTx.Eve.Tests.ClientLogs;

/// <summary>Made-up home folders, laid out as on each system.</summary>
public sealed class LogFoldersTests : IDisposable
{
    // The temporary folder on macOS is behind a link, but the paths that are found have the link resolved.
    private readonly string _root = Path.Combine(LogFolders.RealPath(Path.GetTempPath()), "smtx-tests", Guid.NewGuid().ToString("N"));

    public LogFoldersTests() => Directory.CreateDirectory(_root);

    public void Dispose() => Directory.Delete(_root, recursive: true);

    [Fact]
    public void On_Windows_the_moved_Documents_folder_comes_first()
    {
        string home = Path.Combine(_root, "home"), documents = Path.Combine(_root, "OneDrive", "Documents");
        string real = Make(documents, "EVE", "logs"), left = Make(home, "Documents", "EVE", "Logs");
        Log(real, "20261223_180000");
        Log(left, "20251223_180000");

        Assert.Equal([real, left], LogFolders.Find(DesktopSystem.Windows, home, documents));
        Assert.True(LogFolders.ContainsLogs(real));
        Assert.False(LogFolders.ContainsLogs(home));
        Assert.False(LogFolders.ContainsLogs(Path.Combine(_root, "nowhere")));
    }

    [Fact]
    public void Macs_have_two_places()
    {
        string old = Make(_root, "Library", "Application Support", "EVE Online", "p_drive", "User", "My Documents", "EVE", "logs");
        Assert.Equal([old], LogFolders.Find(DesktopSystem.MacOS, _root, ""));
        string now = Make(_root, "Documents", "EVE", "logs");
        Log(now, "20261223_180000");
        Assert.Equal([now, old], LogFolders.Find(DesktopSystem.MacOS, _root, Path.Combine(_root, "Documents")));
    }

    [Fact]
    public void Proton_is_found_in_every_Steam_library()
    {
        string library = Path.Combine(_root, "disk", "Games");
        string steam = Make(_root, ".local", "share", "Steam", "steamapps");
        File.WriteAllText(Path.Combine(steam, "libraryfolders.vdf"), $"\"libraryfolders\"\n{{\n \"0\"\n {{\n  \"path\"\t\t\"{library}\"\n }}\n}}");
        string logs = Make(library, "steamapps", "compatdata", "8500", "pfx", "drive_c", "users", "steamuser", "Documents", "EVE", "logs");
        string wine = Make(_root, ".wine", "drive_c", "users", "player", "My Documents", "EVE", "Logs");
        string lutris = Make(_root, "Games", "eve-online", "drive_c", "users", "player", "Documents", "EVE", "logs");
        Log(logs, "20261223_180000");

        var found = LogFolders.Find(DesktopSystem.Linux, _root, "");
        Assert.Equal(logs, found[0]);
        Assert.Equal(new[] { logs, wine, lutris }.Order(), found.Order());
    }

    [Fact]
    public void Nothing_is_found_where_nothing_is() => Assert.Empty(LogFolders.Find(DesktopSystem.Linux, _root, Path.Combine(_root, "Documents")));

    private static string Make(params string[] parts) => Directory.CreateDirectory(Path.Combine(parts)).FullName;

    private static void Log(string folder, string time) => File.WriteAllText(Path.Combine(Make(folder, "Chatlogs"), $"Local_{time}_90000001.txt"), "");
}
