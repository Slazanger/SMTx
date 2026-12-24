using System.Globalization;
using Avalonia.Media;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SkiaSharp;
using SMTx.App.Live;
using SMTx.App.Panels;
using SMTx.App.Resources;
using SMTx.App.Settings;
using SMTx.App.Updates;
using SMTx.Map;

namespace SMTx.App.Preferences;

/// <param name="Code">What is saved. Null follows the operating system.</param>
public sealed record LanguageChoice(string? Code, string Name);

public sealed record TextSizeChoice(float Size)
{
    public string Name => Size.ToString("P0", CultureInfo.CurrentCulture);
}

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

/// <summary>One colour of the chosen scheme.</summary>
public sealed class ColourChoice(ThemeColour colour, Func<MapTheme> theme, Action<ThemeColour, SKColor> change) : ObservableObject
{
    public string Name => colour.Name();

    public Color Value
    {
        get
        {
            var now = colour.Get(theme());
            return Color.FromRgb(now.Red, now.Green, now.Blue);
        }

        set
        {
            if (value != Value)
            {
                change(colour, new SKColor(value.R, value.G, value.B));
                OnPropertyChanged();
            }
        }
    }

    public void Refresh() => OnPropertyChanged(nameof(Value));
}

/// <summary>The player's choices. Each one works at once and is saved by itself.</summary>
public sealed partial class PreferencesViewModel : PanelViewModel
{
    private readonly SettingsService _settings;

    public PreferencesViewModel(string id, SettingsService settings, Platform platform, UpdateViewModel update)
        : base(id)
    {
        (_settings, Update) = (settings, update);
        HasLogs = platform.Device.HasFlag(Capabilities.ClientLogs);
        HasTray = platform.Tray is not null;
        MayNotStayOnTop = platform.Overlays?.Support.StaysOnTop == false;
        Languages = [new(null, Strings.LanguageSystem), .. AppLanguage.All.Select(language => new LanguageChoice(language.Code, language.Name))];
        Markers =
            MarkerChoice.All(settings);
        Colours = [.. ThemeColours.All.Select(colour => new ColourChoice(colour, () => Scheme.Theme, ChangeColour))];
        settings.Changed += OnSettingsChanged;
        OnDispose(() => settings.Changed -= OnSettingsChanged);
    }

    public static PanelInfo Info(SettingsService settings, Platform platform, UpdateViewModel update) => new(
        "preferences", () => Strings.PanelPreferences, Icons.Preferences, id => new PreferencesViewModel(id, settings, platform, update));

    public UpdateViewModel Update { get; }

    public IReadOnlyList<LanguageChoice> Languages { get; }

    public LanguageChoice Language
    {
        get => Languages.FirstOrDefault(choice => choice.Code == _settings.Current.Language) ?? Languages[0];
        set => Change(value, s => s with { Language = value.Code });
    }

    public IReadOnlyList<TextSizeChoice> TextSizes { get; } = [.. TextSizeSteps.All.Select(size => new TextSizeChoice(size))];

    public TextSizeChoice TextSize
    {
        get => TextSizes.MinBy(choice => Math.Abs(choice.Size - _settings.Current.TextSize))!;
        set => Change(value, s => s with { TextSize = value.Size });
    }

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

    public bool HasTray { get; }

    public bool MayNotStayOnTop { get; }

    public bool OnTop
    {
        get => Desktop.OnTop;
        set => _settings.Change(s => s with { Desktop = Desktop with { OnTop = value } });
    }

    public bool MinimiseToTray
    {
        get => Desktop.MinimiseToTray;
        set => _settings.Change(s => s with { Desktop = Desktop with { MinimiseToTray = value } });
    }

    public bool CloseToTray
    {
        get => Desktop.CloseToTray;
        set => _settings.Change(s => s with { Desktop = Desktop with { CloseToTray = value } });
    }

    private DesktopSettings Desktop => _settings.Current.Desktop ?? new();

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

    public IReadOnlyList<ColourScheme> Schemes => ColourSchemes.All(_settings.Current);

    public ColourScheme Scheme
    {
        get => ColourSchemes.Current(_settings.Current);
        set => Change(value, s => s with { Scheme = value.Id });
    }

    /// <summary>The colours that come with the app cannot be changed, so there is always a way back.</summary>
    public bool IsOwnScheme => !Scheme.IsBuiltIn;

    public string SchemeName
    {
        get => Scheme.Name;
        set
        {
            if (IsOwnScheme && !string.IsNullOrWhiteSpace(value))
            {
                Replace(Scheme, value.Trim(), Scheme.Theme);
            }
        }
    }

    public IReadOnlyList<ColourChoice> Colours { get; }

    [RelayCommand]
    private void CopyScheme()
    {
        var saved = ColourSchemes.Save(Guid.NewGuid().ToString("N"), Strings.SchemeCopyName, Scheme.Theme);
        _settings.Change(s => s with { Schemes = [.. s.Schemes ?? [], saved], Scheme = saved.Id });
    }

    [RelayCommand(CanExecute = nameof(IsOwnScheme))]
    private void DeleteScheme()
    {
        string id = Scheme.Id;
        _settings.Change(s => s with { Schemes = [.. (s.Schemes ?? []).Where(scheme => scheme.Id != id)], Scheme = ColourSchemes.Default });
    }

    // A number box gives null while it is empty.
    private void ChangeLive(decimal? value, Func<LiveMapSettings, int, LiveMapSettings> change)
    {
        if (value is { } seconds)
        {
            _settings.Change(s => s with { Live = change(Live, (int)Math.Clamp(seconds, 0, LiveMapSettings.LongestSeconds)) });
        }
    }

    // A list box sets null while its items change. That is not a choice.
    private void Change(object? value, Func<AppSettings, AppSettings> change)
    {
        if (value is not null)
        {
            _settings.Change(change);
        }
    }

    private void ChangeColour(ThemeColour colour, SKColor value)
    {
        if (IsOwnScheme)
        {
            Replace(Scheme, Scheme.Name, colour.With(Scheme.Theme, value));
        }
    }

    private void Replace(ColourScheme scheme, string name, MapTheme theme) => _settings.Change(s => s with
    {
        Schemes = [.. (s.Schemes ?? []).Select(saved => saved.Id == scheme.Id ? ColourSchemes.Save(scheme.Id, name, theme) : saved)],
    });

    private void OnSettingsChanged(AppSettings before)
    {
        var now = _settings.Current;
        if (now.TextSize != before.TextSize)
        {
            OnPropertyChanged(nameof(TextSize));
        }

        if (now.Scheme != before.Scheme || now.Schemes != before.Schemes)
        {
            bool sameList = now.Scheme == before.Scheme && now.Schemes?.Count == before.Schemes?.Count && ColourSchemes.Current(before).Name == Scheme.Name;
            if (!sameList)
            {
                OnPropertyChanged(nameof(Schemes));
                OnPropertyChanged(nameof(Scheme));
                OnPropertyChanged(nameof(IsOwnScheme));
                OnPropertyChanged(nameof(SchemeName));
                DeleteSchemeCommand.NotifyCanExecuteChanged();
                foreach (var colour in Colours)
                {
                    colour.Refresh();
                }
            }
        }
    }
}
