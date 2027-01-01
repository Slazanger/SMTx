using Avalonia;
using Avalonia.Controls;
using Avalonia.Threading;

namespace SMTx.App.Alerts;

/// <summary>
/// Shows messages in small windows in the corner of the screen. They stay on top but never take the keyboard focus, because the player is in the
/// middle of a game. Using the app's own windows means they look and work the same on every system.
/// </summary>
public sealed class ToastNotifier(Func<Window?> owner, TimeProvider time) : INotifier, IDisposable
{
    private const int MaxToasts = 4, Gap = 8;
    private static readonly TimeSpan ShownFor = TimeSpan.FromSeconds(8);

    // Oldest first.
    private readonly List<ToastWindow> _shown = [];

    internal IReadOnlyList<ToastWindow> Shown => _shown;

    public void Notify(string title, string text, bool isUrgent, Action open)
    {
        while (_shown.Count >= MaxToasts)
        {
            _shown[0].Close();
        }

        var toast = new ToastWindow(title, text, isUrgent);
        var timer = time.CreateTimer(_ => Dispatcher.UIThread.Post(toast.Close), null, ShownFor, Timeout.InfiniteTimeSpan);
        toast.Closed += (_, _) =>
        {
            timer.Dispose();
            _shown.Remove(toast);
            Arrange();
        };
        toast.Clicked += () =>
        {
            toast.Close();
            if (owner() is MainWindow main)
            {
                main.ComeBack();
            }
            else if (owner() is { } window)
            {
                if (window.WindowState == WindowState.Minimized)
                {
                    window.WindowState = WindowState.Normal;
                }

                window.Activate();
            }

            open();
        };
        _shown.Add(toast);
        toast.Opened += (_, _) => Arrange();
        toast.SizeChanged += (_, _) => Arrange();
        toast.Show();
    }

    public void Dispose()
    {
        foreach (var toast in _shown.ToList())
        {
            toast.Close();
        }
    }

    /// <summary>Places the messages at the lower right of the app's screen, with the newest at the bottom.</summary>
    private void Arrange()
    {
        if (_shown.Count == 0)
        {
            return;
        }

        var screens = _shown[^1].Screens;
        var screen = (owner() is { } window ? screens.ScreenFromWindow(window) : null) ?? screens.Primary ?? screens.All.FirstOrDefault();
        if (screen is null)
        {
            return;
        }

        var area = screen.WorkingArea;
        int gap = (int)(Gap * screen.Scaling), bottom = area.Bottom - gap;
        foreach (var toast in Enumerable.Reverse(_shown))
        {
            var size = PixelSize.FromSize(toast.Bounds.Size, screen.Scaling);
            toast.Position = new PixelPoint(area.Right - gap - size.Width, bottom - size.Height);
            bottom -= size.Height + gap;
        }
    }
}
