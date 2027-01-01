using Avalonia;
using Avalonia.Controls;
using CommunityToolkit.Mvvm.Input;

namespace SMTx.App.Travel;

/// <summary>One system in a list that the player puts in order.</summary>
/// <param name="Up">Null for the first.</param>
/// <param name="Down">Null for the last.</param>
public sealed record StopItem(string Name, string Place, IRelayCommand Show, IRelayCommand? Up, IRelayCommand? Down, IRelayCommand Remove)
{
    public bool HasUp => Up is not null;

    public bool HasDown => Down is not null;
}

/// <summary>An ordered list of systems, each with buttons to move and remove it, because nothing in the app may depend on dragging.</summary>
public sealed partial class StopList : UserControl
{
    public static readonly StyledProperty<IReadOnlyList<StopItem>?> ItemsProperty = AvaloniaProperty.Register<StopList, IReadOnlyList<StopItem>?>(nameof(Items));

    public StopList() => InitializeComponent();

    public IReadOnlyList<StopItem>? Items
    {
        get => GetValue(ItemsProperty);
        set => SetValue(ItemsProperty, value);
    }

    internal static StopItem[] Make<T>(IReadOnlyList<T> stops, Func<T, string> name, Func<T, string> place, Action<T> show, Action<int, int>? move, Action<int> remove) =>
    [
        .. stops.Select((stop, i) => new StopItem(
            name(stop), place(stop), new RelayCommand(() => show(stop)),
            move is not null && i > 0 ? new RelayCommand(() => move(i, -1)) : null, move is not null && i < stops.Count - 1 ? new RelayCommand(() => move(i, 1)) : null, new RelayCommand(() => remove(i)))),
    ];
}
