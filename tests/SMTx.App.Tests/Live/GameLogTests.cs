using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Threading;
using Avalonia.VisualTree;
using SMTx.App.GameLog;
using SMTx.App.Resources;
using SMTx.App.Settings;
using SMTx.Core.ClientLogs;
using SMTx.Tests.Shared;

namespace SMTx.App.Tests.Live;

public sealed class GameLogTests
{
    private const string Joining = "Attempting to join a channel", Quitting = "Are you sure you want to quit the game?";
    private const string Price = "The price you have chosen is 682.89% above regional average. Are you sure you want to pay this price?";

    [Theory]
    [InlineData("hint", Joining, GameLogCategory.System)]
    [InlineData("question", Quitting, GameLogCategory.System)]
    [InlineData("warning", Price, GameLogCategory.Market)] // the category that EVE gives it
    [InlineData("combat", "57 from Example Hostile - Hits", GameLogCategory.Combat)]
    [InlineData("None", "Jumping from Jita to Perimeter", GameLogCategory.Navigation)]
    [InlineData("None", "Undocking from Jita IV to Jita solar system.", GameLogCategory.Navigation)]
    [InlineData("notify", "Autopilot jumping to Perimeter", GameLogCategory.Navigation)]
    [InlineData("notify", "Your cloak deactivates due to proximity to a nearby Stargate.", GameLogCategory.Warning)]
    [InlineData("warning", "Something in any language", GameLogCategory.Warning)]
    [InlineData("notify", "Example Pilot says: jumping from 100% danger", GameLogCategory.Other)]
    [InlineData("", "", GameLogCategory.Other)]
    public void Only_what_is_certain_gets_a_category(string kind, string text, GameLogCategory category) => Assert.Equal(category, GameLogLook.Of(Line(kind, text)));

    [Theory]
    [InlineData("warning", Price, "682.89%")]
    [InlineData("warning", "The price you have chosen is 1.234,5 % above", "1.234,5 %")]
    [InlineData("warning", "The price you have chosen is very high", null)]
    [InlineData("notify", "Shield at 25%", null)]
    public void The_percentage_of_a_price_stands_out_and_no_text_changes(string kind, string text, string? value)
    {
        var item = new GameLogItem(1, Line(kind, text), false);
        Assert.Equal(value, item.Words.SingleOrDefault(word => word.IsValue)?.Text);
        Assert.Equal(text, string.Concat(item.Words.Select(word => word.Text)));
    }

    [Fact]
    public void Repeats_are_grouped_by_character_text_time_and_category()
    {
        var feed = new GameLogFeed();
        feed.Reset([], new());
        var first = Add(feed, 1, Joining, 0);
        Add(feed, 2, Joining, 2, "Other");
        Add(feed, 3, Joining, 9);
        var other = Add(feed, 4, "Ship stopping", 10);
        Add(feed, 5, "Ship stopping", 11);
        Assert.Equal([5, 4, 3, 2], feed.Rows.Select(row => row.Newest.Id));
        var group = Assert.IsType<GameLogGroup>(feed.Rows[2]);
        Assert.Equal([3, 1], group.Items.Select(item => item.Id));

        // The ten seconds count from the last message, not the first. The group moves to the top and stays expanded.
        feed.Toggle(group);
        Add(feed, 6, Joining, 19);
        Assert.Equal([group, group.Items[0], group.Items[1], first], feed.Rows.Take(4));
        Add(feed, 7, Joining, 30);
        Assert.Equal(7, Assert.IsType<GameLogItem>(feed.Rows[0]).Id);

        // The oldest are removed one by one until only one is left.
        feed.Remove(first);
        feed.Remove(group.Items[^1]);
        Assert.Equal([7, 6, 5, 4, 2], feed.Rows.Select(row => row.Newest.Id));
        Assert.All(feed.Rows, row => Assert.False(row.IsPart || row.IsGroup));

        var events = feed.Rows.Select(row => row.Newest).Reverse().ToList();
        feed.Reset(events, new(GroupAll: true));
        Assert.Equal([5, 4], Assert.Single(feed.Rows.OfType<GameLogGroup>()).Items.Select(item => item.Id));
        feed.Reset(events, new(Group: false, GroupAll: true));
        Assert.Equal(5, feed.Rows.OfType<GameLogItem>().Count());
        Assert.False(other.IsPart);
    }

