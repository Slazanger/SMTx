using System.Reflection;

namespace SMTx.App;

/// <summary>What the main window shows until phase 1 gives it a map.</summary>
public sealed record MainWindowViewModel(string Product, string Version)
{
    public static MainWindowViewModel Create()
    {
        string version = typeof(MainWindowViewModel).Assembly
            .GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion ?? "";

        // The SDK appends "+<full commit>", which is too long to show.
        return new MainWindowViewModel("SMTx", version.Split('+')[0]);
    }
}
