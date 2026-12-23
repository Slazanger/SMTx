using System.Runtime.InteropServices;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;

namespace OverlayTest;

/// <summary>Left half: half-transparent red. Right half: nothing at all, so whatever is behind should show unchanged.</summary>
internal sealed class OverlayWindow : Window
{
    public OverlayWindow()
    {
        Title = "SMTx overlay test";
        (Width, Height) = (360, 160);
        WindowDecorations = WindowDecorations.None;
        CanResize = false;
        Topmost = true;
        ShowInTaskbar = false;
        ShowActivated = false;
        Background = Brushes.Transparent;
        TransparencyLevelHint = [WindowTransparencyLevel.Transparent];

        // The moving number shows that the window is still being drawn while the game has the focus.
        var seconds = new TextBlock { Foreground = Brushes.White, FontSize = 20, Margin = new(12), VerticalAlignment = VerticalAlignment.Top };
        int count = 0;
        DispatcherTimer.Run(() =>
        {
            seconds.Text = $"overlay {++count}";
            return true;
        }, TimeSpan.FromSeconds(1));

        Content = new Grid
        {
            ColumnDefinitions = new("*,*"),
            Children = { new Border { Background = new SolidColorBrush(Color.FromArgb(128, 255, 0, 0)), Child = seconds } },
        };
    }
}

/// <summary>Stands in for the game: a plain window that counts the clicks it gets.</summary>
internal sealed class TargetWindow : Window
{
    public static readonly Color Colour = Color.FromRgb(32, 80, 160);
    private readonly TextBlock _text = new() { Foreground = Brushes.White, FontSize = 18, Margin = new(20), VerticalAlignment = VerticalAlignment.Bottom, TextWrapping = TextWrapping.Wrap };
    private int _clicks;

    public TargetWindow(string help)
    {
        Title = "SMTx overlay test: target";
        (Width, Height) = (760, 480);
        Background = new SolidColorBrush(Colour);
        _text.Text = help;
        Content = new Panel { Background = Background, Children = { _text } };
        PointerPressed += (_, _) =>
        {
            _clicks++;
            _text.Text = $"{help}\n\nClicks received here: {_clicks}";
            Clicked?.Invoke();
        };
    }

    public event Action? Clicked;
}