    [Fact]
    public void Rows_that_come_and_go_one_by_one_are_the_same_as_all_at_once()
    {
        var random = new Random(7);
        var (feed, all) = (new GameLogFeed(), new List<GameLogItem>());
        feed.Reset([], new());
        for (int i = 0; i < 1500; i++)
        {
            all.Add(Add(feed, i, random.Next(2) == 0 ? Joining : Quitting, i * 4, random.Next(2) == 0 ? "A" : "B"));
            if (random.Next(4) == 0 && feed.Rows.OfType<GameLogGroup>().ToList() is { Count: > 0 } groups)
            {
                feed.Toggle(groups[random.Next(groups.Count)]);
            }

            if (all.Count > 40)
            {
                feed.Remove(all[0]);
                all.RemoveAt(0);
            }

            Assert.Equal(all.Select(item => item.Id).Order(), feed.Rows.SelectMany(row => row is GameLogGroup group ? group.Items : row.IsPart ? [] : [row.Newest]).Select(item => item.Id).Order());
            foreach (var group in feed.Rows.OfType<GameLogGroup>().ToList())
            {
                int at = feed.Rows.IndexOf(group);
                Assert.Equal(group.IsExpanded ? group.Items : [], feed.Rows.Skip(at + 1).TakeWhile(row => row.IsPart));
            }

            Assert.Equal(feed.Rows.Where(row => !row.IsPart).Select(row => row.Newest.Id).OrderDescending(), feed.Rows.Where(row => !row.IsPart).Select(row => row.Newest.Id));
        }

        // Applying a filter and removing it again keeps expanded groups expanded.
        var before = feed.Rows.Select(row => (row.Newest.Id, row.IsGroup)).ToList();
        feed.Reset(all.Where(item => item.Character == "A").ToList(), new());
        feed.Reset(all, new());
        Assert.Contains(before, row => row.IsGroup);
        Assert.Equal(before, feed.Rows.Select(row => (row.Newest.Id, row.IsGroup)));
    }

    [AvaloniaFact]
    public void Filters_combine_and_leave_nothing_out_for_good()
    {
        using var session = new LiveSession();
        using var second = session.Logs.Play(FakeLogs.Other, FakeLogs.OtherId);
        session.App.Time.Advance(2);
        var log = Log(session);
        session.Happen("warning", Price);
        session.Happen("hint", Joining);
        second.Event("notify", "Ship stopping");
        session.App.Time.Advance(1);
        Assert.Equal(["Ship stopping", Joining, Price], log.Items.Select(item => item.Text));
        Assert.Equal("Events: 3", log.Count);
        Assert.Equal([null, FakeLogs.Pilot, FakeLogs.Other], log.Characters.Select(choice => choice.Name));

        log.Character = log.Characters.Single(choice => choice.Name == FakeLogs.Pilot);
        Assert.Equal(("Events: 2 of 3", true), (log.Count, log.HasChoices));
        log.Category = log.Categories.Single(choice => choice.Category == GameLogCategory.Market);
        Assert.Equal([Price], log.Items.Select(item => item.Text));
        log.Search = "nothing like it";
        Assert.Equal(Strings.GameLogAllHidden, log.Empty);
        log.ClearFiltersCommand.Execute(null);
        Assert.Equal((3, false, null), (log.Items.Count, log.HasFilters, log.Empty));

        foreach (var (text, count) in new[] { ("REGIONAL", 1), ("second ex", 1), ("market", 1), ("682.89", 1), (" ", 3) })
        {
            log.Search = text;
            Assert.Equal(count, log.Items.Count);
        }

        log.HideRoutine = true;
        Assert.Equal(["Ship stopping", Price], log.Items.Select(item => item.Text));
        log.Category = log.Categories.Single(choice => choice.Category == GameLogCategory.System);
        Assert.Equal([Joining], log.Items.Select(item => item.Text));
        log.ClearFiltersCommand.Execute(null);

        // The filter also applies to lines that arrive later.
        log.SelectedRow = log.Rows.Single(row => row.Newest.Text == Price);
        log.HideSimilarCommand.Execute(null);
        Assert.Null(log.SelectedRow);
        session.Happen("warning", Price.Replace("682.89", "12.5", StringComparison.Ordinal));
        Assert.Equal(["Ship stopping"], log.Items.Select(item => item.Text));
        log.ShowHiddenCommand.Execute(null);
        Assert.Equal(3, log.Items.Count);
        Assert.Equal(4, session.Live.GameLines.Length);
    }

