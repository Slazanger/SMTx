using Avalonia.Controls;

namespace SMTx.App.Characters;

/// <summary>The characters in a window of their own, which stays open beside the maps so that every change can be seen at once.</summary>
public sealed partial class CharacterWindow : Window
{
    public CharacterWindow() => InitializeComponent();
}
