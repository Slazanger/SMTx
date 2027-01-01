using System.ComponentModel;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Markup.Xaml.MarkupExtensions;
using Avalonia.VisualTree;
using SMTx.App.Resources;

namespace SMTx.App.Events;

/// <summary>A panel's list of events: its rows, how they respond to clicks and keys, and its scroll position while events come and go.</summary>
public sealed partial class EventList : UserControl
{
    private static readonly StyledProperty<double> ButtonWidthProperty = AvaloniaProperty.Register<EventList, double>("ButtonWidth", EventColumns.DefaultButtonWidth);

    /// <summary>Whether the kind of event is written out. Not needed where the icon and the ship already show it.</summary>
    public static readonly StyledProperty<bool> HasStateProperty = AvaloniaProperty.Register<EventList, bool>(nameof(HasState), true);

    /// <summary>Whether there is a column for the alliance's ticker.</summary>
    public static readonly StyledProperty<bool> HasTickerProperty = AvaloniaProperty.Register<EventList, bool>(nameof(HasTicker));

    private const double DefaultTextSize = 14;

    // A row's padding in the theme.
    private const double RowPadding = 20;

    private EventRows? _model;

    public EventList()
    {
        InitializeComponent();
        this[!ButtonWidthProperty] = new DynamicResourceExtension("RowToolSize");
        List.Tapped += OnTapped;
        List.DoubleTapped += OnDoubleTapped;
        List.AddHandler(ContextRequestedEvent, OnContextRequested, RoutingStrategies.Tunnel);
        List.AddHandler(KeyDownEvent, OnKeyDown, RoutingStrategies.Tunnel);
        _ = new ListPlace(List, KeyOf);
        List.ContainerPrepared += (_, e) => e.Container.Classes.Set("group", (List.ItemsSource as IReadOnlyList<IEventRow>)?[e.Index] is EventGroup);
    }

    /// <summary>The width set by the density.</summary>
    private double ButtonWidth => GetValue(ButtonWidthProperty);

    public bool HasState
    {
        get => GetValue(HasStateProperty);
        set => SetValue(HasStateProperty, value);
    }

    public bool HasTicker
    {
        get => GetValue(HasTickerProperty);
        set => SetValue(HasTickerProperty, value);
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

    // The view model outlives its views.
    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnDetachedFromVisualTree(e);
        Follow(null);
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == BoundsProperty || change.Property == FontSizeProperty || change.Property == HasStateProperty || change.Property == HasTickerProperty || change.Property == ButtonWidthProperty)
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

    /// <summary>Shows as many columns as there is room for.</summary>
    private void Fit()
    {
        if (List is null || Bounds.Width <= 0)
        {
            return;
        }

        bool longTime = Strings.Culture.DateTimeFormat.ShortTimePattern.Contains('t', StringComparison.Ordinal);
        EventRowPanel.SetColumns(List, EventColumns.For(Bounds.Width - RowPadding, FontSize / DefaultTextSize, _model?.IsGrouped == true, longTime, HasState, ButtonWidth, HasTicker));
    }

    private static object KeyOf(object row) => row is EventItem item ? item.Id : row;

    private void OnTapped(object? sender, TappedEventArgs e)
    {
        if (_model is not null && RowAt(e.Source) is { } row)
        {
            // Select it again, because the player may have selected something else on the map since.
            _model.SelectOnMap();
            if (row is EventGroup group)
            {
                _model.Toggle(group);
            }
        }
    }

    private void OnDoubleTapped(object? sender, TappedEventArgs e)
    {
        // A report that does not name a system has nowhere to go.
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

    /// <summary>The menu applies to the row under the pointer, or to the selected row when opened with the keyboard. Its commands apply to the system selected on
    /// the map.</summary>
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

    /// <summary>The row that an element in the list belongs to. Null for the row's buttons, which have their own actions.</summary>
    private static IEventRow? RowAt(object? source) =>
        source is Visual visual && visual.FindAncestorOfType<Button>(includeSelf: true) is null ? visual.FindAncestorOfType<ListBoxItem>(includeSelf: true)?.DataContext as IEventRow : null;
}
