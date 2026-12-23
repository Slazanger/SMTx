using System.Diagnostics;
using System.Globalization;
using System.Text;

namespace LogCheck;

/// <summary>
/// Shows whether the way of reading works on this operating system and disk, with a second process holding the file
/// open as EVE does. The logs are invented, so this says nothing about what a real client writes.
/// </summary>
internal static class SelfTest
{
    private static bool _passed = true;

    public static bool Run()
    {
        string folder = Directory.CreateTempSubdirectory("smtx-log-test-").FullName;
        try
        {
            Appends(folder);
            GameLogs(folder);
            Expect("another client language is not recognised (a known limit)",
                Rules.SystemFrom("[ 2026.12.23 18:00:00 ] EVE-System > Invented other-language text: Testsystem") is null);
            Directory.CreateDirectory(Path.Combine(folder, "EVE", "logs"));
            Expect("the folder is found whatever its case", LogFolders.Resolve(folder, "eve", "Logs") is not null);
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }

        return _passed;
    }

    private static void Appends(string folder)
    {
        string path = Path.Combine(folder, "Local_20261223_180000_90000001.txt");
        using var writer = StartWriter(path);
        void Send(string text) // the writer appends it, then answers
        {
            writer.StandardInput.WriteLine(Convert.ToBase64String(Encoding.Unicode.GetBytes(text)));
            writer.StandardOutput.ReadLine();
        }

        void SendBytes(byte[] bytes)
        {
            writer.StandardInput.WriteLine(Convert.ToBase64String(bytes));
            writer.StandardOutput.ReadLine();
        }

        Send("\uFEFF\r\n\r\n  ---------------\r\n\r\n    Channel ID:      local\r\n    Channel Name:    Local\r\n    Listener:        Invented Pilot\r\n    Session started: 2026.12.23 18:00:00\r\n  ---------------\r\n\r\n\r\n");
        Send("\uFEFF[ 2026.12.23 18:00:01 ] EVE System > Channel changed to Local : Testsystem One\r\n");

        int events = 0;
        using var watcher = new FileSystemWatcher(folder) { NotifyFilter = NotifyFilters.Size | NotifyFilters.LastWrite, EnableRaisingEvents = true };
        watcher.Changed += (_, _) => Interlocked.Increment(ref events);

        using var tail = new LogTail(path);
        var lines = tail.ReadNewLines();
        Expect("chat log: opens while another program is writing it", lines.Count > 0);
        Expect("chat log: UTF-16 recognised by its mark", tail.Encoding == "UTF-16 LE");
        Expect("chat log: listener and end of header found", Rules.HasListener(lines) && Rules.HasHeaderEnd(lines));
        Expect("chat log: system read from Local", lines.Select(Rules.SystemFrom).OfType<string>().LastOrDefault() == "Testsystem One");

        long handleBefore = tail.Length, listedBefore = Listed(folder);
        Thread.Sleep(300);
        Interlocked.Exchange(ref events, 0);
        Send("\uFEFF[ 2026.12.23 18:05:00 ] EVE System > Channel changed to Local : Testsystem Two\r\n");
        Thread.Sleep(700);
        long listed = Listed(folder) - listedBefore;
        int seen = Volatile.Read(ref events);
        Expect("append: seen through the open handle", tail.Length > handleBefore);
        Console.WriteLine($"info  append: {(listed > 0 ? "seen" : "MISSED")} by a folder listing, {(seen > 0 ? "seen" : "MISSED")} by FileSystemWatcher");
        Expect("append: the newest system wins", tail.ReadNewLines().Select(Rules.SystemFrom).OfType<string>().LastOrDefault() == "Testsystem Two");

        byte[] line = Encoding.Unicode.GetBytes("\uFEFF[ 2026.12.23 18:06:00 ] Invented Pilot > 你好 half\r\n");
        SendBytes(line[..81]); // ends in the middle of a character
        Expect("half a line is held back", tail.ReadNewLines().Count == 0);
        SendBytes(line[81..]);
        Expect("and is whole once the rest arrives", tail.ReadNewLines() is ["[ 2026.12.23 18:06:00 ] Invented Pilot > 你好 half"]);
        writer.StandardInput.Close();
        writer.WaitForExit();
    }

    private static void GameLogs(string folder)
    {
        foreach (bool mark in new[] { false, true })
        {
            string path = Path.Combine(folder, "20261223_180000_90000001.txt");
            File.WriteAllText(path, "------------\n  Gamelog\n  Listener: Invented Pilot\n------------\n[ 2026.12.23 18:00:02 ] (notify) Ünïcode\n", new UTF8Encoding(mark));
            using var tail = new LogTail(path);
            var lines = tail.ReadNewLines();
            Expect($"game log: UTF-8 {(mark ? "with" : "without")} a mark", Rules.HasListener(lines) && lines[^1].EndsWith("Ünïcode", StringComparison.Ordinal));
        }

        Expect("times are read as UTC", Rules.TimeOf("[ 2026.12.23 18:00:02 ] x") == DateTimeOffset.Parse("2026-12-23T18:00:02Z", CultureInfo.InvariantCulture));
    }

    // Read from the folder itself. FileInfo.Length would ask the file and get the right answer.
    private static long Listed(string folder) => new DirectoryInfo(folder).EnumerateFiles("Local_*").Single().Length;

    private static Process StartWriter(string path)
    {
        var start = new ProcessStartInfo(Environment.ProcessPath!) { RedirectStandardInput = true, RedirectStandardOutput = true };
        if (Path.GetFileNameWithoutExtension(Environment.ProcessPath!) == "dotnet")
        {
            start.ArgumentList.Add(typeof(SelfTest).Assembly.Location);
        }

        foreach (string argument in new[] { "write", path })
        {
            start.ArgumentList.Add(argument);
        }

        return Process.Start(start)!;
    }

    public static int Write(string path)
    {
        using var file = new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.ReadWrite | FileShare.Delete, 1);
        while (Console.ReadLine() is { } text)
        {
            file.Write(Convert.FromBase64String(text));
            file.Flush(); // to the operating system, not to the disk
            Console.WriteLine("written");
        }

        return 0;
    }

    private static void Expect(string what, bool ok)
    {
        _passed &= ok;
        Console.WriteLine($"{(ok ? "pass" : "FAIL")}  {what}");
    }
}
