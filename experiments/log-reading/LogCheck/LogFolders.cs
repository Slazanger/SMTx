using System.Text.RegularExpressions;

namespace LogCheck;

/// <summary>Where EVE's "logs" folder may be. Folder names are matched without regard to case.</summary>
internal static partial class LogFolders
{
    private static readonly string Home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);

    public static IEnumerable<string> Find() => Candidates()
        .Select(path => Resolve(path)).OfType<string>()
        .Select(path => new DirectoryInfo(path).ResolveLinkTarget(true)?.FullName ?? path)
        .Distinct();

    private static IEnumerable<string[]> Candidates()
    {
        if (OperatingSystem.IsWindows())
        {
            yield return [Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "EVE", "logs"];
            yield break;
        }

        yield return [Home, "Documents", "EVE", "logs"];
        if (OperatingSystem.IsMacOS())
        {
            yield return [Home, "Library", "Application Support", "EVE Online", "p_drive", "User", "My Documents", "EVE", "logs"];
            yield break;
        }

        var prefixes = SteamLibraries().Select(library => Path.Combine(library, "steamapps", "compatdata", "8500", "pfx"))
            .Append(Path.Combine(Home, ".wine"));
        string games = Path.Combine(Home, "Games"); // where Lutris puts its prefixes
        if (Directory.Exists(games))
        {
            prefixes = prefixes.Concat(Directory.EnumerateDirectories(games));
        }

        foreach (string prefix in prefixes)
        {
            string users = Path.Combine(prefix, "drive_c", "users");
            if (!Directory.Exists(users))
            {
                continue;
            }

            foreach (string user in Directory.EnumerateDirectories(users))
            {
                yield return [user, "Documents", "EVE", "logs"];
                yield return [user, "My Documents", "EVE", "logs"];
            }
        }
    }

    private static IEnumerable<string> SteamLibraries()
    {
        string[] roots =
        [
            Path.Combine(Home, ".local", "share", "Steam"),
            Path.Combine(Home, ".steam", "steam"),
            Path.Combine(Home, ".var", "app", "com.valvesoftware.Steam", ".local", "share", "Steam"),
            Path.Combine(Home, "snap", "steam", "common", ".local", "share", "Steam"),
        ];
        foreach (string root in roots.Where(Directory.Exists))
        {
            yield return root;
            string list = Path.Combine(root, "steamapps", "libraryfolders.vdf");
            if (File.Exists(list))
            {
                foreach (Match library in LibraryPath().Matches(File.ReadAllText(list)))
                {
                    yield return library.Groups[1].Value;
                }
            }
        }
    }

    /// <summary>Finds a path on a case-sensitive disk: SMT looks for "Logs", EVE makes "logs".</summary>
    public static string? Resolve(params string[] parts)
    {
        string path = parts[0];
        foreach (string part in parts.Skip(1))
        {
            if (!Directory.Exists(path))
            {
                return null;
            }

            string? next = Directory.EnumerateDirectories(path)
                .FirstOrDefault(d => string.Equals(Path.GetFileName(d), part, StringComparison.OrdinalIgnoreCase));
            if (next is null)
            {
                return null;
            }

            path = next;
        }

        return Directory.Exists(path) ? path : null;
    }

    [GeneratedRegex("\"path\"\\s+\"([^\"]+)\"")]
    private static partial Regex LibraryPath();
}