    [AvaloniaFact]
    public void Choices_are_saved_and_clearing_only_empties_the_list()
    {
        using var session = new LiveSession();
        var log = Log(session);
        session.Happen("hint", Joining);
        session.Happen("hint", Joining);
        var group = Assert.IsType<GameLogGroup>(Assert.Single(log.Rows));
        log.SelectedRow = group;
        log.IsDetailed = true;
        log.Clock = Strings.TimeEve;
        Assert.StartsWith("EVE ", log.SelectedRow!.Newest.FullTime, StringComparison.Ordinal);
        log.CopyWithTimeCommand.Execute(null);
        Assert.Equal(2, session.App.Services.Copied!.Split('\n').Length);
        Assert.Equal(Strings.Copied, log.Message);
        session.App.Time.Advance(5);
        Assert.Null(log.Message);

        log.Group = false;
        Assert.Equal((2, 2), (log.Rows.Count, log.Items.Count));
        Assert.Same(log.Rows[0], log.SelectedRow);
        log.Follow = false;
        Assert.Equal(new GameLogSettings(Detailed: true, Group: false, EveTime: true, Follow: false), session.App.Settings.Current.GameLog);

        log.ClearCommand.Execute(null);
        Assert.Equal((0, Strings.GameLogEmpty, null, 0), (log.Rows.Count, log.Empty, log.SelectedRow, log.NewCount));
        Assert.Contains(Joining, ReadShared(session.Game.Path), StringComparison.Ordinal);
        session.Happen("hint", Joining);
        Assert.Single(log.Rows);

        static string ReadShared(string path)
        {
            using var file = new StreamReader(new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete));
            return file.ReadToEnd();
        }
    }

    [AvaloniaFact]
    public void The_oldest_go_when_there_are_too_many()
    {
        using var session = new LiveSession();
        var log = Log(session);
        Burst(session, 150);
        var kept = log.Items[0];
        Burst(session, 100);
        Assert.Equal(200, log.Items.Count);
        Assert.Same(kept, log.Items[100]); // nothing is recreated
        Assert.Equal(session.Live.GameLines.Reverse(), log.Items.Select(item => item.Line));
        Burst(session, 300);
        Assert.Equal(session.Live.GameLines.Reverse(), log.Items.Select(item => item.Line));
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void The_list_follows_the_newest_until_the_player_reads_further_down(bool detailed)
    {
        using var session = new LiveSession(new AppSettings(GameLog: new(Detailed: detailed)));
        var log = Log(session);
        Burst(session, 100);
        var (window, view, list) = Show(log, 320);
        Assert.InRange(list.GetVisualDescendants().OfType<ListBoxItem>().Count(), 3, 40);
        var scroll = list.FindDescendantOfType<ScrollViewer>()!;

        Happen("One");
        Assert.Equal(("One", 0, 0), (Top().Text, log.NewCount, scroll.Offset.Y));

        scroll.Offset = new Vector(0, 900);
        Dispatcher.UIThread.RunJobs();
        var before = Top();
        Happen("Two");
        Happen("Three");
        Assert.Equal((before, 2, true), (Top(), log.NewCount, log.HasNew));
        Assert.True(view.FindControl<Button>("NewButton")!.IsEffectivelyVisible);
        log.ShowNewestCommand.Execute(null);
        Dispatcher.UIThread.RunJobs();
        Assert.Equal(("Three", 0), (Top().Text, log.NewCount));

        // With following turned off, the list does not move, even when it is at the top.
        log.Follow = false;
        Dispatcher.UIThread.RunJobs();
        Happen("Four");
        Assert.Equal(("Three", 1), (Top().Text, log.NewCount));
        scroll.Offset = default;
        Dispatcher.UIThread.RunJobs();
        Assert.Equal(("Four", 0), (Top().Text, log.NewCount));
        Happen("Five");
        log.Follow = true;
        Dispatcher.UIThread.RunJobs();
        Assert.Equal(("Five", 0), (Top().Text, log.NewCount));
        window.Close();

        void Happen(string text)
        {
            session.Happen("notify", text);
            Dispatcher.UIThread.RunJobs();
        }

        (string Text, double Y) Top()
        {
            var row = list.GetVisualDescendants().OfType<ListBoxItem>().Where(row => YOf(row) + row.Bounds.Height > 1).MinBy(YOf)!;
            return (((GameLogRow)row.DataContext!).Newest.Text, Math.Round(YOf(row)));
        }

        double YOf(ListBoxItem row) => row.TranslatePoint(default, list)!.Value.Y;
    }

    [AvaloniaFact]
    public void A_group_that_gets_another_event_does_not_take_the_reader_along()
    {
        using var session = new LiveSession();
        var log = Log(session);
        Burst(session, 30);
        session.Happen("hint", Joining);
        session.Happen("hint", Joining);
        Burst(session, 6);
        var (window, _, list) = Show(log, 320);
        window.Height = 700;
        Dispatcher.UIThread.RunJobs();
        list.FindDescendantOfType<ScrollViewer>()!.Offset = new Vector(0, list.ContainerFromIndex(6)!.Bounds.Y);
        Dispatcher.UIThread.RunJobs();
        double y = YOf(log.Rows[7]);
        var next = log.Rows[7];
        session.Happen("hint", Joining);
        Dispatcher.UIThread.RunJobs();
        Assert.IsType<GameLogGroup>(log.Rows[0]);
        Assert.Equal(y, YOf(next), 1.0);
        window.Close();

        double YOf(GameLogRow row) => list.ContainerFromItem(row)!.TranslatePoint(default, list)!.Value.Y;
    }

    [AvaloniaFact]
    public void Clicks_and_keys_select_open_copy_and_search()
    {
        using var session = new LiveSession();
        var log = Log(session);
        session.Happen("warning", Price);
        session.Happen("hint", Joining);
        session.Happen("hint", Joining);
        var (window, view, list) = Show(log, 420);

        Click(0);
        Assert.Equal((3 + 1, true), (log.Rows.Count, log.HasSelection));
        window.KeyPressQwerty(PhysicalKey.ArrowLeft, RawInputModifiers.None);
        Assert.Equal(2, log.Rows.Count);
        Dispatcher.UIThread.RunJobs();
        Assert.Same(log.Rows[0], list.SelectedItem);

        Click(1);
        Assert.Equal(Price, view.GetVisualDescendants().OfType<SelectableTextBlock>().Single(text => text.Name == "FullText").Text);
        window.KeyPressQwerty(PhysicalKey.C, RawInputModifiers.Control);
        Assert.Equal(Price, session.App.Services.Copied);
        Click(0);
        Click(0);
        Assert.Equal(Joining, session.App.Services.Copied);
        Assert.Equal(2, log.Rows.Count);

        Click(1, MouseButton.Right);
        Assert.True(list.ContextFlyout!.IsOpen);
        Assert.Equal((Price, "Only Market"), (log.SelectedRow!.Newest.Text, log.OnlyCategoryText));
        list.ContextFlyout.Hide();
        view.FindControl<Button>("MoreButton")!.Flyout!.ShowAt(view.FindControl<Button>("MoreButton")!);
        Dispatcher.UIThread.RunJobs();
        log.OnlyCategoryCommand.Execute(null);
        Assert.Single(log.Rows);
        list.ContextFlyout.Hide();
        Dispatcher.UIThread.RunJobs();

        list.ContainerFromIndex(0)!.Focus();
        window.KeyPressQwerty(PhysicalKey.F, RawInputModifiers.Control);
        Assert.True(view.FindControl<TextBox>("SearchBox")!.IsFocused);
        window.KeyTextInput("zzz");
        Assert.Empty(log.Rows);
        window.KeyPressQwerty(PhysicalKey.Escape, RawInputModifiers.None);
        Assert.Single(log.Rows);
        window.Close();

        void Click(int index, MouseButton button = MouseButton.Left)
        {
            var place = list.ContainerFromIndex(index)!.TranslatePoint(new(150, 12), window)!.Value;
            window.MouseDown(place, button);
            window.MouseUp(place, button);
            Dispatcher.UIThread.RunJobs();
        }
    }

    [AvaloniaTheory]
    [InlineData(260, false)]
    [InlineData(420, true)]
    [InlineData(700, false)]
    public void Messages_wrap_the_value_has_its_colour_and_important_ones_are_bold(double width, bool detailed)
    {
        using var session = new LiveSession(new AppSettings(GameLog: new(Detailed: detailed)));
        var log = Log(session);
        session.Happen("notify", "Your cloak deactivates due to proximity to a nearby Stargate.");
        session.Happen("warning", Price);
        var (window, view, list) = Show(log, width);
        var texts = list.GetVisualDescendants().OfType<GameLogText>().ToList();
        Assert.True(texts[0].TextLayout.TextLines.Count > 1);
        var value = texts[0].Inlines!.OfType<Avalonia.Controls.Documents.Run>().Single(run => run.Text == "682.89%");
        Assert.True(view.TryFindResource("EventHostile", view.ActualThemeVariant, out object? colour));
        Assert.Same(colour, value.Foreground);
        Assert.Equal(Avalonia.Media.FontWeight.Bold, texts[1].FontWeight);
        window.Close();
    }

    public static TheoryData<bool, string, double> Sizes => new MatrixTheoryData<bool, string, double>([false, true], ["en", "de", "ru"], [1, 1.5]);

    [AvaloniaTheory]
    [MemberData(nameof(Sizes))]
    public void Everything_fits_at_every_width(bool detailed, string language, double textSize)
    {
        using var session = new LiveSession(new AppSettings(GameLog: new(Detailed: detailed)));
        Strings.Culture = System.Globalization.CultureInfo.GetCultureInfo(language);
        Application.Current!.Resources["ControlContentThemeFontSize"] = 14 * textSize;
        Application.Current.Resources["SmallFontSize"] = 12 * textSize;
        try
        {
            using var log = new GameLogViewModel("game-log", session.Live, session.App.Navigation, session.App.Settings, session.App.Panel<SMTx.App.Maps.MapViewModel>("map").Actions);
            session.Happen("warning", Price);
            session.Happen("hint", Joining);
            session.Happen("hint", Joining);
            log.Toggle((GameLogGroup)log.Rows[0]);
            log.SelectedRow = log.Rows[^1];
            var (window, _, list) = Show(log, 240);
            log.IsAtNewest = false;
            foreach (int width in new[] { 240, 320, 420, 600, 1000 })
            {
                window.Width = width;
                Dispatcher.UIThread.RunJobs();
                var scroll = list.FindDescendantOfType<ScrollViewer>()!;
                Assert.True(scroll.Extent.Width <= scroll.Viewport.Width, $"scrolls sideways at {width}");
                foreach (var control in window.GetVisualDescendants().OfType<Control>().Where(control => control.IsEffectivelyVisible && control is Button or ComboBox or TextBox or TextBlock || control.Classes.Contains("badge"))
                    .Where(control => control is TextBox || control.FindAncestorOfType<TextBox>() is null)) // a text box clips its own text
                {
                    double right = control.TranslatePoint(new(control.Bounds.Width, 0), window)!.Value.X;
                    Assert.True(right <= width + 1, $"{control} {(control as TextBlock)?.Text} {string.Join('.', control.Classes)} ends at {right} of {width}");
                }

                Assert.True(window.GetVisualDescendants().OfType<TextBox>().Single(box => box.Name == "SearchBox").Bounds.Width >= 70, $"no room to search at {width}");
            }

            window.Close();
        }
        finally
        {
            Strings.Culture = System.Globalization.CultureInfo.GetCultureInfo("en");
            Application.Current.Resources["ControlContentThemeFontSize"] = 14.0;
            Application.Current.Resources["SmallFontSize"] = 12.0;
        }
    }

    private static GameLogViewModel Log(LiveSession session) => session.App.Panel<GameLogViewModel>("game-log");

    private static GameLine Line(string kind, string text, double seconds = 0, string listener = FakeLogs.Pilot) =>
        new(listener, null, DateTimeOffset.UnixEpoch.AddSeconds(seconds), false, kind, text, false);

    private static GameLogItem Add(GameLogFeed feed, long id, string text, double seconds, string listener = FakeLogs.Pilot)
    {
        var item = new GameLogItem(id, Line("hint", text, seconds, listener), false);
        feed.Add(item);
        return item;
    }

    private static void Burst(LiveSession session, int count)
    {
        for (int i = 0; i < count; i++)
        {
            session.Game.Event("notify", $"Example message {i}");
        }

        session.App.Time.Advance(1);
    }

    private static (Window Window, GameLogView View, ListBox List) Show(GameLogViewModel log, double width)
    {
        var view = new GameLogView { DataContext = log };
        var window = new Window { Width = width, Height = 500, Content = view };
        window.Show();
        Dispatcher.UIThread.RunJobs();
        return (window, view, view.FindControl<ListBox>("List")!);
    }
}
