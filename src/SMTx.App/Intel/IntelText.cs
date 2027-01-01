using System.Collections.Immutable;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Markup.Xaml.MarkupExtensions;
using Avalonia.Media;
using SMTx.App.World;
using SMTx.Core.Intel;
using SMTx.Core.Organisations;

namespace SMTx.App.Intel;

/// <summary>Part of a message that is shown in its own style.</summary>
/// <param name="Level">The standing towards the alliance that this part names. Neutral for anything else.</param>
public sealed record IntelWord(string Text, IntelPartKind Kind, bool IsGuess, StandingLevel Level = StandingLevel.Neutral);

/// <summary>
/// Shows messages with the recognised parts highlighted: systems and gates in bold, ships in italics, and guesses with a dotted underline.
/// The words themselves are never changed.
/// </summary>
public sealed class IntelText : TextBlock
{
    public static readonly StyledProperty<ImmutableArray<ImmutableArray<IntelWord>>> LinesProperty =
        AvaloniaProperty.Register<IntelText, ImmutableArray<ImmutableArray<IntelWord>>>(nameof(Lines));

    public static readonly StyledProperty<bool> IsOneLineProperty = AvaloniaProperty.Register<IntelText, bool>(nameof(IsOneLine));

    private static readonly TextDecorationCollection Guess =
        [new TextDecoration { Location = TextDecorationLocation.Underline, StrokeThickness = 1, StrokeDashArray = [1, 2], StrokeThicknessUnit = TextDecorationUnit.Pixel }];

    public ImmutableArray<ImmutableArray<IntelWord>> Lines
    {
        get => GetValue(LinesProperty);
        set => SetValue(LinesProperty, value);
    }

    /// <summary>Puts all messages on one line, one after another.</summary>
    public bool IsOneLine
    {
        get => GetValue(IsOneLineProperty);
        set => SetValue(IsOneLineProperty, value);
    }

    protected override Type StyleKeyOverride => typeof(TextBlock);

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == LinesProperty || change.Property == IsOneLineProperty)
        {
            var inlines = new InlineCollection();
            foreach (var line in Lines.IsDefault ? [] : Lines)
            {
                if (inlines.Count > 0)
                {
                    inlines.Add(IsOneLine ? new Run(" · ") : new LineBreak());
                }

                foreach (var word in line)
                {
                    var run = new Run(word.Text)
                    {
                        FontWeight = word.Kind is IntelPartKind.System or IntelPartKind.Gate or IntelPartKind.Count or IntelPartKind.Clear ? FontWeight.Bold : FontWeight.Normal,
                        FontStyle = word.Kind is IntelPartKind.Ship or IntelPartKind.ShipClass ? FontStyle.Italic : FontStyle.Normal,
                        TextDecorations = word.IsGuess && word.Kind != IntelPartKind.Text ? Guess : null,
                    };
                    if (word.Level != StandingLevel.Neutral)
                    {
                        run[!TextElement.ForegroundProperty] = new DynamicResourceExtension(StandingLook.BrushOf(word.Level));
                    }

                    inlines.Add(run);
                }
            }

            Inlines = inlines;
        }
    }
}
