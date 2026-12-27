using System.Diagnostics;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Threading;
using SMTx.App.About;
using SMTx.App.Diagnostics;
using SMTx.App.Panels;
using SMTx.Tests.Shared;

namespace SMTx.App.Tests.Diagnostics;

public sealed class AppLogTests : IDisposable
{
    private readonly string _folder = Path.Combine(Path.GetTempPath(), $"smtx-log-{Guid.NewGuid():N}");
    private readonly ManualTime _time = new();
    private readonly LogPrivacy _privacy = new(null);

    private string Current => Path.Combine(_folder, AppLog.FileName);

    private string Old => Path.Combine(_folder, AppLog.OldFileName);

    public void Dispose()
    {
        if (Directory.Exists(_folder))
        {
            Directory.Delete(_folder, recursive: true);
        }
    }

    [Fact]
    public void What_the_app_traces_is_in_the_file_at_once_also_from_before_it_was_open()
    {
        using var log = new AppLog(_time, _privacy);
        Trace.Listeners.Add(log);
        try
        {
            Trace.TraceWarning("Early {0}");
            log.Open(_folder, "SMTx 1.2.3");
            Trace.WriteLine("[Binding]An error occurred");
            Trace.TraceError("first\nsecond");
        }
        finally
        {
            Trace.Listeners.Remove(log);
        }

        string[] lines = Read(Current).Split('\n');
        Assert.EndsWith("INFO  Started: SMTx 1.2.3", lines[0], StringComparison.Ordinal);
        Assert.EndsWith("WARN  Early {0}", lines[1], StringComparison.Ordinal);
        Assert.EndsWith("ERROR first", lines[2], StringComparison.Ordinal);
        Assert.Equal("    second", lines[3]);
        Assert.Equal(3, log.Entries.Count);
    }

    [Fact]
    public void Where_the_system_ends_apps_a_missing_end_means_nothing()
    {
        Start(log => log.Write(LogLevel.Information, "Working"));
        using var log = new AppLog(_time, _privacy);
        log.Open(_folder, "SMTx", canTellEnd: false);
        Assert.DoesNotContain(log.Entries, entry => entry.Level != LogLevel.Information);
    }

    [Fact]
    public void The_next_start_tells_whether_the_app_ended_as_usual()
    {
        const string Crashed = "did not end as usual";
        Start(log => log.End());
        Start(log => log.Write(LogLevel.Error, "The app crashed: Boom"));
        Assert.DoesNotContain(Crashed, Read(Current), StringComparison.Ordinal);

        Start(log =>
        {
            Assert.Contains(log.Entries, entry => entry.Level == LogLevel.Warning && entry.Text.Contains(Crashed, StringComparison.Ordinal));
            Assert.Contains("Boom", log.Tail(10_000), StringComparison.Ordinal);
            log.End();
        });
        Start(log => Assert.Single(log.Entries));
    }

    [Fact]
    public void The_same_thing_again_and_again_takes_one_line()
    {
        Start(log =>
        {
            for (int i = 0; i < 500; i++)
            {
                log.Write(LogLevel.Warning, "No internet.");
            }

            Assert.Equal(500, log.Entries[^1].Times);
            Assert.EndsWith("(and 499 more times)\n", log.Tail(10_000), StringComparison.Ordinal);
            log.Write(LogLevel.Information, "Back.");
        });

        string[] lines = Read(Current).Split('\n', StringSplitOptions.RemoveEmptyEntries);
        Assert.Equal(4, lines.Length);
        Assert.Contains("499 more times", lines[2], StringComparison.Ordinal);
    }

