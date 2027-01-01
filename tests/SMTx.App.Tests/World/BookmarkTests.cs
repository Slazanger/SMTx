using SkiaSharp;
using SMTx.App.Alerts;
using SMTx.App.Details;
using SMTx.App.Resources;
using SMTx.App.Settings;
using SMTx.App.Tests.Live;
using SMTx.App.World;
using SMTx.Core.Alerts;
using SMTx.Map;
using SMTx.Tests.Shared;

namespace SMTx.App.Tests.World;

public sealed class BookmarkTests
{
    private readonly FakeWeb _web = FakeNewEden.Make();

    [Fact]
    public void A_bookmark_is_made_changed_listed_and_removed()
    {
        var app = new TestApp();
        var (details, list) = (app.Panel<DetailsViewModel>("details"), app.Panel<BookmarksViewModel>("bookmarks"));
        Assert.False(details.Actions.ToggleBookmarkCommand.CanExecute(null));
        app.Navigation.Select(FakeNewEden.Tama);
        Assert.Equal((Strings.AddBookmark, false, true), (details.Actions.BookmarkText, details.Bookmark.Exists, list.IsEmpty));
        details.Actions.ToggleBookmarkCommand.Execute(null);
        details.Bookmark.Colour = details.Bookmark.Colours.Single(choice => choice.Name == "Blue");
        details.Bookmark.Note = "Watch the gate ";
        details.Bookmark.Alerts = true;

        Assert.Equal(new Bookmark(FakeNewEden.Tama.Value, "#4DA6FF", "Watch the gate ", true), Assert.Single(app.Settings.Current.Bookmarks!));
        Assert.Equal(new BookmarkMark(FakeNewEden.Tama, new SKColor(0xFF4DA6FF)), Assert.Single(app.Maps.Map("map").Live.Bookmarks));
        Assert.Equal(("Tama", "Watch the gate\nAlerts are on", "The Citadel"), (list.Items[0].Title, list.Items[0].Text, list.Items[0].Side));

        app.Navigation.Select(FakeNewEden.Jita);
        Assert.Equal((false, ""), (details.Bookmark.Exists, details.Bookmark.Note));
        details.Bookmark.Note = "nothing to write it on";
        Assert.Single(app.Settings.Current.Bookmarks!);

        // Bookmarks are there after a restart, before anything else happens.
        var next = new TestApp(app.Settings.Current);
        Assert.Single(next.Maps.Map("map").Live.Bookmarks);
        list.Items[0].Open!.Execute(null);
        Assert.Empty(app.Maps.Map("map").Live.Bookmarks);
        Assert.True(list.IsEmpty);
    }

    [Fact]
    public void Only_bookmarks_with_alerts_alert()
    {
        using var session = new LiveSession(_web, new AppSettings { Bookmarks = [new(FakeNewEden.Tama.Value, Alerts: true), new(FakeNewEden.Claimed.Value)] }, [.. AlertRule.ForBookmarks]);
        var alerts = new List<Alert>();
        session.App.Alerts.Alerted += alerts.Add;
        session.App.Time.Advance(1);
        session.Say("1DQ1-A +3");
        Assert.Empty(alerts);
        session.Say("Tama +3");
        Assert.Equal((AlertTrigger.Report, FakeNewEden.Tama), (Assert.Single(alerts).Trigger, alerts[0].System!.Value));

        _web.Kill(session.App, 1000, FakeNewEden.Claimed, minutesAgo: 0);
        _web.Kill(session.App, 1001, FakeNewEden.Tama, minutesAgo: 20, victim: 90000008); // arrived late
        _web.Kill(session.App, 1002, FakeNewEden.Tama, minutesAgo: 0, victim: 90000009);
        session.App.Time.Advance(20);
        Assert.Equal(1002, alerts.Single(alert => alert.Trigger == AlertTrigger.Kill).Kill!.Id);
        var shown = session.Notifier.Shown[^1];
        Assert.StartsWith("Kill in Tama, ", shown.Title, StringComparison.Ordinal);
        Assert.Equal("Rifter, attackers: 1", shown.Text);
        shown.Open();
        Assert.Equal(FakeNewEden.Tama, session.App.Navigation.Selected);
    }

    [Fact]
    public void Rules_that_were_saved_earlier_get_the_new_ones_once()
    {
        AlertRule own = new("own", AlertTrigger.Report);
        var app = new TestApp(new AppSettings { Alerts = new AlertSettings(Rules: [own]) }, new Platform(Panels.Capabilities.ClientLogs));
        var panel = app.Options<AlertsViewModel>("alerts");
        Assert.Equal(["own", "bookmark-report", "bookmark-kill"], panel.Rules.Select(item => item.Rule.Id));
        Assert.Equal((true, false, true), (panel.Rules[2].HasPlace, panel.Rules[2].HasTexts, panel.Rules[2].HasArea));
        panel.Rules[2].RemoveCommand.Execute(null);
        Assert.Equal(["own", "bookmark-report"], app.Settings.Current.Alerts.ActiveRules.Select(rule => rule.Id));
    }

    [Fact]
    public void The_bar_for_the_last_hour_moves_with_it_and_says_what_the_map_shows()
    {
        var app = new TestApp(web: _web);
        var rewind = app.Shell.Rewind;
        Assert.Equal((false, Strings.RewindNow), (rewind.IsOpen, rewind.Text));
        rewind.ToggleCommand.Execute(null);
        rewind.Position = -20;
        Assert.Equal((true, -20, "The map shows 17:40 (EVE time), 20 min ago"), (rewind.IsPast, Math.Round(rewind.Position), rewind.Text));

        rewind.PlayCommand.Execute(null);
        Assert.Equal(Strings.RewindPause, rewind.PlayText);
        app.Time.Advance(3);
        Assert.InRange(rewind.Position, -17.2, -16.8);
        rewind.PlayCommand.Execute(null);
        app.Time.Advance(3);
        Assert.InRange(rewind.Position, -17.3, -16.8);
        rewind.ToggleCommand.Execute(null);
        Assert.Equal((false, false, 0), (rewind.IsOpen, rewind.IsPast, rewind.Position));
    }

    [Fact]
    public void The_find_box_changes_the_subject_of_the_map()
    {
        var app = new TestApp(web: _web);
        app.Shell.Find.OpenCommand.Execute(null);
        app.Shell.Find.Text = "adm";
        app.Shell.Find.Run();
        Assert.Equal(ValueKind.Sovereignty, app.Panel<SMTx.App.Maps.MapViewModel>("map").Value.Value);
    }
}
