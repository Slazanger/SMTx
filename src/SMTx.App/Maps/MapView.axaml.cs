using System.ComponentModel;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using SkiaSharp;

namespace SMTx.App.Maps;

public sealed partial class MapView : UserControl
{
    // What the open menu is about.
    private SystemActions? _asked;

    public MapView()
    {
        InitializeComponent();
        Map.AddHandler(ContextRequestedEvent, OnContextRequested, RoutingStrategies.Tunnel);
        Map.ContextFlyout!.Opened += (_, _) => Watch((DataContext as MapViewModel)?.Actions);
        Map.ContextFlyout.Closed += (_, _) => Watch(null);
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

    private void Watch(SystemActions? actions)
    {
        if (_asked is not null)
        {
            _asked.PropertyChanged -= OnActionsChanged;
        }

        _asked = actions;
        if (_asked is not null)
        {
            _asked.PropertyChanged += OnActionsChanged;
        }
    }

    // Its commands are for the selected system, so it must not stay open for another one.
    private void OnActionsChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(SystemActions.Name))
        {
            Map.ContextFlyout!.Hide();
        }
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
