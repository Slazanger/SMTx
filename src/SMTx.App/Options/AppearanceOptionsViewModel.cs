using System.Globalization;
using Avalonia.Media;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SkiaSharp;
using SMTx.App.Maps;
using SMTx.App.Panels;
using SMTx.App.Resources;
using SMTx.App.Settings;
using SMTx.Map;

namespace SMTx.App.Options;

/// <summary>One colour in the chosen colour scheme.</summary>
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

public sealed record TextSizeChoice(float Size)
{
    public string Name => Size.ToString("P0", CultureInfo.CurrentCulture);
}

/// <summary>A theme shown as a selectable tile with its most important colours.</summary>
public sealed partial class ThemeChoice(AppTheme theme, Action<AppTheme> pick) : ObservableObject
{
    public AppTheme Theme { get; } = theme;

    public string Name { get; } = theme.Name();

    public IReadOnlyList<SKColor> Colours { get; } = [theme.Background, theme.Panel, theme.Elevated, theme.Selected, theme.Accent, theme.Text];

    [ObservableProperty]
    public partial bool IsChosen { get; set; }

    [RelayCommand]
    private void Pick() => pick(Theme);
}

public sealed record DensityChoice(InterfaceDensity Value, string Name, string Hint);

/// <summary>The appearance of the app and its maps. Each choice takes effect immediately and is saved automatically.</summary>
public sealed partial class AppearanceOptionsViewModel : PanelViewModel
{
    public const string PanelId = "colours";

    private readonly SettingsService _settings;
    private readonly MapWorkspace _maps;
    private bool _showingSchemes;

    public AppearanceOptionsViewModel(string id, SettingsService settings, MapWorkspace maps)
        : base(id)
    {
        (_settings, _maps) = (settings, maps);
        Themes = [.. AppThemes.All.Select(theme => new ThemeChoice(theme, picked => Change(look => look with { Theme = picked.Id })))];
        Sample = maps.Sample();
        ShowTheme();
        Colours = [.. ThemeColours.All.Select(colour => new ColourChoice(colour, () => Scheme.Theme, ChangeColour))];
        settings.Changed += OnSettingsChanged;
        maps.ThemeChanged += OnMapThemeChanged;
        OnDispose(() =>
        {
            settings.Changed -= OnSettingsChanged;
            maps.ThemeChanged -= OnMapThemeChanged;
        });
    }

    public static PanelInfo Info(SettingsService settings, MapWorkspace maps) => new(
        PanelId, () => Strings.AppearanceSection, Icons.Colours, id => new AppearanceOptionsViewModel(id, settings, maps));

    public IReadOnlyList<ThemeChoice> Themes { get; }

    /// <summary>A small map that previews the current map colours.</summary>
    public MapNavigator Sample { get; }

    public MapTheme MapColours => _maps.Theme;

    public IReadOnlyList<TextSizeChoice> TextSizes { get; } = [.. TextSizeSteps.All.Select(size => new TextSizeChoice(size))];

    public TextSizeChoice TextSize
    {
        get => TextSizes.MinBy(choice => Math.Abs(choice.Size - _settings.Current.TextSize))!;
        set
        {
            // A list box sets null while its items change. That is not a choice by the player.
            if (value is not null)
            {
                _settings.Change(s => s with { TextSize = value.Size });
            }
        }
    }

    public IReadOnlyList<DensityChoice> Densities { get; } =
    [
        new(InterfaceDensity.Compact, Strings.DensityCompact, Strings.DensityCompactHint),
        new(InterfaceDensity.Comfortable, Strings.DensityComfortable, Strings.DensityComfortableHint),
        new(InterfaceDensity.Touch, Strings.DensityTouch, Strings.DensityTouchHint),
    ];

    public DensityChoice Density
    {
        get => Densities.First(choice => choice.Value == Look.Density);
        set
        {
            if (value is not null)
            {
                Change(look => look with { Density = value.Value });
            }
        }
    }

    public static double LeastNodes => Math.Round(AppearanceSettings.LeastNodes * 100);

    public static double LeastConnections => Math.Round(AppearanceSettings.LeastConnections * 100);

    /// <summary>As a percentage.</summary>
    public double Nodes
    {
        get => Math.Round(Look.Nodes * 100);
        set => Change(look => look with { Nodes = (float)Math.Round(value) / 100 });
    }

    public string NodesText => Strings.Format(Strings.NodeBrightness, Look.Nodes.ToString("P0", CultureInfo.CurrentCulture));

    /// <summary>As a percentage.</summary>
    public double Connections
    {
        get => Math.Round(Look.Connections * 100);
        set => Change(look => look with { Connections = (float)Math.Round(value) / 100 });
    }

    public string ConnectionsText => Strings.Format(Strings.ConnectionBrightness, Look.Connections.ToString("P0", CultureInfo.CurrentCulture));

    public bool Still
    {
        get => Look.Still;
        set => Change(look => look with { Still = value });
    }

    public bool StrongFocus
    {
        get => Look.StrongFocus;
        set => Change(look => look with { StrongFocus = value });
    }

    public bool ColoursAlliances
    {
        get => Look.ColoursAlliances;
        set => Change(look => look with { ColoursAlliances = value });
    }

    public IReadOnlyList<ColourScheme> Schemes => ColourSchemes.All(_settings.Current);

    public ColourScheme Scheme
    {
        get => ColourSchemes.Current(_settings.Current);
        set
        {
            // While its items change, a list box sets null or the previous choice. That is not a choice by the player.
            if (value is not null && !_showingSchemes)
            {
                _settings.Change(s => s with { Scheme = value.Id });
            }
        }
    }

    /// <summary>Whether the colours can be edited. The built-in schemes cannot be changed, so there is always a way back.</summary>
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

    private AppearanceSettings Look => _settings.Current.Look;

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

    private void Change(Func<AppearanceSettings, AppearanceSettings> change)
    {
        if (change(Look) != Look)
        {
            _settings.Change(s => s with { Appearance = change(s.Look) });
        }
    }

    private void ShowTheme()
    {
        var current = AppThemes.Current(_settings.Current);
        foreach (var choice in Themes)
        {
            choice.IsChosen = choice.Theme == current;
        }
    }

    private void OnMapThemeChanged() => OnPropertyChanged(nameof(MapColours));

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

        if (now.Look != before.Look)
        {
            ShowTheme();
            foreach (string name in new[] { nameof(Density), nameof(Nodes), nameof(NodesText), nameof(Connections), nameof(ConnectionsText), nameof(Still), nameof(StrongFocus), nameof(ColoursAlliances) })
            {
                OnPropertyChanged(name);
            }
        }

        if (now.Scheme != before.Scheme || now.Schemes != before.Schemes)
        {
            bool sameList = now.Scheme == before.Scheme && now.Schemes?.Count == before.Schemes?.Count && ColourSchemes.Current(before).Name == Scheme.Name;
            if (!sameList)
            {
                _showingSchemes = true;
                try
                {
                    OnPropertyChanged(nameof(Schemes));
                    OnPropertyChanged(nameof(Scheme));
                }
                finally
                {
                    _showingSchemes = false;
                }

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
