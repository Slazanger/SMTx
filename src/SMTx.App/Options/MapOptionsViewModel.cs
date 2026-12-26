using CommunityToolkit.Mvvm.ComponentModel;
using SkiaSharp;
using SMTx.App.Live;
using SMTx.App.Panels;
using SMTx.App.Resources;
using SMTx.App.Settings;
using SMTx.Map;

namespace SMTx.App.Options;

/// <summary>A kind of marker that can be turned off.</summary>
public sealed class MarkerChoice(SettingsService settings, SystemMarkers marker, string name, params MarkerIcon[] icons) : ObservableObject
{
    public static IReadOnlyList<MarkerChoice> All(SettingsService settings) =>
    [
        new(settings, SystemMarkers.PointsOfInterest, Strings.MarkerPoints, MarkerIcon.MarketHub, MarkerIcon.PointOfInterest, MarkerIcon.JoveGate),
        new(settings, SystemMarkers.Invasion, Strings.MarkerInvasion, MarkerIcon.Triglavian, MarkerIcon.Edencom),
        new(settings, SystemMarkers.JoveObservatories, Strings.MarkerObservatories, MarkerIcon.JoveObservatory),
        new(settings, SystemMarkers.BlueStars, Strings.MarkerBlueStars, MarkerIcon.BlueStar),
        new(settings, SystemMarkers.IceBelts, Strings.MarkerIce, MarkerIcon.IceBelt),
    ];

    public string Name => name;

    public IReadOnlyList<MarkerPicture> Icons { get; } = [.. icons.Select(icon => new MarkerPicture(MarkerShapes.PathOf(icon), MapTheme.Of(icon)))];

    public bool IsOn
    {
        get => settings.Current.Markers.HasFlag(marker);
        set => settings.Change(s => s with { Markers = value ? s.Markers | marker : s.Markers & ~marker });
    }
}

public sealed record MarkerPicture(string Path, SKColor Colour);

/// <summary>What every map shows.</summary>
public sealed class MapOptionsViewModel(string id, SettingsService settings, Platform platform) : PanelViewModel(id)
{
    public static PanelInfo Info(SettingsService settings, Platform platform) => new(
        "map", () => Strings.MapSection, Icons.Map, id => new MapOptionsViewModel(id, settings, platform));

    public IReadOnlyList<MarkerChoice> Markers { get; } = MarkerChoice.All(settings);

    public bool ConstellationBorders
    {
        get => settings.Current.ConstellationBorders;
        set => settings.Change(s => s with { ConstellationBorders = value });
    }

    public bool TrueSecurity
    {
        get => settings.Current.TrueSecurity;
        set => settings.Change(s => s with { TrueSecurity = value });
    }

    public bool SimpleSecurity
    {
        get => settings.Current.SimpleSecurity;
        set => settings.Change(s => s with { SimpleSecurity = value });
    }

    /// <summary>Whether there can be reports and characters at all.</summary>
    public bool HasLogs { get; } = platform.Device.HasFlag(Capabilities.ClientLogs);

    public decimal? FreshSeconds
    {
        get => Live.FreshSeconds;
        set => ChangeLive(value, (live, seconds) => live with { FreshSeconds = seconds });
    }

    public decimal? StaleSeconds
    {
        get => Live.StaleSeconds;
        set => ChangeLive(value, (live, seconds) => live with { StaleSeconds = seconds });
    }

    public decimal? HistoricSeconds
    {
        get => Live.HistoricSeconds;
        set => ChangeLive(value, (live, seconds) => live with { HistoricSeconds = seconds });
    }

    public static decimal LongestSeconds => LiveMapSettings.LongestSeconds;

    public bool CharacterNames
    {
        get => Live.CharacterNames;
        set => settings.Change(s => s with { Live = Live with { CharacterNames = value } });
    }

    public bool OfflineCharacters
    {
        get => Live.OfflineCharacters;
        set => settings.Change(s => s with { Live = Live with { OfflineCharacters = value } });
    }

    public bool FollowWindow
    {
        get => Live.FollowWindow;
        set => settings.Change(s => s with { Live = Live with { FollowWindow = value } });
    }

    private LiveMapSettings Live => settings.Current.Live ?? new();

    // A number box gives null while it is empty.
    private void ChangeLive(decimal? value, Func<LiveMapSettings, int, LiveMapSettings> change)
    {
        if (value is { } seconds)
        {
            settings.Change(s => s with { Live = change(Live, (int)Math.Clamp(seconds, 0, LiveMapSettings.LongestSeconds)) });
        }
    }
}
