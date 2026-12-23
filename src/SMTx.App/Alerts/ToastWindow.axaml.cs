using Avalonia.Controls;
using Avalonia.Input;

namespace SMTx.App.Alerts;

public sealed partial class ToastWindow : Window
{
    public ToastWindow(string title, string text, bool isUrgent)
    {
        InitializeComponent();
        TitleText.Text = title;
        MessageText.Text = text;
        MessageText.IsVisible = text.Length > 0;
        UrgentIcon.IsVisible = isUrgent;
        CloseButton.Click += (_, _) => Close();
        Body.PointerReleased += (_, e) =>
        {
            if (e.InitialPressMouseButton == MouseButton.Left)
            {
                Clicked?.Invoke();
            }
        };
    }

    // For the designer.
    public ToastWindow()
        : this("", "", false)
    {
    }

    public event Action? Clicked;
}
