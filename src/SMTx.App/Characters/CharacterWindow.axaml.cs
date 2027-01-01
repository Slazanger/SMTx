using Avalonia.Controls;

namespace SMTx.App.Characters;

/// <summary>The characters in their own window, which stays open beside the maps so that every change is visible immediately.</summary>
public sealed partial class CharacterWindow : Window
{
    public CharacterWindow() => InitializeComponent();
}
