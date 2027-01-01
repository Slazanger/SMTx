using System.Text.RegularExpressions;

namespace SMTx.Eve.ClientLogs;

public enum DesktopSystem
{
    Windows,
    MacOS,
    Linux,
}

/// <summary>Finds EVE's "logs" folder. Names are matched ignoring case: guides say "Logs", some clients create "logs".</summary>
public static partial class LogFolders
{
    /// <summary>The folders where a client may have written logs, most recently used first.</summary>
    /// <param name="home">The player's home folder.</param>
    /// <param name="documents">The Documents folder, which can be anywhere on Windows.</param>
    public static IReadOnlyList<string> Find(DesktopSystem system, string home, string documents)
    {
        var found = new List<(string Path, DateTimeOffset Used)>();
        foreach (string[] candidate in Candidates(system, home, documents))
        {
            if (Quietly(() => Resolve(candidate)) is { } path)
            {
                // In a Wine prefix, Documents is often a link to the real one.
                string real = Quietly(() => RealPath(path)) ?? path;
                if (found.All(other => other.Path != real))
                {
                    found.Add((real, LastUsed(real)));
                }
            }
        }

        return [.. found.OrderByDescending(folder => folder.Used).Select(folder => folder.Path)];
    }

    /// <summary>True for a folder that contains chat or game logs.</summary>
    public static bool ContainsLogs(string folder) =>
        Quietly(() => Resolve(folder, "Chatlogs") ?? Resolve(folder, "Gamelogs")) is not null;

    /// <summary>
    /// The "logs" folder that the player meant by choosing a folder: that folder, its parent, or one directly inside it. Null if none of them contains logs.
    /// </summary>
    public static string? FindLogsFolder(string chosen) => new[]
    {
        chosen, Path.GetDirectoryName(Path.TrimEndingDirectorySeparator(chosen)), Quietly(() => Resolve(chosen, "logs")), Quietly(() => Resolve(chosen, "EVE", "logs")),
    }.FirstOrDefault(folder => folder is not null && ContainsLogs(folder));

    /// <summary>The folder at a path whose parts may differ in case, or null.</summary>
    internal static string? Resolve(params string[] parts)
    {
        string path = parts[0];
        foreach (string part in parts.Skip(1))
        {
            if (!Directory.Exists(path)
                || Directory.EnumerateDirectories(path).FirstOrDefault(d => string.Equals(Path.GetFileName(d), part, StringComparison.OrdinalIgnoreCase)) is not { } next)
            {
                return null;
            }

            path = next;
        }

        return Directory.Exists(path) ? path : null;
    }

    private static IEnumerable<string[]> Candidates(DesktopSystem system, string home, string documents)
    {
        if (documents.Length > 0)
        {
            yield return [documents, "EVE", "logs"];
        }

        yield return [home, "Documents", "EVE", "logs"];
        switch (system)
        {
            case DesktopSystem.MacOS:
                yield return [home, "Library", "Application Support", "EVE Online", "p_drive", "User", "My Documents", "EVE", "logs"];
                break;
            case DesktopSystem.Linux:
                foreach (string prefix in WinePrefixes(home))
                {
                    foreach (string user in Quietly(() => Resolve(prefix, "drive_c", "users") is { } users ? Directory.GetDirectories(users) : null) ?? [])
                    {
                        yield return [user, "Documents", "EVE", "logs"];
                        yield return [user, "My Documents", "EVE", "logs"];
                    }
                }

                break;
        }
    }

    private static IEnumerable<string> WinePrefixes(string home)
    {
        // 8500 is EVE's app ID on Steam.
        foreach (string library in SteamLibraries(home).Distinct())
        {
            yield return Path.Combine(library, "steamapps", "compatdata", "8500", "pfx");
        }

        yield return Path.Combine(home, ".wine");

        // Lutris creates a prefix for each game here.
        foreach (string game in Quietly(() => Directory.GetDirectories(Path.Combine(home, "Games"))) ?? [])
        {
            yield return game;
        }
    }

    private static IEnumerable<string> SteamLibraries(string home)
    {
        string[] roots =
        [
            Path.Combine(home, ".local", "share", "Steam"),
            Path.Combine(home, ".steam", "steam"),
            Path.Combine(home, ".var", "app", "com.valvesoftware.Steam", ".local", "share", "Steam"),
            Path.Combine(home, "snap", "steam", "common", ".local", "share", "Steam"),
        ];
        foreach (string root in roots.Where(Directory.Exists))
        {
            yield return root;
            string? list = Quietly(() => File.ReadAllText(Path.Combine(root, "steamapps", "libraryfolders.vdf")));
            foreach (Match library in LibraryPath().Matches(list ?? ""))
            {
                yield return library.Groups[1].Value;
            }
        }
    }

    /// <summary>The same place without any links in its path.</summary>
    internal static string RealPath(string path)
    {
        // A link can be anywhere in the path.
        string real = Path.GetPathRoot(path) ?? "";
        foreach (string part in Path.GetRelativePath(real, path).Split(Path.DirectorySeparatorChar))
        {
            real = Path.Combine(real, part);
            real = new DirectoryInfo(real).ResolveLinkTarget(returnFinalTarget: true)?.FullName ?? real;
        }

        return real;
    }

    private static DateTimeOffset LastUsed(string folder) =>
        Quietly(() => (object)ClientLogReader.Channels(folder).Select(channel => channel.LastStarted).FirstOrDefault()) is DateTimeOffset time ? time : default;

    /// <summary>
    /// Treats a folder that cannot be read like one that does not exist: the player can still choose it, and is then told why it fails.
    /// </summary>
    private static T? Quietly<T>(Func<T?> look)
        where T : class
    {
        try
        {
            return look();
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    [GeneratedRegex("\"path\"\\s+\"([^\"]+)\"")]
    private static partial Regex LibraryPath();
}
