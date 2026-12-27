using System.Text;

namespace SMTx.Core.Maps;

/// <summary>Makes wide Latin letters and narrow Japanese ones what they are elsewhere, because keyboards in East Asia type both.</summary>
internal static class TextWidth
{
    // In the order of Unicode, from U+FF61 on.
    private const string Katakana = "。「」、・ヲァィゥェォャュョッーアイウエオカキクケコサシスセソタチツテトナニヌネノハヒフヘホマミムメモヤユヨラリルレロワン";

    private static readonly bool HasSystem = Try();

    public static string Fold(string text) => HasSystem ? text.Normalize(NormalizationForm.FormKC) : FoldByHand(text);

    /// <summary>What the names of systems need of it, for browsers: .NET leaves the full rules out there.</summary>
    internal static string FoldByHand(string text)
    {
        if (Ascii.IsValid(text))
        {
            return text;
        }

        return string.Create(text.Length, text, static (to, from) =>
        {
            for (int i = 0; i < to.Length; i++)
            {
                to[i] = from[i] switch
                {
                    >= '\uFF01' and <= '\uFF5E' and var wide => (char)(wide - '\uFF01' + '!'),
                    '\u3000' or '\u00A0' => ' ',
                    >= '\uFF61' and <= '\uFF9D' and var narrow => Katakana[narrow - '\uFF61'],
                    '\uFF9E' => '\u3099', // these two marks join the letter before them in the next step
                    '\uFF9F' => '\u309A',
                    var other => other,
                };
            }
        }).Normalize(NormalizationForm.FormC);
    }

    private static bool Try()
    {
        try
        {
            return "\uFF21".Normalize(NormalizationForm.FormKC) == "A";
        }
        catch (PlatformNotSupportedException)
        {
            return false;
        }
    }
}