    [Fact]
    public void There_are_never_more_than_two_files_of_a_limited_size()
    {
        using var log = new AppLog(_time, _privacy, most: 10_000);
        log.Open(_folder, "SMTx");
        for (int i = 0; i < 2000; i++)
        {
            log.Write(LogLevel.Information, $"Line {i} {new string('x', 50)}".Replace('x', ' ') + "end");
        }

        Assert.Equal(2, Directory.GetFiles(_folder).Length);
        Assert.InRange(new FileInfo(Current).Length, 1, 11_000);
        Assert.InRange(new FileInfo(Old).Length, 1, 11_000);
        Assert.True(log.Entries.Count <= 1000);

        string tail = log.Tail(12_000);
        Assert.InRange(tail.Length, 11_000, 12_000);
        Assert.StartsWith("20", tail, StringComparison.Ordinal); // a whole line, from the older file
        Assert.Contains("Line 1999", tail, StringComparison.Ordinal);
    }

    [Fact]
    public void Two_copies_do_not_write_over_each_other()
    {
        using var first = new AppLog(_time, _privacy);
        using var second = new AppLog(_time, _privacy);
        first.Open(_folder, "one");
        second.Open(_folder, "two", isFirst: false);
        first.Write(LogLevel.Information, "after");
        second.End();
        first.End();

        string text = Read(Current);
        Assert.Contains("Started: one", text, StringComparison.Ordinal);
        Assert.Contains("does not answer: two", text, StringComparison.Ordinal);
        Assert.Contains("after", text, StringComparison.Ordinal);
        Assert.Equal(1, text.Split(AppLog.EndMark).Length - 1);
    }

