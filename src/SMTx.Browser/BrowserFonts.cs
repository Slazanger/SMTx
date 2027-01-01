using System.Diagnostics;
using Avalonia.Media;
using Avalonia.Media.Fonts;
using Avalonia.Platform;
using SkiaSharp;
using SMTx.App.Resources;
using SMTx.Core.Maps;
using SMTx.Map;

namespace SMTx.Browser;

/// <summary>
/// A browser gives .NET no fonts, so they come with the app: Inter for most languages, and a large font for each East Asian language,
/// which is only downloaded for players who use that language.
/// </summary>
/// <param name="family">The family name inside the East Asian font. Null if there is none.</param>
internal sealed class BrowserFonts(string? family, byte[]? regular, byte[]? bold)
{
    private static readonly Uri Key = new("fonts:SMTx");

    public FontManagerOptions Options => family is null ? new() { DefaultFamilyName = "fonts:Inter#Inter" }
        : new() { DefaultFamilyName = "fonts:Inter#Inter", FontFallbacks = [new FontFallback { FontFamily = new FontFamily($"{Key}#{family}") }] };

    /// <param name="page">Any page of the site. The fonts are next to it.</param>
    public static async Task<BrowserFonts> LoadAsync(AppLanguage language, Uri page)
    {
        string? country = language.Names switch
        {
            NameLanguage.Japanese => "JP",
            NameLanguage.Korean => "KR",
            NameLanguage.Chinese => "SC",
            _ => null,
        };
        if (country is null)
        {
            return new(null, null, null);
        }

        try
        {
            using var http = new HttpClient();
            byte[][] both = await Task.WhenAll(new[] { "Regular", "Bold" }.Select(weight => http.GetByteArrayAsync(new Uri(page, $"fonts/NotoSans{country}-{weight}.otf"))));
            return new($"Noto Sans {country}", both[0], both[1]);
        }
        catch (HttpRequestException error)
        {
            Trace.TraceWarning($"The font for this language cannot be loaded: {error.Message}");
            return new(null, null, null);
        }
    }

    public void AddTo(FontManager fonts)
    {
        if (regular is not null && bold is not null)
        {
            fonts.AddFontCollection(new Collection(regular, bold));
        }
    }

    public MapFonts ForMap() => new(Inter("Regular"), Inter("Bold"), regular is null || bold is null ? null : (Read(regular), Read(bold)));

    private static SKTypeface Read(byte[] font)
    {
        using var data = SKData.CreateCopy(font);
        return SKTypeface.FromData(data);
    }

    private static SKTypeface Inter(string weight)
    {
        using var file = AssetLoader.Open(new Uri($"avares://Avalonia.Fonts.Inter/Assets/Inter-{weight}.ttf"));
        return SKTypeface.FromStream(file);
    }

    private sealed class Collection : FontCollectionBase
    {
        public Collection(params byte[][] fonts)
        {
            foreach (byte[] font in fonts)
            {
                TryAddGlyphTypeface(new MemoryStream(font), out _);
            }
        }

        public override Uri Key => BrowserFonts.Key;
    }
}
