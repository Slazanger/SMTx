using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Threading;
using Avalonia.VisualTree;
using SMTx.App.Events;
using SMTx.App.Intel;
using SMTx.App.Resources;
using SMTx.App.Tests.World;
using SMTx.Core.Maps;
using SMTx.Tests.Shared;

namespace SMTx.App.Tests.Live;

public sealed class IntelPanelTests
{
    private static readonly SystemId Perimeter = new(30000144), Amarr = new(30002187);

    private readonly FakeWeb _web = FakeNewEden.Make();

    [AvaloniaFact]
    public void Every_mode_shows_the_same_events_and_the_mode_is_remembered()
    {
        using var session = new LiveSession(_web);
        var intel = session.App.Panel<IntelViewModel>("intel");
        Assert.Equal(EventMode.Compact, intel.List.Mode);
        session.Say("Perimeter +3");
        session.Say("Amarr loki", "Other Scout");
        var items = intel.Items;

        intel.List.IsFeed = true;
        Assert.Equal((EventMode.Feed, false), (intel.List.Mode, intel.List.IsCompact));
        Assert.Same(items, intel.Items);
        Assert.Equal(items, intel.List.Rows);
        intel.List.IsGrouped = true;
        Assert.Same(items, intel.Items);

        Assert.Equal(EventMode.Grouped, session.App.Settings.Current.Feed.Mode);
        Assert.Equal(EventMode.Grouped, new TestApp(session.App.Settings.Current, new Platform(SMTx.App.Panels.Capabilities.ClientLogs, null)).Panel<IntelViewModel>("intel").List.Mode);
    }

    [AvaloniaFact]
    public void Groups_stay_open_when_events_come_and_follow_the_order()
    {
        using var session = new LiveSession(_web);
        var intel = session.App.Panel<IntelViewModel>("intel");
        intel.List.Mode = EventMode.Grouped;
        session.Say("Perimeter +3");
        session.Say("Amarr loki", "B");
        Assert.Equal(["Amarr", "Perimeter"], Groups());
        var group = Assert.IsType<EventGroup>(intel.List.Rows[1]);
        intel.List.Toggle(group);
        Assert.Equal(3, intel.List.Rows.Count);

        session.Say("Perimeter clear", "C");
        session.Say("no idea where +2", "D");
        Assert.Equal([Strings.IntelNoSystem, "Perimeter", "Amarr"], Groups());
        Assert.Same(group, intel.List.Rows[1]);
        Assert.Equal((true, 2, "1j"), (group.IsExpanded, group.Count, group.Jumps));
        Assert.Equal([EventKind.Hostile, EventKind.Clear], group.Kinds.Select(kind => kind.Kind));
        Assert.Equal(["C", session.Live.Intel.Reports[0].Sender], intel.List.Rows.OfType<EventItem>().Select(item => item.Sender));

        intel.NearestFirst = true;
        Assert.Equal(["Amarr", "Perimeter", Strings.IntelNoSystem], Groups());
        Assert.True(group.IsExpanded);

        IEnumerable<string> Groups() => intel.List.Rows.OfType<EventGroup>().Select(row => row.Name);
    }

    [AvaloniaFact]
    public void Kinds_and_times_can_be_filtered_and_time_goes_on()
    {
        using var session = new LiveSession(_web);
        var intel = session.App.Panel<IntelViewModel>("intel");
        session.Say("Perimeter +3");
        session.App.Time.Advance(240);
        session.Say("Amarr clear", "B");
        _web.Kill(session.App, 1000, FakeNewEden.Perimeter, minutesAgo: 0);
        _web.Kill(session.App, 1001, FakeNewEden.Perimeter, minutesAgo: 0, ship: 670);
        session.App.Time.Advance(30);
        Assert.Equal([EventKind.ShipLost, EventKind.PodLost, EventKind.Hostile, EventKind.Clear], intel.Items.Select(item => item.Kind).Order());
        Assert.False(intel.HasFilters);

        intel.Kind = intel.Kinds.Single(choice => choice.Kind == EventKind.PodLost);
        Assert.Equal([-1001], intel.Items.Select(item => item.Id));
        Assert.True(intel.HasFilters);
        intel.Kind = intel.Kinds[0];

        intel.Time = intel.Times.Single(choice => choice.Minutes == 5);
        Assert.Equal(4, intel.Items.Count);
        session.App.Time.Advance(40);
        Assert.DoesNotContain(intel.Items, item => item.Kind == EventKind.Hostile);
        intel.Time = intel.Times[0];
        Assert.Equal(4, intel.Items.Count);
    }

