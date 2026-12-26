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

    public void Refresh() => OnPropertyChanged(nameof(IsOn));
}

public sealed record MarkerPicture(string Path, SKColor Colour);

/// <summary>What every map shows.</summary>
public sealed class MapOptionsViewModel : PanelViewModel
{
    private readonly SettingsService _settings;

    public MapOptionsViewModel(string id, SettingsService settings, Platform platform)
        : base(id)
    {
        _settings = settings;
        Markers = MarkerChoice.All(settings);
        HasLogs = platform.Device.HasFlag(Capabilities.ClientLogs);
        settings.Changed += OnSettingsChanged;
        OnDispose(() => settings.Changed -= OnSettingsChanged);

        // Another workspace changes them too.
        void OnSettingsChanged(AppSettings before)
        {
            if (before.MapOptions != settings.Current.MapOptions || before.Live != settings.Current.Live)
            {
                OnPropertyChanged(string.Empty);
                foreach (var marker in Markers)
                {
                    marker.Refresh();
                }
            }
        }
    }

    public static PanelInfo Info(SettingsService settings, Platform platform) => new(
        "map", () => Strings.MapSection, Icons.Map, id => new MapOptionsViewModel(id, settings, platform));

    public IReadOnlyList<MarkerChoice> Markers { get; }

    public bool ConstellationBorders
    {
        get => _settings.Current.ConstellationBorders;
        set => _settings.Change(s => s with { ConstellationBorders = value });
    }

    public bool TrueSecurity
    {
        get => _settings.Current.TrueSecurity;
        set => _settings.Change(s => s with { TrueSecurity = value });
    }

    public bool SimpleSecurity
    {
        get => _settings.Current.SimpleSecurity;
        set => _settings.Change(s => s with { SimpleSecurity = value });
    }

    /// <summary>Whether there can be reports and characters at all.</summary>
    public bool HasLogs { get; }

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
        set => _settings.Change(s => s with { Live = Live with { CharacterNames = value } });
    }

    public bool OfflineCharacters
    {
        get => Live.OfflineCharacters;
        set => _settings.Change(s => s with { Live = Live with { OfflineCharacters = value } });
    }

    public bool FollowWindow
    {
        get => Live.FollowWindow;
        set => _settings.Change(s => s with { Live = Live with { FollowWindow = value } });
    }

    private LiveMapSettings Live => _settings.Current.Live ?? new();

    // A number box gives null while it is empty.
    private void ChangeLive(decimal? value, Func<LiveMapSettings, int, LiveMapSettings> change)
    {
        if (value is { } seconds)
        {
            _settings.Change(s => s with { Live = change(Live, (int)Math.Clamp(seconds, 0, LiveMapSettings.LongestSeconds)) });
        }
    }
}
