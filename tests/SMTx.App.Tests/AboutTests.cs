using System.Diagnostics;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Threading;
using SMTx.App.About;

namespace SMTx.App.Tests;

public sealed class AboutTests
{
    private readonly TestApp _app = new();

    private AboutViewModel About => _app.Options<AboutViewModel>(AboutViewModel.PanelId);

    private LicencesViewModel Licences => _app.Options<LicencesViewModel>(LicencesViewModel.PanelId);

    [Fact]
    public void Every_licence_can_be_read()
    {
        Assert.StartsWith("MIT License", Licences.Licence.Text, StringComparison.Ordinal);
        Assert.All(Licences.Licences, licence => Assert.True(licence.Text.Length > 100, licence.Name));
        Assert.Contains(Licences.Licences, licence => licence.Text.Contains("trademarks of CCP hf", StringComparison.Ordinal));
    }

    [Fact]
    public async Task The_details_for_a_report_say_nothing_about_the_player()
    {
        await About.CopyDetailsCommand.ExecuteAsync(null);

        string details = _app.Services.Copied!;
        Assert.Contains($"SMTx {About.Version}", details, StringComparison.Ordinal);
        Assert.DoesNotContain(Environment.MachineName, details, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(4, details.Split('\n').Length);

        await About.ReportCommand.ExecuteAsync(null);
        Assert.Equal("https://github.com/Slazanger/SMTx/issues/new/choose", _app.Services.Opened!.AbsoluteUri);
        Assert.Empty(_app.Services.Opened.Query);
    }

    [AvaloniaFact]
    public void The_author_is_shown_with_a_link_to_the_discord_server()
    {
        var view = new AboutView { DataContext = About };
        var window = new Window { Content = view, Width = 400, Height = 600 };
        window.Show();
        Dispatcher.UIThread.RunJobs();

        var old = view.FindControl<Image>("OldPicture")!;
        var portrait = view.FindControl<Image>("PortraitPicture")!;
        Assert.NotNull(old.Source);
        Assert.NotNull(portrait.Source);
        Assert.Equal(old.Bounds.Y, portrait.Bounds.Y);
        Assert.True(portrait.Bounds.X >= old.Bounds.Right);

        view.FindControl<HyperlinkButton>("DiscordButton")!.Command!.Execute(null);
        Assert.Equal("https://discord.gg/QSuJjNn", _app.Services.Opened!.AbsoluteUri);
        window.Close();
    }

    [Fact]
    public void Servers_are_told_an_address_that_anybody_can_open() =>
        Assert.Equal($"SMTx/1.2.3 (+{PublicSite.Home})", SMTx.Eve.Web.WebSender.NameFor("1.2.3"));

    [AvaloniaFact]
    public void The_longest_licence_is_shown_without_a_long_wait()
    {
        var view = new LicencesView { DataContext = Licences };
        var window = new Window { Content = view, Width = 500, Height = 700 };
        window.Show();
        var watch = Stopwatch.StartNew();
        Licences.Licence = Licences.Licences.MaxBy(licence => licence.Text.Length)!;
        Dispatcher.UIThread.RunJobs();
        window.UpdateLayout();
        TestContext.Current.SendDiagnosticMessage($"{Licences.Licence.Text.Length} characters in {watch.ElapsedMilliseconds} ms");

        Assert.True(view.FindControl<SelectableTextBlock>("LicenceText")!.Bounds.Height > 5000);
        Assert.True(watch.Elapsed < TimeSpan.FromSeconds(10), $"{watch.Elapsed}");
        window.Close();
    }
}