    [Fact]
    public void Without_a_file_it_still_remembers_and_says_why()
    {
        Directory.CreateDirectory(_folder);
        File.WriteAllText(Path.Combine(_folder, "taken"), "");
        using var log = new AppLog(_time, _privacy);

        log.Open(Path.Combine(_folder, "taken"), "SMTx");
        log.Write(LogLevel.Warning, "Something");

        Assert.NotNull(log.Problem);
        Assert.Contains("Something", log.Tail(1000), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(@"Access to 'C:\Users\Jane\AppData\x.json' is denied.", @"Access to '~\AppData\x.json' is denied.")]
    [InlineData(@"C:\\users\\jane\\x and C:/Users/Jane/y", @"~\\x and ~/y")]
    [InlineData(@"C:\Users\Janette\x", @"C:\Users\Janette\x")]
    [InlineData(@"\\HOMEPC\share\jane\x", @"\\{private}\share\{private}\x")]
    [InlineData("jane is a word here", "jane is a word here")]
    [InlineData("ESI /characters/2112625428/location: 403", "ESI /characters/{id}/location: 403")]
    [InlineData("zKillboard characterID/2112625428/ in 30000142", "zKillboard characterID/{id}/ in 30000142")]
    [InlineData("Authorization: Bearer abc.def", "Authorization: Bearer {secret}")]
    [InlineData("/callback/?code=abc123&state=xyz", "/callback/?code={secret}&state={secret}")]
    [InlineData("got eyJhbGciOi.eyJzdWIi.c2ln here", "got {secret} here")]
    [InlineData("client 0123456789abcdef0123456789abcdef", "client {secret}")]
    [InlineData(@"D:\EVE\logs\Chatlogs\my.secret_20261226_120000_2112625428.txt is held", @"D:\EVE\logs\Chatlogs\{EVE log}.txt is held")]
    [InlineData("Ann Bo and Ann Bo Li, not Ann Bolt", "{character} and {character}, not Ann Bolt")]
    [InlineData("   at SMTx.App.Maps.MapWorkspace.Prepare(MapData data) in D:\\a\\MapWorkspace.cs:line 41", "   at SMTx.App.Maps.MapWorkspace.Prepare(MapData data) in D:\\a\\MapWorkspace.cs:line 41")]
    public void What_is_about_the_player_is_left_out(string text, string clean)
    {
        var privacy = new LogPrivacy(@"C:\Users\Jane", "Jane", "HOMEPC");
        privacy.Hide(["Ann Bo", "Ann Bo Li"]);

        Assert.Equal(clean, privacy.Clean(text));
    }

    [Fact]
    public void A_home_folder_on_Linux_is_left_out_too() =>
        Assert.Equal("~/.config/SMTx and /home/janet", new LogPrivacy("/home/jane", "jane").Clean("/home/jane/.config/SMTx and /home/janet"));

    [Fact]
    public async Task The_tab_shows_the_newest_first_and_copies_a_report()
    {
        using var log = new AppLog(_time, _privacy);
        log.Open(_folder, "SMTx");
        log.Write(LogLevel.Warning, "Something is wrong.");
        var app = new TestApp(platform: new Platform(Log: log));
        var panel = app.Options<AppLogViewModel>(AppLogViewModel.PanelId);

        Assert.Equal("Something is wrong.", panel.Items[0].Text);
        Assert.Contains("Warning", panel.Items[0].Side, StringComparison.Ordinal);
        Assert.Equal(2, panel.Items.Count);
        panel.OnlyProblems = true;
        Assert.Single(panel.Items);

        // Later lines come once a second, while somebody looks.
        panel.Appear(true);
        log.Write(LogLevel.Error, "Worse.");
        app.Time.Advance(1);
        Assert.Equal("Worse.", panel.Items[0].Text);

        await panel.CopyCommand.ExecuteAsync(null);
        Assert.StartsWith("```\nSMTx 1.2.3\n", app.Services.Copied, StringComparison.Ordinal);
        Assert.Contains("ERROR Worse.", app.Services.Copied, StringComparison.Ordinal);
        await panel.OpenFolderCommand.ExecuteAsync(null);
        Assert.Equal(_folder, app.Services.OpenedFolder);

        app.Options<AboutViewModel>(AboutViewModel.PanelId).ShowLogCommand.Execute(null);
        Assert.Equal((true, AppLogViewModel.PanelId), (app.Shell.Options.IsOpen, app.Shell.Options.Selected.Id));
    }

    [Fact]
    public void Without_a_log_there_is_no_tab()
    {
        var app = new TestApp();

        Assert.Null(app.Shell.Options.Find(AppLogViewModel.PanelId));
        Assert.False(app.Options<AboutViewModel>(AboutViewModel.PanelId).HasLog);
    }

    [Fact]
    public void The_state_of_a_source_is_logged_when_it_changes_and_names_are_hidden()
    {
        using var log = new AppLog(_time, _privacy);
        Trace.Listeners.Add(log);
        try
        {
            var app = new TestApp();
            using var sources = new SourceLog(app.Live, app.World, app.SignIn, log.Privacy);
            Assert.DoesNotContain(log.Entries, entry => entry.Text.StartsWith("ESI", StringComparison.Ordinal));

            app.Live.SignedIn("Some Pilot", new(90000001), true);
            Trace.TraceWarning("Some Pilot is lost.");
        }
        finally
        {
            Trace.Listeners.Remove(log);
        }

        Assert.Equal("{character} is lost.", log.Entries[^1].Text);
    }

    [AvaloniaFact]
    public void The_view_shows_the_entries()
    {
        using var log = new AppLog(_time, _privacy);
        log.Write(LogLevel.Error, "Boom");
        var app = new TestApp(platform: new Platform(Log: log));
        var view = new AppLogView { DataContext = app.Options<AppLogViewModel>(AppLogViewModel.PanelId) };
        var window = new Window { Content = view, Width = 360, Height = 600 };
        window.Show();
        Dispatcher.UIThread.RunJobs();

        Assert.Equal(1, view.FindControl<ItemsControl>("EntryList")!.ItemCount);
        Assert.True(view.FindControl<Button>("CopyButton")!.Bounds.Width > 0);
        window.Close();
    }

    private void Start(Action<AppLog> run)
    {
        using var log = new AppLog(_time, _privacy);
        log.Open(_folder, "SMTx");
        run(log);
    }

    private static string Read(string path)
    {
        using var reader = new StreamReader(new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite));
        return reader.ReadToEnd();
    }
}
