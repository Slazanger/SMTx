using System.Collections.Immutable;
using System.Text.Json;
using System.Text.Json.Serialization;
using SMTx.App.Alerts;
using SMTx.App.Live;
using SMTx.App.Settings;
using SMTx.App.World;
using SMTx.Core.Alerts;
using SMTx.Core.Maps;
using SMTx.Map;

namespace SMTx.App.Sharing;

/// <summary>
/// A setup that a player shares with others in a file. It has its own format instead of being part of the settings, so that nothing private can get into it by accident: no
/// sign-ins, no characters and no folders.
/// </summary>
/// <param name="Kind">Distinguishes this file from any other.</param>
public sealed record SharedSetup(
    [property: JsonRequired] string Kind,
    [property: JsonRequired] int Version,
    IReadOnlyList<SavedView>? Views = null,
    IReadOnlyList<AlertRule>? Rules = null,
    IReadOnlyList<string>? Channels = null,
    IReadOnlyList<string>? ClearWords = null,
    IReadOnlyList<string>? Ignored = null,
    IReadOnlyList<Bookmark>? Bookmarks = null)
{
    public const string ThisKind = "smtx-setup";
    public const int CurrentVersion = 2;

    /// <summary>No real setup is this big.</summary>
    public const int MaxBytes = 2_000_000;

    private const int MaxEntries = 2000, LongestText = 1000;

    public static SharedSetup Of(AppSettings settings, bool views, bool rules, bool channels, bool bookmarks)
    {
        var logs = settings.Logs;
        return new(ThisKind, CurrentVersion,
            views ? settings.Views ?? [] : null,

            // Rules for specific characters contain their names, and mean nothing to anybody else.
            rules ? [.. settings.Alerts.ActiveRules.Where(rule => rule.Characters is not { Count: > 0 })] : null,
            channels ? [.. logs.ToFilters().Channels] : null, channels ? [.. logs.ToFilters().ClearWords] : null, channels ? [.. logs.ToFilters().Ignored] : null,
            bookmarks ? settings.Bookmarks ?? [] : null);
    }

    public string Write() => JsonSerializer.Serialize(this, SharingJson.Default.SharedSetup);

    /// <summary>Reads a file that could have been written by anybody, and leaves out anything that makes no sense.</summary>
    /// <exception cref="JsonException">It is not a shared setup.</exception>
    public static SharedSetup Read(string text, MapData map)
    {
        var read = JsonSerializer.Deserialize(text, SharingJson.Default.SharedSetup);
        if (read is not { Kind: ThisKind })
        {
            throw new JsonException(Resources.Strings.SharedOtherFile);
        }

        if (read.Version != CurrentVersion)
        {
            throw new JsonException(Resources.Strings.SharedOtherVersion);
        }

        return read with
        {
            Views = Some(read.Views, view => IsText(view.Name) && Enum.IsDefined(view.Value) && Enum.IsDefined(view.Background) && view.Value != ValueKind.Distance),
            Rules = Some(read.Rules, rule => IsText(rule.Id) && Enum.IsDefined(rule.Trigger) && Enum.IsDefined(rule.Area) && rule.Characters is not { Count: > 0 } && (rule.Texts ?? []).All(IsText))
                ?.Select(rule => rule with
                {
                    Jumps = Math.Clamp(rule.Jumps, 0, 100),
                    QuietSeconds = Math.Clamp(rule.QuietSeconds, 0, 3600),
                    Sound = Sounds.All.Any(sound => sound.Id == rule.Sound) ? rule.Sound : Sounds.All[0].Id,
                    Actions = rule.Actions & (AlertActions.Sound | AlertActions.Notification | AlertActions.Flash | AlertActions.Speech),
                }).ToList(),
            Channels = Some(read.Channels, IsText),
            ClearWords = Some(read.ClearWords, IsText),
            Ignored = Some(read.Ignored, IsText),
            Bookmarks = Some(read.Bookmarks, bookmark => map.Find(new SystemId(bookmark.System)) is not null && bookmark.Colour is not null && (bookmark.Note is null || bookmark.Note.Length <= LongestText)),
        };

        static bool IsText(string? word) => !string.IsNullOrWhiteSpace(word) && word.Length <= LongestText;

        static List<T>? Some<T>(IReadOnlyList<T>? all, Func<T, bool> isGood)
            where T : class => all?.OfType<T>().Where(isGood).Take(MaxEntries).ToList();
    }
}

/// <summary>Adds imported items to what the player already has.</summary>
internal static class Merging
{
    /// <summary>An existing one with the same name is replaced.</summary>
    public static AppSettings WithViews(this AppSettings settings, IReadOnlyList<SavedView> views) =>
        settings with { Views = Merge(settings.Views, views, view => view.Name) };

    /// <summary>An existing one with the same ID is replaced.</summary>
    public static AppSettings WithRules(this AppSettings settings, IReadOnlyList<AlertRule> rules)
    {
        var alerts = settings.Alerts;
        return settings with { Alerts = alerts with { Rules = Merge(alerts.ActiveRules, rules, rule => rule.Id), Version = AlertSettings.CurrentVersion } };
    }

    /// <summary>Anything the player never changed is replaced, because the default words are only a guess.</summary>
    public static AppSettings WithWords(this AppSettings settings, IReadOnlyList<string> channels, IReadOnlyList<string> clear, IReadOnlyList<string> ignored)
    {
        var logs = settings.Logs;
        return settings with { Logs = logs with { Channels = Words(logs.Channels, channels), ClearWords = Words(logs.ClearWords, clear), Ignored = Words(logs.Ignored, ignored) } };

        static IReadOnlyList<string>? Words(IReadOnlyList<string>? before, IReadOnlyList<string> more) => more.Count == 0 ? before : [.. (before ?? []).Concat(more).Distinct(StringComparer.OrdinalIgnoreCase)];
    }

    /// <summary>An existing one for the same system is replaced.</summary>
    public static AppSettings WithBookmarks(this AppSettings settings, IReadOnlyList<Bookmark> bookmarks) =>
        settings with { Bookmarks = Merge(settings.Bookmarks, bookmarks, bookmark => bookmark.System) };

    private static T[] Merge<T, TKey>(IReadOnlyList<T>? before, IReadOnlyList<T> more, Func<T, TKey> key)
        where TKey : notnull
    {
        var added = more.DistinctBy(key).ToDictionary(key);
        T[] kept = [.. (before ?? []).Select(entry => added.Remove(key(entry), out var other) ? other : entry)];
        return [.. kept, .. added.Values];
    }
}

[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase, DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull, UseStringEnumConverter = true, WriteIndented = true)]
[JsonSerializable(typeof(SharedSetup))]
internal sealed partial class SharingJson : JsonSerializerContext;
