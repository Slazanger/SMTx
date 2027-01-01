using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Threading;
using Avalonia.VisualTree;
using SMTx.App.Maps;
using SMTx.App.Settings;
using SMTx.App.Updates;
using SMTx.Tests.Shared;

namespace SMTx.App.Tests.Updates;

public sealed class UpdateTests
{
    private readonly FakeUpdater _updater = new() { Newest = "1.3.0" };
    private readonly SettingsService _settings = new(null, TimeProvider.System);
    private readonly ManualTime _time = new();

    [Fact]
    public async Task Nothing_is_fetched_or_installed_until_the_player_says_so()
    {
        var updates = Start();
        Assert.Equal((UpdateState.Available, "1.3.0", true), (updates.State, updates.NewVersion, updates.IsOffered));
        Assert.Null(_updater.Progress);

        var download = updates.DownloadAsync();
        _updater.Progress!(42);
        Assert.Equal((UpdateState.Downloading, 42), (updates.State, updates.Progress));
        _updater.Arrived.SetResult();
        await download;
        Assert.Equal(UpdateState.Ready, updates.State);
        Assert.Null(_updater.Installed);

        bool quit = false;
        updates.QuitRequested += () => quit = true;
        updates.Install(now: true);
        Assert.True(quit);
        Assert.Null(_updater.Installed); // only once the app has saved everything

        updates.Dispose();
        Assert.Equal(("1.3.0", true), _updater.Installed);
    }

