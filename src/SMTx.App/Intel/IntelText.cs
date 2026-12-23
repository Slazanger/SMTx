using System.Collections.Immutable;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Media;
using SMTx.Core.Intel;

namespace SMTx.App.Intel;

/// <summary>
/// Shows a message with what was recognised in it: systems and gates bold, ships italic, pilots underlined, and guesses with dots below.
/// The words themselves are never changed.
/// </summary>
public sealed class IntelText : TextBlock
{
    public static readonly StyledProperty<ImmutableArray<IntelWord>> WordsProperty = AvaloniaProperty.Register<IntelText, ImmutableArray<IntelWord>>(nameof(Words));

    private static readonly TextDecorationCollection Guess =
        [new TextDecoration { Location = TextDecorationLocation.Underline, StrokeThickness = 1, StrokeDashArray = [1, 2], StrokeThicknessUnit = TextDecorationUnit.Pixel }];

    public ImmutableArray<IntelWord> Words
    {
        get => GetValue(WordsProperty);
        set => SetValue(WordsProperty, value);
    }

    protected override Type StyleKeyOverride => typeof(TextBlock);

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == WordsProperty)
        {
            Inlines = [];
            foreach (var word in Words.IsDefault ? [] : Words)
            {
                Inlines.Add(new Run(word.Text)
                {
                    FontWeight = word.Kind is IntelPartKind.System or IntelPartKind.Gate or IntelPartKind.Count or IntelPartKind.Clear ? FontWeight.Bold : FontWeight.Normal,
                    FontStyle = word.Kind is IntelPartKind.Ship or IntelPartKind.ShipClass ? FontStyle.Italic : FontStyle.Normal,
                    TextDecorations = word.IsGuess && word.Kind != IntelPartKind.Text ? Guess : null,
                });
            }
        }
    }
}