    [AvaloniaFact]
    public void Only_rows_that_are_different_change_and_the_selection_stays()
    {
        using var session = new LiveSession(_web);
        var intel = session.App.Panel<IntelViewModel>("intel");
        var (window, list) = Show(intel, 400);
        session.Say("Perimeter +3");
        session.Say("Amarr loki", "B");
        Dispatcher.UIThread.RunJobs();
        var (rows, amarr) = (intel.List.Rows, intel.List.Rows[0]);
        list.SelectedIndex = 1;
        Assert.Equal(Perimeter, session.App.Navigation.Selected);
        session.App.Navigation.Select(null);

        int steps = 0;
        rows.CollectionChanged += (_, _) => steps++;
        session.Say("Tama clear", "C");
        Dispatcher.UIThread.RunJobs();
        Assert.Equal((1, 3), (steps, rows.Count));
        Assert.Same(rows, intel.List.Rows);
        Assert.Same(amarr, rows[1]);
        Assert.Same(rows[2], list.SelectedItem);

        // More details update the same report and move it up.
        session.Say("loki");
        Dispatcher.UIThread.RunJobs();
        Assert.Equal((0, "Perimeter"), (list.SelectedIndex, ((EventItem)list.SelectedItem!).Place));
        Assert.Same(list.SelectedItem, intel.List.SelectedRow);

        // Changing the mode does not lose the selection either, and none of this selects anything on the map.
        intel.List.Mode = EventMode.Feed;
        Dispatcher.UIThread.RunJobs();
        Assert.Equal(0, list.SelectedIndex);
        Assert.Null(session.App.Navigation.Selected);
        window.Close();
    }

    [AvaloniaTheory]
    [InlineData(EventMode.Compact)]
    [InlineData(EventMode.Feed)]
    [InlineData(EventMode.Grouped)]
    public void One_click_selects_two_go_there_and_buttons_do_only_what_they_say(EventMode mode)
    {
        using var session = new LiveSession(_web);
        var intel = session.App.Panel<IntelViewModel>("intel");
        intel.List.Mode = mode;
        session.Say("Amarr +3 https://example.com/scan");
        if (mode == EventMode.Grouped)
        {
            intel.List.Toggle((EventGroup)intel.List.Rows[0]);
        }

        SystemId? shown = null;
        session.App.Navigation.SystemRequested += system => shown = system;
        var (window, list) = Show(intel, 400);
        var row = list.ContainerFromIndex(intel.List.Rows.Count - 1)!;

        var buttons = row.GetVisualDescendants().OfType<Button>().Where(button => button.IsEffectivelyVisible).ToList();
        Click(buttons[1]);
        Assert.Equal("https://example.com/scan", session.App.Services.Opened?.ToString());
        Assert.Null(session.App.Navigation.Selected);

        Click(row);
        Assert.Equal((Amarr, null), (session.App.Navigation.Selected, shown));
        session.App.Navigation.Select(Perimeter);
        Click(row);
        Assert.Equal((Amarr, Amarr), (session.App.Navigation.Selected, shown));

        shown = null;
        window.KeyPressQwerty(PhysicalKey.Enter, RawInputModifiers.None);
        Assert.Equal(Amarr, shown);

        session.App.Navigation.Select(Perimeter);
        Click(row, MouseButton.Right);
        Assert.True(list.ContextFlyout!.IsOpen);
        Assert.Equal(Amarr, session.App.Navigation.Selected);
        window.Close();

        void Click(Control control, MouseButton button = MouseButton.Left)
        {
            var place = control.TranslatePoint(new(control.Bounds.Width / 3, control.Bounds.Height / 2), window)!.Value;
            window.MouseDown(place, button);
            window.MouseUp(place, button);
            Dispatcher.UIThread.RunJobs();
        }
    }