    [Fact]
    public async Task It_can_wait_until_the_app_ends()
    {
        var updates = Start();
        _updater.Arrived.SetResult();
        await updates.DownloadAsync();
        updates.QuitRequested += () => Assert.Fail("Only when the player quits.");

        updates.Install(now: false);
        Assert.Null(_updater.Installed);
        Assert.Equal((UpdateState.Waiting, false), (updates.State, updates.IsOffered));

        updates.Dispose();
        Assert.Equal(("1.3.0", false), _updater.Installed);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Settings_are_on_the_disk_before_the_installer_starts(bool now)
    {
        string folder = Directory.CreateTempSubdirectory("smtx-update-").FullName;
        try
        {
            using var settings = new SettingsService(folder, _time);
            var updates = new UpdateService(_updater, "1.2.3", settings, _time, run => run());
            updates.Start();
            _updater.Arrived.SetResult();
            await updates.CheckAsync();
            await updates.DownloadAsync();
            updates.Install(now);

            string saved = "";
            _updater.Installing = () => saved = File.ReadAllText(Path.Combine(folder, "settings.json"));
            settings.Change(s => s with { Updates = new UpdateSettings(Skipped: "6.6.6") });
            updates.Dispose();
            Assert.Contains("6.6.6", saved, StringComparison.Ordinal);
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    [Fact]
    public async Task A_version_that_is_only_downloaded_is_not_installed_at_the_end()
    {
        var updates = Start();
        _updater.Arrived.SetResult();
        await updates.DownloadAsync();
        updates.Later();
        updates.Dispose();
        Assert.Null(_updater.Installed);
    }

    [Fact]
    public void Later_holds_until_there_is_another_one_and_skipping_holds_for_ever()
    {
        using var updates = Start();
        updates.Later();
        _time.Advance(UpdateService.Interval.TotalSeconds);
        Assert.Equal((2, false), (_updater.Checks.Count, updates.IsOffered));

        _updater.Newest = "1.4.0";
        _time.Advance(UpdateService.Interval.TotalSeconds);
        Assert.True(updates.IsOffered);

        updates.Skip();
        using var next = Start();
        Assert.Equal((UpdateState.Available, false), (next.State, next.IsOffered));

        // Checking by hand shows it anyway.
        _ = next.CheckAsync();
        Assert.True(next.IsOffered);
    }

    [Fact]
    public void Who_does_not_want_it_is_not_checked_for()
    {
        _settings.Change(s => s with { Updates = new UpdateSettings(Check: false) });
        using var updates = Start();
        _time.Advance(UpdateService.Interval.TotalSeconds);
        Assert.Empty(_updater.Checks);

        updates.ChecksByItself = true;
        Assert.Single(_updater.Checks);
    }

    [Theory]
    [InlineData("1.2.3", null, false)]
    [InlineData("1.2.3-beta.1", null, true)]
    [InlineData("1.2.3-beta.1", false, false)]
    [InlineData("1.2.3", true, true)]
    public void Versions_for_testing_go_to_those_who_have_one_or_want_them(string version, bool? chosen, bool expected)
    {
        _settings.Change(s => s with { Updates = new UpdateSettings(TestVersions: chosen) });
        using var updates = Start(version);
        Assert.Equal([expected], _updater.Checks);
    }

    [Fact]
    public async Task What_goes_wrong_is_said_and_can_be_tried_again()
    {
        _updater.Problem = "No connection.";
        using var updates = Start();
        Assert.Equal((UpdateState.Failed, "No connection.", false), (updates.State, updates.Problem, updates.IsOffered));

        _updater.Problem = null;
        await updates.CheckAsync();
        Assert.Equal(UpdateState.Available, updates.State);

        _updater.Problem = "It broke.";
        _updater.Arrived.SetResult();
        await updates.DownloadAsync();
        Assert.Equal((UpdateState.Failed, true), (updates.State, updates.IsOffered));
        _updater.Problem = null;
        await updates.DownloadAsync();
        Assert.Equal(UpdateState.Ready, updates.State);
    }

    [Fact]
    public async Task A_download_can_be_stopped()
    {
        using var updates = Start();
        var download = updates.DownloadAsync();
        updates.CancelDownload();
        await download;
        Assert.Equal(UpdateState.Available, updates.State);
    }

    [AvaloniaFact]
    public async Task The_bar_leads_through_it_and_the_window_closes_for_the_new_version()
    {
        _settings.Change(s => s with { Language = "en", Desktop = new(CloseToTray: true) });
        using var ui = new TestUi();
        var main = ui.Start(run => new MainWindowViewModel("1.2.3", _settings, new FakeServices(), new Platform(Tray: new FakeTray(), Updater: _updater), run));
        var window = new MainWindow(main, _settings, new FakeTray());
        window.Show();
        await main.LoadAsync(ShippedMapData.Load, TestContext.Current.CancellationToken);
        Dispatcher.UIThread.RunJobs();
        Assert.Equal("SMTx 1.3.0 is available. You have 1.2.3.", Find<TextBlock>("UpdateBarText").Text);
        Assert.True(Find<Border>("UpdateBar").IsVisible);
        Assert.False(Find<Button>("InstallButton").IsVisible);

        Click("DownloadButton");
        Assert.True(Find<Button>("CancelButton").IsVisible);
        _updater.Arrived.SetResult();
        Dispatcher.UIThread.RunJobs();
        Assert.True(Find<Button>("InstallAtEndButton").IsVisible);

        bool closed = false;
        window.Closed += (_, _) => closed = true;
        Click("InstallButton");
        Assert.True(closed); // it does not hide in the tray
        main.Dispose();
        Assert.Equal(("1.3.0", true), _updater.Installed);

        T Find<T>(string name)
            where T : Control => window.GetVisualDescendants().OfType<T>().First(control => control.Name == name);

        void Click(string name)
        {
            Find<Button>(name).Command!.Execute(null);
            Dispatcher.UIThread.RunJobs();
        }
    }

    [Fact]
    public void A_copy_that_cannot_update_says_where_new_versions_are()
    {
        using var updates = new UpdateService(null, "1.2.3", _settings, _time, run => run());
        updates.Start();
        using var view = new UpdateViewModel(updates, new FakeServices());
        Resources.Strings.Culture = System.Globalization.CultureInfo.GetCultureInfo("en");
        Assert.Equal((false, false, false), (view.CanUpdate, view.CanCheck, view.IsOffered));
        Assert.Contains("cannot update itself", view.Text, StringComparison.Ordinal);
    }

    private UpdateService Start(string version = "1.2.3")
    {
        var updates = new UpdateService(_updater, version, _settings, _time, run => run());
        updates.Start();
        return updates;
    }
}
