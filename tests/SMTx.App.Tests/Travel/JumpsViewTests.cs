using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Threading;
using Avalonia.VisualTree;
using SMTx.App.Tests.World;
using SMTx.App.Travel;
using SMTx.Core.Maps;

namespace SMTx.App.Tests.Travel;

/// <summary>The jump route planner, used with a real mouse and keyboard.</summary>
public sealed class JumpsViewTests
{
    private static readonly SystemId Hed = new(30001161);

    [AvaloniaFact]
    public void A_way_is_typed_and_a_stop_is_replaced_with_clicks()
    {
        var app = new TestApp();
        var jumps = app.Travel.Jumps;
        var view = new JumpsView { DataContext = app.Panel<JumpsViewModel>("jumps") };
        var window = new Window { Width = 420, Height = 1000, Content = view };
        window.Show();
        TextBox from = Input("FromBox"), to = Input("ToBox");

        Click(from);
        window.KeyTextInput("hed-");
        Press(PhysicalKey.Enter);
        Assert.Equal((Hed, "HED-GP"), (jumps.Start, from.Text));

        // Clicking a match also works, and takes the match that was clicked rather than the first.
        Click(to);
        window.KeyTextInput("1DQ");
        Settle();
        var list = view.FindControl<SystemEntryView>("ToBox")!.FindControl<ListBox>("List")!;
        Click(list.GetVisualDescendants().OfType<ListBoxItem>().First());
        Assert.Equal((FakeNewEden.Claimed, "1DQ1-A", false), (jumps.End, to.Text, list.IsVisible));

        // Text that was typed but not confirmed is discarded as soon as the player goes elsewhere.
        Click(from);
        window.KeyTextInput("Ama");
        Settle();
        Click(to);
        Assert.Equal(("HED-GP", Hed), (from.Text, jumps.Start));

        // Clicking a midpoint selects it and opens its alternatives.
        var row = view.GetVisualDescendants().OfType<Button>().First(b => b.Classes.Contains("row") && b.DataContext is JumpItem { HasOthers: true });
        row.BringIntoView();
        Settle();
        Click(row);
        Assert.Contains("selected", row.Classes);
        var others = view.GetVisualDescendants().OfType<ListBox>().Single(l => l.Name == "OtherList" && l.IsEffectivelyVisible);
        Assert.Equal(jumps.Others.Length, others.ItemCount);
        Assert.True(others.GetVisualDescendants().OfType<ListBoxItem>().Count() < 40);
        var other = jumps.Others[0];
        int step = jumps.Open!.Value;
        var button = others.GetVisualDescendants().OfType<Button>().First(b => b.DataContext is AlternativeMidpoint);
        button.BringIntoView();
        Settle();
        Click(button);
        Assert.Equal((other, true), (jumps.Route.Steps[step].System, jumps.IsPicked(step)));
        Assert.False(view.FindControl<Button>("ReleaseAllButton")!.IsEffectivelyVisible);
        view.FindControl<ToggleButton>("OptionsButton")!.IsChecked = true;
        Settle();
        Assert.True(view.FindControl<Button>("ReleaseAllButton")!.IsEffectivelyVisible);

        // The route's figures stay in view even when the boxes are closed. In a wide panel, the swap button is in another place.
        view.FindControl<ToggleButton>("SetupButton")!.IsChecked = false;
        Settle();
        Assert.Equal((false, true), (from.IsEffectivelyVisible, view.FindControl<Control>("Tiles")!.IsEffectivelyVisible));
        var route = jumps.Route;
        window.Width = 900;
        view.FindControl<ToggleButton>("SetupButton")!.IsChecked = true;
        Settle();
        Assert.Equal((true, false), (view.FindControl<Button>("SwapWideButton")!.IsEffectivelyVisible, view.FindControl<Button>("SwapButton")!.IsEffectivelyVisible));
        window.Width = 340;
        Settle();
        Assert.Equal((true, false), (view.FindControl<Control>("SummaryText")!.IsEffectivelyVisible, view.FindControl<Control>("Tiles")!.IsEffectivelyVisible));
        Assert.Same(route, jumps.Route); // resizing never plans the route again
        window.Close();

        TextBox Input(string name) => view.FindControl<SystemEntryView>(name)!.FindControl<TextBox>("Input")!;

        void Click(Control control)
        {
            var at = control.TranslatePoint(new Point(12, control.Bounds.Height / 2), window)!.Value;
            window.MouseDown(at, MouseButton.Left);
            window.MouseUp(at, MouseButton.Left);
            Settle();
        }

        void Press(PhysicalKey key)
        {
            window.KeyPressQwerty(key, RawInputModifiers.None);
            window.KeyReleaseQwerty(key, RawInputModifiers.None);
            Settle();
        }

        static void Settle() => Dispatcher.UIThread.RunJobs();
    }
}
