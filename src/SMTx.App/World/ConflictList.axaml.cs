using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Templates;
using Avalonia.Data;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.VisualTree;
using SMTx.App.Maps;
using SMTx.Core.Maps;

namespace SMTx.App.World;

/// <summary>
/// Conflicts of one or more kinds: in columns, or on a few lines each when there is too little room. A click selects the system, a double click or Enter shows it
/// on the map, and a right click opens a menu of actions for it.
/// </summary>
public sealed partial class ConflictList : UserControl
{
    public static readonly StyledProperty<IReadOnlyList<ConflictItem>?> ItemsProperty = AvaloniaProperty.Register<ConflictList, IReadOnlyList<ConflictItem>?>(nameof(Items));

    /// <summary>The system that is selected throughout the app. Its row is selected too.</summary>
    public static readonly StyledProperty<SystemId?> SelectedSystemProperty = AvaloniaProperty.Register<ConflictList, SystemId?>(nameof(SelectedSystem), defaultBindingMode: BindingMode.TwoWay);

    public static readonly StyledProperty<SystemActions?> ActionsProperty = AvaloniaProperty.Register<ConflictList, SystemActions?>(nameof(Actions));

    public static readonly StyledProperty<IDataTemplate?> NarrowRowProperty = AvaloniaProperty.Register<ConflictList, IDataTemplate?>(nameof(NarrowRow));

    /// <summary>A row in columns. Null to use the same rows at every width.</summary>
    public static readonly StyledProperty<IDataTemplate?> WideRowProperty = AvaloniaProperty.Register<ConflictList, IDataTemplate?>(nameof(WideRow));

    /// <summary>The column headings.</summary>
    public static readonly StyledProperty<IDataTemplate?> WideHeaderProperty = AvaloniaProperty.Register<ConflictList, IDataTemplate?>(nameof(WideHeader));

    // At the default text size.
    private const double Wide = 560, DefaultTextSize = 14;

    private bool _isFollowing;

    public ConflictList()
    {
        InitializeComponent();
        List.SelectionChanged += (_, _) =>
        {
            if (!_isFollowing && List.SelectedItem is ConflictItem item)
            {
                SetCurrentValue(SelectedSystemProperty, item.System);
            }
        };
        List.DoubleTapped += (_, e) =>
        {
            if (e.Source is Visual visual && visual.FindAncestorOfType<Button>(includeSelf: true) is null)
            {
                ItemAt(visual)?.Show.Execute(null);
            }
        };
        List.AddHandler(ContextRequestedEvent, OnContextRequested, RoutingStrategies.Tunnel);
        List.AddHandler(KeyDownEvent, OnKeyDown, RoutingStrategies.Tunnel);
    }

    public IReadOnlyList<ConflictItem>? Items
    {
        get => GetValue(ItemsProperty);
        set => SetValue(ItemsProperty, value);
    }

    public SystemId? SelectedSystem
    {
        get => GetValue(SelectedSystemProperty);
        set => SetValue(SelectedSystemProperty, value);
    }

    public SystemActions? Actions
    {
        get => GetValue(ActionsProperty);
        set => SetValue(ActionsProperty, value);
    }

    public IDataTemplate? NarrowRow
    {
        get => GetValue(NarrowRowProperty);
        set => SetValue(NarrowRowProperty, value);
    }

    public IDataTemplate? WideRow
    {
        get => GetValue(WideRowProperty);
        set => SetValue(WideRowProperty, value);
    }

    public IDataTemplate? WideHeader
    {
        get => GetValue(WideHeaderProperty);
        set => SetValue(WideHeaderProperty, value);
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        // The list briefly clears its selection when its rows are replaced. The player did not do that.
        bool isRows = change.Property == ItemsProperty;
        _isFollowing |= isRows;
        base.OnPropertyChanged(change);
        if (isRows || change.Property == SelectedSystemProperty)
        {
            FollowSelection();
        }
        else if (change.Property == BoundsProperty || change.Property == FontSizeProperty || change.Property == NarrowRowProperty || change.Property == WideRowProperty || change.Property == WideHeaderProperty)
        {
            Fit();
        }
    }

    private static ConflictItem? ItemAt(Visual visual) => visual.FindAncestorOfType<ListBoxItem>(includeSelf: true)?.DataContext as ConflictItem;

    private void Fit()
    {
        if (List is null || Bounds.Width <= 0)
        {
            return;
        }

        bool isWide = WideRow is not null && Bounds.Width >= Wide * FontSize / DefaultTextSize;
        List.ItemTemplate = isWide ? WideRow : NarrowRow;
        Header.IsVisible = isWide && WideHeader is not null;
        Header.ContentTemplate = WideHeader;
    }

    /// <summary>Selects the system's row. If it has several, the one that the player clicked stays selected.</summary>
    private void FollowSelection()
    {
        if (List is null)
        {
            return;
        }

        _isFollowing = true;
        if ((List.SelectedItem as ConflictItem)?.System != SelectedSystem || List.SelectedIndex < 0)
        {
            List.SelectedItem = Items?.FirstOrDefault(item => item.System == SelectedSystem);
        }

        _isFollowing = false;
    }

    /// <summary>The menu applies to the row under the pointer, or to the selected row when it is opened with the keyboard.</summary>
    private void OnContextRequested(object? sender, ContextRequestedEventArgs e)
    {
        var item = e.TryGetPosition(List, out _) ? (e.Source as Visual) is { } visual ? ItemAt(visual) : null : List.SelectedItem as ConflictItem;
        if (item is null)
        {
            e.Handled = true;
            return;
        }

        List.SelectedItem = item;
        SetCurrentValue(SelectedSystemProperty, item.System);
    }

    private void OnKeyDown(object? sender, KeyEventArgs e)
    {
        // A button in a row handles the key itself.
        if (e.Key == Key.Enter && e.KeyModifiers == KeyModifiers.None && (e.Source as Visual)?.FindAncestorOfType<Button>(includeSelf: true) is null && List.SelectedItem is ConflictItem item)
        {
            item.Show.Execute(null);
            e.Handled = true;
        }
    }
}
