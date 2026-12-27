using System.Collections.Frozen;
using SkiaSharp;
using SMTx.Core.Maps;

namespace SMTx.Map;

public enum TextStyle
{
    SystemName,
    Value,
    ConstellationName,
    CardDetail,
    RegionName,
}

/// <summary>The fonts to write a map with, where the system has none to give, such as in a browser.</summary>
/// <param name="EastAsian">For names in Japanese, Korean and Chinese.</param>
public sealed record MapFonts(SKTypeface Regular, SKTypeface Bold, (SKTypeface Regular, SKTypeface Bold)? EastAsian = null);

/// <summary>The fonts of the map at one text size, and the size of each text in device-independent pixels.</summary>
public sealed class MapText
{
    private static readonly SKTypeface Regular = SKTypeface.Default;
    private static readonly SKTypeface Bold = SKTypeface.FromFamilyName(SKTypeface.Default.FamilyName, SKFontStyle.Bold) ?? Regular;

    // Japanese and Chinese write some shared characters differently, so the language decides, not only the character.
    private static readonly FrozenDictionary<NameLanguage, (SKTypeface Regular, SKTypeface Bold)> EastAsian = new[]
    {
        (Language: NameLanguage.Japanese, Code: "ja", Sample: 'あ'),
        (Language: NameLanguage.Korean, Code: "ko", Sample: '한'),
        (Language: NameLanguage.Chinese, Code: "zh-Hans", Sample: '星'),
    }.ToFrozenDictionary(font => font.Language, font => (Match(SKFontStyle.Normal, font.Code, font.Sample), Match(SKFontStyle.Bold, font.Code, font.Sample)));

    private readonly FrozenDictionary<(TextStyle Style, bool EastAsian), SKFont> _fonts;

    /// <param name="size">1 is the normal text size.</param>
    /// <param name="own">Null for the fonts of the system.</param>
    public MapText(NameLanguage language, float size, MapFonts? own = null)
    {
        Own = own;
        Language = language;
        Size = size;
        _fonts = Enum.GetValues<TextStyle>()
            .SelectMany(style => new[] { (Style: style, EastAsian: false), (Style: style, EastAsian: true) })
            .ToFrozenDictionary(key => key, key => CreateFont(key.Style, key.EastAsian, 1));
    }

    public NameLanguage Language { get; }

    public float Size { get; }

    public MapFonts? Own { get; }

    public SKSize Measure(string text, TextStyle style)
    {
        var font = _fonts[(style, IsEastAsian(text))];
        return new SKSize(font.MeasureText(text), LineHeight(style));
    }

    public float LineHeight(TextStyle style) => MathF.Ceiling(Points(style) * Size * 1.25f);

    /// <summary>The font to draw with. It belongs to the caller, because fonts cannot be shared between threads.</summary>
    public SKFont CreateFont(TextStyle style, string text, float pixelScale) => CreateFont(style, IsEastAsian(text), pixelScale);

    private SKFont CreateFont(TextStyle style, bool eastAsian, float pixelScale)
    {
        bool bold = style is TextStyle.RegionName or TextStyle.Value;
        var (regular, heavy) = Own is { } own ? (eastAsian ? own.EastAsian : null) ?? (own.Regular, own.Bold)
            : eastAsian ? EastAsian.GetValueOrDefault(Language, EastAsian[NameLanguage.Chinese]) : (Regular, Bold);
        return new SKFont(bold ? heavy : regular, Points(style) * Size * pixelScale)
        {
            Subpixel = true,
            Edging = SKFontEdging.Antialias,
        };
    }

    private static float Points(TextStyle style) => style switch
    {
        TextStyle.Value => 9.5f,
        TextStyle.ConstellationName => 12,
        TextStyle.CardDetail => 10,
        TextStyle.RegionName => 12.5f,
        _ => 11.5f,
    };

    private static bool IsEastAsian(string text)
    {
        foreach (char c in text)
        {
            if (c is >= '\u2E80' or (>= '\u1100' and <= '\u11FF'))
            {
                return true;
            }
        }

        return false;
    }

    private static SKTypeface Match(SKFontStyle style, string language, char sample) =>
        SKFontManager.Default.MatchCharacter(null, style, [language], sample) ?? SKTypeface.Default;
}
