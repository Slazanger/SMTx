using System.Collections.Immutable;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Markup.Xaml.MarkupExtensions;
using SMTx.App.Intel;
using SMTx.App.Live;
using SMTx.App.Resources;
using SMTx.Core.Intel;
using SMTx.Core.Organisations;

namespace SMTx.App.World;

/// <summary>The name of an alliance that the active character has a standing towards, as it appears in a text.</summary>
/// <param name="Value">The standing as a number, shown after the name. Empty where there is only room for the colour.</param>
public sealed record NameMark(string Name, StandingLevel Level, string Value)
{
    /// <summary>The name as displayed, in the colour of the standing.</summary>
    public string Shown => Value.Length > 0 ? $"{Name} [{Value}]" : Name;

    /// <summary>The standing in words, because colour alone is not enough.</summary>
    public string Text => $"{Strings.BackgroundStandings}: {WorldText.Of(Level)}";

    /// <summary>
    /// Null if there is nothing to show: no alliance, no name yet, no standings, a neutral standing, or the player turned it off.
    /// A standing towards a corporation says nothing about its alliance.
    /// </summary>
    public static NameMark? Of(LiveSituation situation, AllianceId? alliance, string? name) =>
        situation.ColoursAlliances && alliance is { } id && name is { Length: > 0 } && situation.Standings?.Of(id, null) is { } standing && Standings.LevelOf(standing) is var level and not StandingLevel.Neutral
            ? new(name, level, standing.ToString("+0.0;−0.0", Strings.Culture)) : null;
}

/// <summary>Splits a line into words, with the name of an alliance as a word of its own.</summary>
internal static class NameWords
{
    public static ImmutableArray<IntelWord> Of(string text, NameMark? mark)
    {
        if (mark is null || text.LastIndexOf(mark.Name, StringComparison.Ordinal) is not (>= 0 and var start))
        {
            return [Plain(text)];
        }

        // Colour alone is not enough, so the line ends with the standing in words.
        return [Plain(text[..start]), Plain(mark.Shown) with { Level = mark.Level }, Plain($"{text[(start + mark.Name.Length)..]} · {mark.Text}")];

        static IntelWord Plain(string part) => new(part, IntelPartKind.Text, false);
    }
}

/// <summary>Colours the name of an alliance in a text by its standing. The rest of the text keeps its own colour.</summary>
public static class StandingLook
{
    public static readonly AttachedProperty<NameMark?> MarkProperty = AvaloniaProperty.RegisterAttached<TextBlock, NameMark?>("Mark", typeof(StandingLook));

    static StandingLook()
    {
        MarkProperty.Changed.AddClassHandler<TextBlock>((block, _) => Show(block));
        TextBlock.TextProperty.Changed.AddClassHandler<TextBlock>((block, _) =>
        {
            if (block.IsSet(MarkProperty))
            {
                Show(block);
            }
        });
    }

    public static NameMark? GetMark(TextBlock block) => block.GetValue(MarkProperty);

    public static void SetMark(TextBlock block, NameMark? mark) => block.SetValue(MarkProperty, mark);

    /// <summary>The name of the brush in Theme/Tokens.axaml.</summary>
    public static string BrushOf(StandingLevel level) => $"Standing{level}";

    private static void Show(TextBlock block)
    {
        var mark = GetMark(block);
        string text = block.Text ?? "";

        // The alliance comes after the pilot, who may have the same name.
        int start = mark is null ? -1 : text.LastIndexOf(mark.Name, StringComparison.Ordinal);
        AutomationProperties.SetHelpText(block, start < 0 ? null : mark!.Text);
        if (start < 0)
        {
            block.Inlines?.Clear();
            return;
        }

        var name = new Run(mark!.Shown);
        name[!TextElement.ForegroundProperty] = new DynamicResourceExtension(BrushOf(mark.Level));
        int end = start + mark.Name.Length;
        var parts = new InlineCollection();
        if (start > 0)
        {
            parts.Add(new Run(text[..start]));
        }

        parts.Add(name);
        if (end < text.Length)
        {
            parts.Add(new Run(text[end..]));
        }

        block.Inlines = parts;
    }
}
