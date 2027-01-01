using SkiaSharp;
using SMTx.App.Alerts;
using SMTx.App.Maps;
using SMTx.App.Settings;
using SMTx.App.World;

namespace SMTx.App.Details;

/// <summary>The player's bookmark for the system. Without one, there is nothing to edit.</summary>
public sealed class SystemBookmark(MapWorkspace maps, Navigation navigation, SettingsService settings) : DetailsPart(maps, navigation)
{
    public bool Exists => Bookmark is not null;

    public IReadOnlyList<Choice<string>> Colours { get; } = Bookmarks.Colours;

    public Choice<string>? Colour
    {
        get => Colours.FirstOrDefault(choice => choice.Value == Bookmark?.Colour);
        set
        {
            if (value is not null && Bookmark is { } bookmark)
            {
                settings.Put(bookmark with { Colour = value.Value });
            }
        }
    }

    public SKColor Paint => Bookmark?.ColourOf() ?? default;

    public string Note
    {
        get => Bookmark?.Note ?? "";
        set
        {
            if (Bookmark is { } bookmark)
            {
                settings.Put(bookmark with { Note = string.IsNullOrWhiteSpace(value) ? null : value });
            }
        }
    }

    public bool Alerts
    {
        get => Bookmark?.Alerts == true;
        set
        {
            if (Bookmark is { } bookmark)
            {
                settings.Put(bookmark with { Alerts = value });
            }
        }
    }

    private Bookmark? Bookmark => System is { } system ? settings.Find(system.Id) : null;
}