    [AvaloniaTheory]
    [InlineData(EventMode.Compact)]
    [InlineData(EventMode.Feed)]
    [InlineData(EventMode.Grouped)]
    public void A_double_click_on_a_report_without_a_system_goes_nowhere(EventMode mode)
    {
        using var session = new LiveSession(_web);
        var intel = session.App.Panel<IntelViewModel>("intel");
        intel.List.Mode = mode;
        session.Say("no idea where +2");
        if (mode == EventMode.Grouped)
        {
            intel.List.Toggle((EventGroup)intel.List.Rows[0]);
        }

        SystemId? shown = null;
        session.App.Navigation.SystemRequested += system => shown = system;
        var (window, list) = Show(intel, 400);
        var row = list.ContainerFromIndex(intel.List.Rows.Count - 1)!;
        Assert.Null(Assert.IsType<EventItem>(row.DataContext).System);

        var place = row.TranslatePoint(new(row.Bounds.Width / 3, row.Bounds.Height / 2), window)!.Value;
        for (int click = 0; click < 2; click++)
        {
            window.MouseDown(place, MouseButton.Left);
            window.MouseUp(place, MouseButton.Left);
            Dispatcher.UIThread.RunJobs();
        }

        Assert.Same(row.DataContext, intel.List.SelectedRow);
        Assert.Null(shown);
        window.Close();
    }

    [AvaloniaFact]
    public void A_group_opens_with_a_click_and_with_the_keyboard()
    {
        using var session = new LiveSession(_web);
        var intel = session.App.Panel<IntelViewModel>("intel");
        intel.List.Mode = EventMode.Grouped;
        session.Say("Amarr +3");
        var (window, list) = Show(intel, 400);

        var place = list.ContainerFromIndex(0)!.TranslatePoint(new(100, 10), window)!.Value;
        window.MouseDown(place, MouseButton.Left);
        window.MouseUp(place, MouseButton.Left);
        Assert.Equal(2, intel.List.Rows.Count);
        Dispatcher.UIThread.RunJobs();
        window.KeyPressQwerty(PhysicalKey.ArrowLeft, RawInputModifiers.None);
        Assert.Single(intel.List.Rows);
        Dispatcher.UIThread.RunJobs();
        window.KeyPressQwerty(PhysicalKey.ArrowRight, RawInputModifiers.None);
        Assert.Equal(2, intel.List.Rows.Count);
        window.Close();
    }

    [AvaloniaTheory]
    [InlineData(EventMode.Compact)]
    [InlineData(EventMode.Feed)]
    public void A_long_list_makes_few_rows_and_keeps_its_place_when_more_comes(EventMode mode)
    {
        using var session = new LiveSession(_web);
        var intel = session.App.Panel<IntelViewModel>("intel");
        intel.List.Mode = mode;
        for (int i = 0; i < 120; i++)
        {
            session.Intel.Say($"Scout {i}", "Perimeter +3");
        }

        session.App.Time.Advance(1);
        Assert.True(intel.List.Rows.Count > 100);
        var (window, list) = Show(intel, 400);
        Assert.InRange(list.GetVisualDescendants().OfType<ListBoxItem>().Count(), 5, 40);

        list.FindDescendantOfType<ScrollViewer>()!.Offset = new Vector(0, 1500);
        Dispatcher.UIThread.RunJobs();
        var (before, at) = First();
        session.Say("Tama clear", "C");
        Dispatcher.UIThread.RunJobs();
        Assert.Equal((before, at), First());
        window.Close();

        (object?, double) First()
        {
            var row = list.GetVisualDescendants().OfType<ListBoxItem>().Where(row => row.TranslatePoint(default, list)!.Value.Y >= 0).MinBy(row => row.TranslatePoint(default, list)!.Value.Y)!;
            return (row.DataContext, Math.Round(row.TranslatePoint(default, list)!.Value.Y));
        }
    }

    public static TheoryData<EventMode, string, double> Sizes => new MatrixTheoryData<EventMode, string, double>(Enum.GetValues<EventMode>(), ["en", "de", "ru"], [1, 1.5]);

