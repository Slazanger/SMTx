using CommunityToolkit.Mvvm.ComponentModel;
using SkiaSharp;
using SMTx.App.Live;
using SMTx.App.Panels;
using SMTx.App.Resources;
using SMTx.App.Settings;
using SMTx.Map;

namespace SMTx.App.Options;

/// <summary>A kind of marker that can be turned off.</summary>
public sealed class MarkerChoice(string name, Func<IReadOnlyList<MarkerPicture>> icons, Func<bool> get, Action<bool> set) : ObservableObject
{
    public static IReadOnlyList<MarkerChoice> All(SettingsService settings) =>
    [
        Permanent(settings, SystemMarkers.PointsOfInterest, Strings.MarkerPoints, MarkerIcon.MarketHub, MarkerIcon.PointOfInterest, MarkerIcon.JoveGate),
        Permanent(settings, SystemMarkers.Invasion, Strings.MarkerInvasion, MarkerIcon.Triglavian, MarkerIcon.Edencom),
        Permanent(settings, SystemMarkers.JoveObservatories, Strings.MarkerObservatories, MarkerIcon.JoveObservatory),
        Permanent(settings, SystemMarkers.BlueStars, Strings.MarkerBlueStars, MarkerIcon.BlueStar),
        Permanent(settings, SystemMarkers.IceBelts, Strings.MarkerIce, MarkerIcon.IceBelt),
    ];

    /// <summary>The markers for the player's characters.</summary>
    public static IReadOnlyList<MarkerChoice> OfCharacters(SettingsService settings)
    {
        return
        [
            new(Strings.HomesOnMap, () => Icon(MarkerShapes.Home), () => settings.Current.Layers.Homes, isOn => settings.ChangeLayers(layers => layers with { Homes = isOn })),
            new(Strings.ClonesOnMap, () => Icon(MarkerShapes.Clone), () => settings.Current.Layers.Clones, isOn => settings.ChangeLayers(layers => layers with { Clones = isOn })),
        ];

        IReadOnlyList<MarkerPicture> Icon(string path) => [new(path, ColourSchemes.Current(settings.Current).Theme.Character)];
    }

    public string Name => name;

    public IReadOnlyList<MarkerPicture> Icons => icons();

    public bool IsOn
    {
        get => get();
        set => set(value);
    }

    public void Refresh() => OnPropertyChanged(string.Empty);

    private static MarkerChoice Permanent(SettingsService settings, SystemMarkers marker, string name, params MarkerIcon[] icons)
    {
        MarkerPicture[] pictures = [.. icons.Select(icon => new MarkerPicture(MarkerShapes.PathOf(icon), MapTheme.Of(icon)))];
        return new(name, () => pictures, () => settings.Current.Layers.Markers.HasFlag(marker), isOn => settings.ChangeLayers(layers => layers.With(marker, isOn)));
    }
}

public sealed record MarkerPicture(string Path, SKColor Colour);

/// <summary>The options for what every map shows.</summary>
public sealed class MapOptionsViewModel : PanelViewModel
{
    public const string PanelId = "map";

    private readonly SettingsService _settings;

    public MapOptionsViewModel(string id, SettingsService settings, Platform platform)
        : base(id)
    {
        _settings = settings;
        Markers = MarkerChoice.All(settings);
        CharacterMarkers = MarkerChoice.OfCharacters(settings);
        HasLogs = platform.Device.HasFlag(Capabilities.ClientLogs);
        settings.Changed += OnSettingsChanged;
        OnDispose(() => settings.Changed -= OnSettingsChanged);

        // Switching to another workspace changes these options too.
        void OnSettingsChanged(AppSettings before)
        {
            if (before.MapOptions != settings.Current.MapOptions || before.Layers != settings.Current.Layers || before.Live != settings.Current.Live || before.Scheme != settings.Current.Scheme || before.Schemes != settings.Current.Schemes)
            {
                OnPropertyChanged(string.Empty);
                foreach (var marker in Markers.Concat(CharacterMarkers))
                {
                    marker.Refresh();
                }
            }
        }
    }

    public static PanelInfo Info(SettingsService settings, Platform platform) => new(
        PanelId, () => Strings.MapSection, Icons.Map, id => new MapOptionsViewModel(id, settings, platform));

    public IReadOnlyList<MarkerChoice> Markers { get; }

    public IReadOnlyList<MarkerChoice> CharacterMarkers { get; }

    /// <summary>The large region names behind the systems.</summary>
    public bool RegionNames
    {
        get => _settings.Current.Layers.RegionNames;
        set => _settings.ChangeLayers(layers => layers with { RegionNames = value });
    }

    public bool ConstellationBorders
    {
        get => _settings.Current.Layers.ConstellationBorders;
        set => _settings.ChangeLayers(layers => layers with { ConstellationBorders = value });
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

    /// <summary>Whether reports and characters are available at all.</summary>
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
        get => _settings.Current.Layers.CharacterNames;
        set => _settings.ChangeLayers(layers => layers with { CharacterNames = value });
    }

    public bool OfflineCharacters
    {
        get => _settings.Current.Layers.OfflineCharacters;
        set => _settings.ChangeLayers(layers => layers with { OfflineCharacters = value });
    }

    private LiveMapSettings Live => _settings.Current.Live;

    // A number box returns null while it is empty.
    private void ChangeLive(decimal? value, Func<LiveMapSettings, int, LiveMapSettings> change)
    {
        if (value is { } seconds)
        {
            _settings.Change(s => s with { Live = change(Live, (int)Math.Clamp(seconds, 0, LiveMapSettings.LongestSeconds)) });
        }
    }
}
