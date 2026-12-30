using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Threading;
using SMTx.App.Details;
using SMTx.App.Settings;

namespace SMTx.App.Tests;

/// <summary>Draws parts of the app to PNG files. Only for a copy of the project, never to be committed.</summary>
public sealed class Shots
{
    [AvaloniaTheory]
    [InlineData("ash")]
    [InlineData("light-grey")]
    public void Take(string theme)
    {
        // Change from here: the state to show, then one Shot for each view and size.
        var app = new TestApp(new AppSettings { Appearance = new(theme) });
        ((SmtxApplication)Application.Current!).ApplyLook(app.Settings.Current);
        app.Navigation.Select(TestApp.Jita);

        Shot($"details-{theme}", new DetailsView { DataContext = app.Panel<DetailsViewModel>("details") }, 420, 900);
        Shot($"details-narrow-{theme}", new DetailsView { DataContext = app.Panel<DetailsViewModel>("details") }, 280, 900);
    }

    private static void Shot(string name, Control view, double width, double height)
    {
        var window = new Window { Width = width, Height = height, Content = view };
        window.Show();
        Dispatcher.UIThread.RunJobs();
        using var picture = window.CaptureRenderedFrame();
        picture!.Save(Path.Combine(Environment.GetEnvironmentVariable("SHOTS")!, name + ".png"));
        window.Close();
    }
}
