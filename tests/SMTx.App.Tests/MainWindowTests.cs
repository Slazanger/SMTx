using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using SMTx.App.Tests;

[assembly: AvaloniaTestApplication(typeof(TestAppBuilder))]

namespace SMTx.App.Tests;

public static class TestAppBuilder
{
    public static AppBuilder BuildAvaloniaApp() =>
        AppBuilder.Configure<SmtxApplication>().UseHeadless(new AvaloniaHeadlessPlatformOptions());
}

public sealed class MainWindowTests
{
    [AvaloniaFact]
    public void Main_window_opens_and_shows_the_version()
    {
        var window = new MainWindow { DataContext = new MainWindowViewModel("SMTx", "1.2.3") };

        window.Show();

        Assert.True(window.IsVisible);
        Assert.Equal("SMTx", window.Title);
        Assert.Equal("1.2.3", window.FindControl<TextBlock>("VersionText")?.Text);
        window.Close();
    }

    [Fact]
    public void Version_leaves_out_the_commit()
    {
        string version = MainWindowViewModel.Create().Version;

        Assert.NotEmpty(version);
        Assert.DoesNotContain('+', version);
    }
}
