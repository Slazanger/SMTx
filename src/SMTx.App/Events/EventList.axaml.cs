using System.Collections.Specialized;
using System.ComponentModel;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.VisualTree;
using SMTx.App.Resources;

namespace SMTx.App.Events;

/// <summary>The list of a panel with events: its rows, what clicks and keys on them do, and its place while events come and go.</summary>
public sealed partial class EventList : UserControl
{
    /// <summary>The kind of event is written out. Not needed where the icon and the ship say it.</summary>
    public static readonly StyledProperty<bool> HasStateProperty = AvaloniaProperty.Register<EventList, bool>(nameof(HasState), true);

    private const double UsualText = 14;

    // The padding of a row in the theme.
    private const double RowPadding = 20;

    private EventRows? _model;
    private List<(object Key, double Y)>? _place;

    public EventList()
    {
        InitializeComponent();
        List.Tapped += OnTapped;
        List.DoubleTapped += OnDoubleTapped;
        List.AddHandler(ContextRequestedEvent, OnContextRequested, RoutingStrategies.Tunnel);
        List.AddHandler(KeyDownEvent, OnKeyDown, RoutingStrategies.Tunnel);
        List.Items.CollectionChanged += (_, e) => RememberPlace(e.Action);
        List.LayoutUpdated += (_, _) => KeepPlace();
        List.ContainerPrepared += (_, e) => e.Container.Classes.Set("group", (List.ItemsSource as IReadOnlyList<IEventRow>)?[e.Index] is EventGroup);
    }

    public bool HasState
    {
        get => GetValue(HasStateProperty);
        set => SetValue(HasStateProperty, value);
    }

    protected override void OnDataContextChanged(EventArgs e)
    {
        base.OnDataContextChanged(e);
        Follow(DataContext as EventRows);
    }

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        Follow(DataContext as EventRows);
    }

    // The view model lives longer than its views.
    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnDetachedFromVisualTree(e);
        Follow(null);
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == BoundsProperty || change.Property == FontSizeProperty || change.Property == HasStateProperty)
        {
            Fit();
        }
    }

    private void Follow(EventRows? model)
    {
        if (_model is not null)
        {
            _model.PropertyChanged -= OnModelChanged;
        }

        _model = model;
        if (model is not null)
        {
            model.PropertyChanged += OnModelChanged;
            Fit();
        }
    }

    private void OnModelChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(EventRows.Mode))
        {
            Fit();
        }
    }

    /// <summary>Shows as much as there is room for.</summary>
    private void Fit()
    {
        if (List is null || Bounds.Width <= 0)
        {
            return;
        }

        bool longTime = Strings.Culture.DateTimeFormat.ShortTimePattern.Contains('t', StringComparison.Ordinal);
        EventRowPanel.SetColumns(List, EventColumns.For(Bounds.Width - RowPadding, FontSize / UsualText, _model?.IsGrouped == true, longTime, HasState));
    }

    /// <summary>Where the rows are that the player reads, before the list is laid out with its changes. At the top there is nothing to keep: new events belong there.</summary>
    private void RememberPlace(NotifyCollectionChangedAction change)
    {
        if (change == NotifyCollectionChangedAction.Reset)
        {
            _place = null;
        }
        else if (_place is null && List.Scroll is { Offset.Y: > 0 } scroll)
        {
            _place = [.. List.GetRealizedContainers().Where(row => row.DataContext is IEventRow).Select(row => (KeyOf(row.DataContext!), YOf(row)))
                .Where(row => row.Item2 >= 0 && row.Item2 < scroll.Viewport.Height).OrderBy(row => row.Item2)];
        }
    }

    /// <summary>Puts the first of those rows that is still there back where it was. This is before anything is drawn.</summary>
    private void KeepPlace()
    {
        if (_place is not { } place || List.Scroll is not { } scroll || _model is null)
        {
            return;
        }

        _place = null;
        var rows = _model.Rows.Select((row, index) => (Key: KeyOf(row), index)).ToDictionary(row => row.Key, row => row.index);
        foreach (var (key, y) in place)
        {
            if (rows.TryGetValue(key, out int index))
            {
                if (List.ContainerFromIndex(index) is null)
                {
                    List.ScrollIntoView(index);
                }

                if (List.ContainerFromIndex(index) is { } row && Math.Abs(YOf(row) - y) > 0.5)
                {
                    scroll.Offset = new Vector(scroll.Offset.X, scroll.Offset.Y + YOf(row) - y);
                }

                return;
            }
        }
    }

    private double YOf(Control row) => row.TranslatePoint(default, List)?.Y ?? -1;

    private static object KeyOf(object row) => row is EventItem item ? item.Id : row;

    private void OnTapped(object? sender, TappedEventArgs e)
    {
        if (_model is not null && RowAt(e.Source) is { } row)
        {
            // Again, because the player may have selected something else on the map since.
            _model.SelectOnMap();
            if (row is EventGroup group)
            {
                _model.Toggle(group);
            }
        }
    }

    private void OnDoubleTapped(object? sender, TappedEventArgs e)
    {
        // A report that names no system has nowhere to go.
        if (RowAt(e.Source) is { } row && row.Show.CanExecute(null))
        {
            row.Show.Execute(null);
        }
    }

    private void OnKeyDown(object? sender, KeyEventArgs e)
    {
        if (_model?.SelectedRow is not { } row || RowAt(e.Source) is null || e.KeyModifiers != KeyModifiers.None)
        {
            return;
        }

        if (row is EventGroup group && (e.Key == Key.Space || (e.Key == Key.Right && !group.IsExpanded) || (e.Key == Key.Left && group.IsExpanded)))
        {
            _model.Toggle(group);
            e.Handled = true;
        }
        else if (e.Key == Key.Enter && row.Show.CanExecute(null))
        {
            row.Show.Execute(null);
            e.Handled = true;
        }
    }

    /// <summary>The menu is about the row under the pointer, or the selected one when it is opened with the keyboard. Its commands are about the system that is selected on the map.</summary>
    private void OnContextRequested(object? sender, ContextRequestedEventArgs e)
    {
        if (_model is null)
        {
            return;
        }

        var row = e.TryGetPosition(List, out _) ? (e.Source as Visual)?.FindAncestorOfType<ListBoxItem>(includeSelf: true)?.DataContext as IEventRow : _model.SelectedRow;
        if (row?.System is null)
        {
            e.Handled = true;
            return;
        }

        _model.SelectedRow = row;
        _model.SelectOnMap();
        LinkItem.Command = (row as EventItem)?.OpenLink;
        LinkItem.IsVisible = LinkItem.Command is not null;
    }

    /// <summary>The row that something in the list belongs to. Null for its buttons, which do what they say.</summary>
    private static IEventRow? RowAt(object? source) =>
        source is Visual visual && visual.FindAncestorOfType<Button>(includeSelf: true) is null ? visual.FindAncestorOfType<ListBoxItem>(includeSelf: true)?.DataContext as IEventRow : null;
}
