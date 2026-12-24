using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Interactivity;

namespace SMTx.App.Tests;

public sealed class RefusalTests
{
    [AvaloniaFact]
    public void It_says_why_and_closes()
    {
        var window = new RefusalWindow { DataContext = "It is already running." };
        window.Show();
        Assert.Equal("It is already running.", window.FindControl<TextBlock>("Reason")!.Text);

        bool closed = false;
        window.Closed += (_, _) => closed = true;
        window.FindControl<Button>("CloseButton")!.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));

        Assert.True(closed);
    }
}
