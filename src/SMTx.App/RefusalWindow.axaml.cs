using Avalonia.Controls;

namespace SMTx.App;

/// <summary>Says why the app cannot run now, and nothing else.</summary>
public sealed partial class RefusalWindow : Window
{
    public RefusalWindow()
    {
        InitializeComponent();
        CloseButton.Click += (_, _) => Close();
    }
}
