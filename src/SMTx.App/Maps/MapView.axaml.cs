using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using SkiaSharp;

namespace SMTx.App.Maps;

public sealed partial class MapView : UserControl
{
    public MapView()
    {
        InitializeComponent();
        Map.AddHandler(ContextRequestedEvent, OnContextRequested, RoutingStrategies.Tunnel);
        Map.DoubleTapped += (_, e) =>
        {
            if (DataContext is MapViewModel model && e.GetPosition(Map) is var at)
            {
                model.GoBeyond(model.Navigator.SystemAt(new SKPoint((float)at.X, (float)at.Y)));
            }
        };
        AddHandler(PointerPressedEvent, (_, _) => (DataContext as MapViewModel)?.Activate(), RoutingStrategies.Tunnel);
        AddHandler(PointerWheelChangedEvent, (_, _) => (DataContext as MapViewModel)?.Activate(), RoutingStrategies.Tunnel);
    }

    /// <summary>The menu is about the system under the pointer, or the selected one when it is opened with the keyboard.</summary>
    private void OnContextRequested(object? sender, ContextRequestedEventArgs e)
    {
        if (DataContext is not MapViewModel model)
        {
            return;
        }

        if (e.TryGetPosition(Map, out var position))
        {
            int system = model.Navigator.SystemAt(new SKPoint((float)position.X, (float)position.Y));
            if (system < 0)
            {
                e.Handled = true;
                return;
            }

            model.Navigator.Select(model.Navigator.Scene.Systems[system].Id);
        }
        else if (model.Navigator.Selected is null)
        {
            e.Handled = true;
        }
    }
}
