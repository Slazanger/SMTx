using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Themes.Fluent;

namespace MapSpeed;

public sealed class MapSpeedApp : Application
{
    public override void Initialize() => Styles.Add(new FluentTheme());

    public override void OnFrameworkInitializationCompleted()
    {
        var test = new SpeedTest();
        test.Finished += Console.WriteLine;
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            var window = new Window { Width = 1600, Height = 900, Title = "SMTx map speed test", Content = test };
            window.Opened += (_, _) => test.Start();
            test.Finished += _ => desktop.Shutdown();
            desktop.MainWindow = window;
        }
        else if (ApplicationLifetime is ISingleViewApplicationLifetime single)
        {
            test.AttachedToVisualTree += (_, _) => Avalonia.Threading.Dispatcher.UIThread.Post(test.Start);
            single.MainView = test;
        }

        base.OnFrameworkInitializationCompleted();
    }
}
