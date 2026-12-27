using System.Collections.Immutable;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Media;

namespace SMTx.App.GameLog;

/// <summary>Shows a message with the value in it bold and in a colour. The words themselves are never changed.</summary>
public sealed class GameLogText : TextBlock
{
    public static readonly StyledProperty<ImmutableArray<GameLogWord>> WordsProperty = AvaloniaProperty.Register<GameLogText, ImmutableArray<GameLogWord>>(nameof(Words));

    public static readonly StyledProperty<IBrush?> ValueBrushProperty = AvaloniaProperty.Register<GameLogText, IBrush?>(nameof(ValueBrush));

    public ImmutableArray<GameLogWord> Words
    {
        get => GetValue(WordsProperty);
        set => SetValue(WordsProperty, value);
    }

    public IBrush? ValueBrush
    {
        get => GetValue(ValueBrushProperty);
        set => SetValue(ValueBrushProperty, value);
    }

    protected override Type StyleKeyOverride => typeof(TextBlock);

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property != WordsProperty)
        {
            return;
        }

        // Nearly all messages are a plain text, which takes less to draw.
        if (Words is { IsDefault: false } words && words.Any(word => word.IsValue))
        {
            var inlines = new InlineCollection();
            foreach (var word in words)
            {
                var run = new Run(word.Text);
                if (word.IsValue)
                {
                    run.FontWeight = FontWeight.SemiBold;
                    run[!TextElement.ForegroundProperty] = this[!ValueBrushProperty];
                }

                inlines.Add(run);
            }

            Inlines = inlines;
        }
        else
        {
            Inlines = null;
            Text = Words.IsDefault ? null : string.Concat(Words.Select(word => word.Text));
        }
    }
}
