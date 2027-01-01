using Avalonia.Controls;

namespace SMTx.App;

/// <summary>Explains why the app cannot run at the moment, and nothing else.</summary>
public sealed partial class RefusalWindow : Window
{
    public RefusalWindow()
    {
        InitializeComponent();
        CloseButton.Click += (_, _) => Close();
    }
}
