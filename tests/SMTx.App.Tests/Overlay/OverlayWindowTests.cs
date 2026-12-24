using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Threading;
using SMTx.App.Maps;
using SMTx.App.Overlay;
using SMTx.App.Tests.Live;

namespace SMTx.App.Tests.Overlay;

public sealed class OverlayWindowTests
{
    [AvaloniaFact]
    public void Pointing_says_what_is_there_and_the_menu_is_about_it()
    {
        using var session = new LiveSession();
        session.App.Overlays!.Show(OverlayService.Active);
        var model = session.App.OverlayHost.Only.Model;
        var window = new OverlayWindow(model, new FakeOverlayPlatform());
        window.Show();
        Dispatcher.UIThread.RunJobs();
        var (map, navigator) = (window.FindControl<MapControl>("Map")!, model.Navigator!);
        int jita = navigator.Scene.IndexOf(TestApp.Jita);
        var place = navigator.Camera.ToView(navigator.Geometry.Layout.Points[jita], navigator.View);
        var pointer = map.TranslatePoint(new Point(place.X, place.Y), window)!.Value;

        window.MouseMove(pointer);
        Assert.StartsWith("Jita · 0.9", (string?)ToolTip.GetTip(map), StringComparison.Ordinal);
        window.MouseDown(pointer, MouseButton.Right);
        window.MouseUp(pointer, MouseButton.Right);
        Dispatcher.UIThread.RunJobs();
        Assert.Equal((true, "Jita", true), (map.ContextFlyout!.IsOpen, model.SystemName, model.SetDestinationCommand.CanExecute(null)));
        map.ContextFlyout.Hide();

        window.MouseMove(map.TranslatePoint(new Point(1, 1), window)!.Value);
        Assert.Null(ToolTip.GetTip(map));
        window.Close();
    }
}
