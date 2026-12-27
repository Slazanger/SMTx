using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.VisualTree;
using SMTx.App.Events;
using SMTx.App.Resources;

namespace SMTx.App.GameLog;

/// <summary>The list of the game log: what clicks and keys do, how wide its columns are, and its place while events come in.</summary>
public sealed partial class GameLogView : EventPanelView
{
    public static readonly StyledProperty<double> TimeWidthProperty = AvaloniaProperty.Register<GameLogView, double>(nameof(TimeWidth));

    public static readonly StyledProperty<double> NameWidthProperty = AvaloniaProperty.Register<GameLogView, double>(nameof(NameWidth));

    public static readonly StyledProperty<double> CategoryWidthProperty = AvaloniaProperty.Register<GameLogView, double>(nameof(CategoryWidth));

    // For text of the usual size.
    private const double UsualText = 14, ShortTime = 54, LongTime = 76, CharacterRoom = 120, CategoryRoom = 92;

    private GameLogViewModel? _model;

    public GameLogView()
    {
        InitializeComponent();
        var place = new ListPlace(List, row => row is GameLogItem item ? item.Id : row, keepsTop: () => _model?.Follow == false);
        List.Items.CollectionChanged += (_, e) =>
        {
            // A group that gets another event goes to the top. Who reads further down stays there.
            foreach (var row in e.Action == System.Collections.Specialized.NotifyCollectionChangedAction.Move ? e.NewItems!.OfType<object>() : [])
            {
                place.LetGo(row);
            }
        };
        List.LayoutUpdated += (_, _) => TellPlace();
        List.Tapped += OnTapped;
        List.DoubleTapped += OnDoubleTapped;
        List.AddHandler(ContextRequestedEvent, OnContextRequested, RoutingStrategies.Tunnel);
        List.AddHandler(KeyDownEvent, OnListKey, RoutingStrategies.Tunnel);
        AddHandler(KeyDownEvent, OnKey, RoutingStrategies.Tunnel);
    }

    public double TimeWidth
    {
        get => GetValue(TimeWidthProperty);
        set => SetValue(TimeWidthProperty, value);
    }

    public double NameWidth
    {
        get => GetValue(NameWidthProperty);
        set => SetValue(NameWidthProperty, value);
    }

    public double CategoryWidth
    {
        get => GetValue(CategoryWidthProperty);
        set => SetValue(CategoryWidthProperty, value);
    }

    protected override void OnDataContextChanged(EventArgs e)
    {
        base.OnDataContextChanged(e);
        Listen(DataContext as GameLogViewModel);
    }

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        Listen(DataContext as GameLogViewModel);
    }

    // The view model lives longer than its views.
    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnDetachedFromVisualTree(e);
        Listen(null);
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == BoundsProperty || change.Property == FontSizeProperty)
        {
            double unit = FontSize / UsualText;
            TimeWidth = unit * (Strings.Culture.DateTimeFormat.LongTimePattern.Contains('t', StringComparison.Ordinal) ? LongTime : ShortTime);
            NameWidth = unit * CharacterRoom;
            CategoryWidth = unit * CategoryRoom;
        }
    }

    private static GameLogRow? RowAt(object? source) => (source as Visual)?.FindAncestorOfType<ListBoxItem>(includeSelf: true)?.DataContext as GameLogRow;

    private void Listen(GameLogViewModel? model)
    {
        if (_model is not null)
        {
            _model.NewestWanted -= GoToNewest;
        }

        _model = model;
        if (model is not null)
        {
            model.NewestWanted += GoToNewest;
        }
    }

    private void GoToNewest()
    {
        if (List.Scroll is { } scroll)
        {
            scroll.Offset = default;
        }
    }

    /// <summary>After every layout, so also after the player scrolled and after the rows were put back in their place.</summary>
    private void TellPlace()
    {
        if (_model is not null && List.Scroll is { } scroll)
        {
            _model.IsAtNewest = scroll.Offset.Y < 1;
        }
    }

    private void OnTapped(object? sender, TappedEventArgs e)
    {
        if (RowAt(e.Source) is GameLogGroup group)
        {
            _model?.Toggle(group);
        }
    }

    private void OnDoubleTapped(object? sender, TappedEventArgs e)
    {
        // The second click is no tap of its own, so a group that the first one opened has to close again here.
        OnTapped(sender, e);
        if (RowAt(e.Source) is not null)
        {
            _model?.CopyCommand.Execute(null);
        }
    }

    private void OnListKey(object? sender, KeyEventArgs e)
    {
        if (_model?.SelectedRow is not { } row)
        {
            return;
        }

        if (this.GetPlatformSettings()?.HotkeyConfiguration.Copy.Any(gesture => gesture.Matches(e)) == true)
        {
            _model.CopyCommand.Execute(null);
            e.Handled = true;
        }
        else if (e.KeyModifiers != KeyModifiers.None)
        {
            return;
        }
        else if (row is GameLogGroup group && (e.Key is Key.Space or Key.Enter || (e.Key == Key.Right && !group.IsExpanded) || (e.Key == Key.Left && group.IsExpanded)))
        {
            _model.Toggle(group);
            e.Handled = true;
        }
        else if (e.Key == Key.Escape)
        {
            _model.SelectedRow = null;
            e.Handled = true;
        }
    }

    /// <summary>Ctrl+F, or Cmd+F on a Mac, goes to the search box. Escape empties it.</summary>
    private void OnKey(object? sender, KeyEventArgs e)
    {
        if (e.Key == Key.F && e.KeyModifiers == (this.GetPlatformSettings()?.HotkeyConfiguration.CommandModifiers ?? KeyModifiers.Control))
        {
            SearchBox.Focus();
            SearchBox.SelectAll();
            e.Handled = true;
        }
        else if (e.Key == Key.Escape && SearchBox.IsFocused && _model is { Search.Length: > 0 })
        {
            _model.Search = "";
            e.Handled = true;
        }
    }

    /// <summary>The menu is about the row under the pointer, or the selected one when it is opened with the keyboard.</summary>
    private void OnContextRequested(object? sender, ContextRequestedEventArgs e)
    {
        var row = e.TryGetPosition(List, out _) ? RowAt(e.Source) : _model?.SelectedRow;
        if (_model is null || row is null)
        {
            e.Handled = true;
            return;
        }

        _model.SelectedRow = row;
    }
}
