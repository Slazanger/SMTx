using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Avalonia.VisualTree;

namespace SMTx.App.Travel;

public sealed partial class SystemEntryView : UserControl
{
    public SystemEntryView()
    {
        InitializeComponent();
        AddHandler(KeyDownEvent, OnKey, RoutingStrategies.Tunnel);
        AddHandler(LostFocusEvent, (_, _) => Dispatcher.UIThread.Post(OnLeft), RoutingStrategies.Bubble);
        Input.GotFocus += (_, _) => Input.SelectAll();
        List.AddHandler(PointerReleasedEvent, OnListReleased, RoutingStrategies.Bubble, handledEventsToo: true);
    }

    private SystemEntry? Model => DataContext as SystemEntry;

    // Text that was typed but not accepted is discarded, so that the box never shows a system that is not in the plan.
    private void OnLeft()
    {
        if (!IsKeyboardFocusWithin)
        {
            Model?.Revert();
        }
    }

    private void OnKey(object? sender, KeyEventArgs e)
    {
        if (!Input.IsFocused || Model is not { } model)
        {
            return;
        }

        e.Handled = true;
        switch (e.Key)
        {
            case Key.Enter: model.Take(); break;
            case Key.Escape: model.Revert(); break;
            case Key.Down: model.Move(1); break;
            case Key.Up: model.Move(-1); break;
            default: e.Handled = false; break;
        }
    }

    private void OnListReleased(object? sender, PointerReleasedEventArgs e)
    {
        if ((e.Source as Visual)?.FindAncestorOfType<ListBoxItem>(includeSelf: true) is { DataContext: SystemMatch match } && Model is { } model)
        {
            model.Chosen = match;
            model.Take();
        }
    }
}
