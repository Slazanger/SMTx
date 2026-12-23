using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Avalonia.VisualTree;

namespace SMTx.App.Find;

public sealed partial class FindView : UserControl
{
    private IInputElement? _before;

    public FindView()
    {
        InitializeComponent();
        Backdrop.PointerPressed += (_, _) => Model?.Close();
        AddHandler(KeyDownEvent, OnKey, RoutingStrategies.Tunnel);
        List.AddHandler(PointerReleasedEvent, OnListReleased, RoutingStrategies.Bubble, handledEventsToo: true);
    }

    private FindViewModel? Model => DataContext as FindViewModel;

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property != IsVisibleProperty || TopLevel.GetTopLevel(this) is not { } top)
        {
            return;
        }

        if (IsVisible)
        {
            _before = top.FocusManager?.GetFocusedElement();

            // Before it was shown for the first time the text box is not in the window yet, and cannot have the focus.
            Dispatcher.UIThread.Post(
                () =>
                {
                    UpdateLayout();
                    Input.Focus();
                },
                DispatcherPriority.Send);
        }
        else
        {
            // Back to the map, so that its keys keep working.
            _before?.Focus();
            _before = null;
        }
    }

    private void OnKey(object? sender, KeyEventArgs e)
    {
        e.Handled = true;
        switch (e.Key)
        {
            case Key.Escape: Model?.Close(); break;
            case Key.Enter: Model?.Run(); break;
            case Key.Down: Move(1); break;
            case Key.Up: Move(-1); break;
            case Key.PageDown: Move(8); break;
            case Key.PageUp: Move(-8); break;
            default: e.Handled = false; break;
        }
    }

    private void Move(int steps)
    {
        Model?.Move(steps);
        if (Model?.Chosen is { } chosen)
        {
            List.ScrollIntoView(chosen);
        }
    }

    private void OnListReleased(object? sender, PointerReleasedEventArgs e)
    {
        if ((e.Source as Visual)?.FindAncestorOfType<ListBoxItem>(includeSelf: true) is { DataContext: FindResult result } && Model is { } model)
        {
            model.Chosen = result;
            model.Run();
        }
    }
}