    [AvaloniaTheory]
    [MemberData(nameof(Sizes))]
    public void Everything_fits_at_every_width(EventMode mode, string language, double textSize)
    {
        using var session = new LiveSession(_web);
        Strings.Culture = System.Globalization.CultureInfo.GetCultureInfo(language);
        Application.Current!.Resources["ControlContentThemeFontSize"] = 14 * textSize;
        Application.Current.Resources["SmallFontSize"] = 12 * textSize;
        try
        {
            using var intel = new IntelViewModel("intel", session.Live, session.App.World, session.App.Situation, session.App.Maps, session.App.Navigation, session.App.Settings, session.App.Services, session.App.Panel<SMTx.App.Maps.MapViewModel>("map").Actions);
            intel.List.Mode = mode;
            session.Say("Perimeter Example Hostile loki sabre +3 https://example.com/scan");
            _web.Kill(session.App, 1000, FakeNewEden.Perimeter, minutesAgo: 0);
            session.App.Time.Advance(10);
            if (mode == EventMode.Grouped)
            {
                intel.List.Toggle((EventGroup)intel.List.Rows[0]);
            }

            var (window, list) = Show(intel, 240);
            foreach (int width in new[] { 240, 320, 420, 600, 1000 })
            {
                window.Width = width;
                Dispatcher.UIThread.RunJobs();
                var scroll = list.FindDescendantOfType<ScrollViewer>()!;
                Assert.True(scroll.Extent.Width <= scroll.Viewport.Width, $"scrolls sideways at {width}");
                foreach (var control in window.GetVisualDescendants().OfType<Control>().Where(control => control.IsEffectivelyVisible && control is Button or ComboBox || control.Classes.Contains("badge")))
                {
                    double right = control.TranslatePoint(new(control.Bounds.Width, 0), window)!.Value.X;
                    Assert.True(right <= width + 1, $"{control} {string.Join('.', control.Classes)} ends at {right} of {width}");
                }

                foreach (var name in window.GetVisualDescendants().OfType<TextBlock>().Where(text => text.IsEffectivelyVisible && text.Text == "Perimeter"))
                {
                    Assert.True(name.TextLayout.WidthIncludingTrailingWhitespace >= 55 * textSize, $"the name of the system is cut off at {width}");
                }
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

    [Fact]
    public void The_least_important_goes_first()
    {
        RowPart[] order = [RowPart.System, RowPart.Icon, RowPart.Distance, RowPart.Detail, RowPart.Time, RowPart.State, RowPart.Value, RowPart.Sender];
        int before = 0;
        for (int width = 200; width < 1000; width += 5)
        {
            var columns = EventColumns.For(width, 1, grouped: false, longTime: false);
            int count = order.TakeWhile(part => columns.Shows(part, false)).Count();
            Assert.Equal(count, order.Count(part => columns.Shows(part, false)));
            Assert.True(count >= before);
            before = count;
        }

        Assert.Equal(order.Length, before);
        var kills = EventColumns.For(500, 1, grouped: false, longTime: false, state: false);
        Assert.Equal((false, true), (kills.Shows(RowPart.State, false), kills.Shows(RowPart.Value, false)));
        var narrow = EventColumns.For(220, 1, grouped: false, longTime: false);
        Assert.Equal((true, false), (narrow.Shows(RowPart.System, false), narrow.Shows(RowPart.Detail, false)));
        Assert.Equal((false, true), (narrow.Shows(RowPart.System, false, hasPlace: false), narrow.Shows(RowPart.Detail, false, hasPlace: false)));
    }

    [Fact]
    public void A_list_with_tickers_still_has_room_for_the_ship()
    {
        RowPart[] order = [RowPart.System, RowPart.Icon, RowPart.Distance, RowPart.Detail, RowPart.Time, RowPart.Ticker, RowPart.Value, RowPart.Sender];
        int before = 0;
        foreach (bool longTime in new[] { false, true })
        {
            before = 0;
            for (int width = 200; width < 1000; width += 5)
            {
                var columns = EventColumns.For(width, 1, grouped: false, longTime, state: false, ticker: true);
                var shown = order.Where(part => columns.Shows(part, false)).ToList();
                Assert.Equal(order.Take(shown.Count), shown);
                Assert.True(shown.Count >= before);
                before = shown.Count;
                double others = shown.Where(part => part != RowPart.Detail).Sum(part => columns.WidthOf(part) + EventColumns.Gap) + columns.WidthOf(RowPart.Actions);
                Assert.True(!shown.Contains(RowPart.Detail) || width - others >= 65, $"{width - others} for the ship at {width}");
            }

            Assert.Equal(order.Length, before);
        }

        Assert.False(EventColumns.For(1000, 1, grouped: false, longTime: false).Shows(RowPart.Ticker, false));
    }

    private static (Window Window, ListBox List) Show(IntelViewModel intel, double width)
    {
        var window = new Window { Width = width, Height = 500, Content = new IntelView { DataContext = intel } };
        window.Show();
        Dispatcher.UIThread.RunJobs();
        return (window, window.FindDescendantOfType<ListBox>()!);
    }
}
