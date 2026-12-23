using System.Runtime.InteropServices;

namespace LogCheck;

/// <summary>Compares the logs of a real client with the rules. Reads only, and prints counts only.</summary>
internal static class RealCheck
{
    private static readonly TimeSpan WatchTime = TimeSpan.FromSeconds(60);

    public static bool Run(string? folder)
    {
        Console.WriteLine($"System: {RuntimeInformation.OSDescription} ({RuntimeInformation.ProcessArchitecture})");
        if (folder is null || !Directory.Exists(folder))
        {
            Console.WriteLine("No EVE log folder was found. Find it yourself and run: check <folder>");
            return false;
        }

        string home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        Console.WriteLine($"Folder: {(folder.StartsWith(home, StringComparison.Ordinal) ? "~" + folder[home.Length..] : "(outside your home folder)")}");
        string? chat = LogFolders.Resolve(folder, "Chatlogs"), game = LogFolders.Resolve(folder, "Gamelogs");
        Console.WriteLine($"Chatlogs: {(chat is null ? "MISSING" : "found")}, Gamelogs: {(game is null ? "MISSING" : "found")}");
        if (chat is null || game is null)
        {
            return false;
        }

        // The newest few are enough, and are the ones a running client is writing.
        string[] chatFiles = Newest(chat, 20), localFiles = Newest(chat, 10, "Local_*"), gameFiles = Newest(game, 10);
        Describe("Chat logs", chatFiles, name => Rules.ChatFileName().IsMatch(name));
        Describe("Game logs", gameFiles, name => Rules.GameFileName().IsMatch(name));

        int withSystem = localFiles.Count(file =>
        {
            using var tail = new LogTail(file);
            return tail.ReadNewLines().Any(line => Rules.SystemFrom(line) is not null);
        });
        Console.WriteLine($"Local logs: {localFiles.Length} files named Local_*, {withSystem} with a \"Channel changed to Local\" line in English");
        Watch([.. chatFiles.Union(localFiles), .. gameFiles]);
        return true;
    }

    private static string[] Newest(string folder, int count, string pattern = "*.txt") =>
        [.. Directory.EnumerateFiles(folder, pattern).OrderByDescending(File.GetLastWriteTimeUtc).Take(count)];

    private static void Describe(string what, string[] files, Func<string, bool> named)
    {
        var encodings = new Dictionary<string, int>();
        int listener = 0, header = 0, timed = 0;
        foreach (string file in files)
        {
            using var tail = new LogTail(file);
            var lines = tail.ReadNewLines();
            encodings[tail.Encoding] = encodings.GetValueOrDefault(tail.Encoding) + 1;
            listener += Rules.HasListener(lines) ? 1 : 0;
            header += Rules.HasHeaderEnd(lines) ? 1 : 0;
            timed += lines.Any(line => Rules.TimedLine().IsMatch(line)) ? 1 : 0;
        }

        Console.WriteLine($"{what}: {files.Length} newest files. Encoding: {string.Join(", ", encodings.Select(e => $"{e.Key} x{e.Value}"))}");
        Console.WriteLine($"  expected file name {files.Count(f => named(Path.GetFileName(f)))}, \"Listener:\" {listener}, header end {header}, timed lines {timed}");
    }

    private static void Watch(string[] files)
    {
        Console.WriteLine($"Watching for {WatchTime.TotalSeconds:0} seconds. In the game, jump through a gate or say something in a channel.");
        var tails = files.Select(file => new LogTail(file)).ToList();
        try
        {
            foreach (var tail in tails)
            {
                tail.ReadNewLines();
            }

            int lines = 0, systems = 0;
            var delays = new List<double>();
            for (var end = DateTimeOffset.UtcNow + WatchTime; DateTimeOffset.UtcNow < end; Thread.Sleep(250))
            {
                foreach (string line in tails.SelectMany(tail => tail.ReadNewLines()))
                {
                    lines++;
                    systems += Rules.SystemFrom(line) is null ? 0 : 1;
                    if (Rules.TimeOf(line) is { } time)
                    {
                        delays.Add((DateTimeOffset.UtcNow - time).TotalSeconds);
                    }
                }
            }

            Console.WriteLine($"New lines: {lines}, system changes: {systems}");
            Console.WriteLine(delays.Count == 0
                ? "Delay: nothing to measure"
                : $"Delay after the time EVE wrote on the line: {delays.Min():0.0} to {delays.Max():0.0} s (up to 1 s is rounding; about a whole number of hours means the times are not UTC)");
        }
        finally
        {
            tails.ForEach(tail => tail.Dispose());
        }
    }
}
