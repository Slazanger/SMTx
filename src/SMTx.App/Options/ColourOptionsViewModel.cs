using Avalonia.Media;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SkiaSharp;
using SMTx.App.Panels;
using SMTx.App.Resources;
using SMTx.App.Settings;
using SMTx.Map;

namespace SMTx.App.Options;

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

/// <summary>The colours of the maps.</summary>
public sealed partial class ColourOptionsViewModel : PanelViewModel
{
    private readonly SettingsService _settings;

    public ColourOptionsViewModel(string id, SettingsService settings)
        : base(id)
    {
        _settings = settings;
        Colours = [.. ThemeColours.All.Select(colour => new ColourChoice(colour, () => Scheme.Theme, ChangeColour))];
        settings.Changed += OnSettingsChanged;
        OnDispose(() => settings.Changed -= OnSettingsChanged);
    }

    public static PanelInfo Info(SettingsService settings) => new(
        "colours", () => Strings.ColoursSection, Icons.Colours, id => new ColourOptionsViewModel(id, settings));

    public IReadOnlyList<ColourScheme> Schemes => ColourSchemes.All(_settings.Current);

    public ColourScheme Scheme
    {
        get => ColourSchemes.Current(_settings.Current);
        set
        {
            // A list box sets null while its items change. That is not a choice.
            if (value is not null)
            {
                _settings.Change(s => s with { Scheme = value.Id });
            }
        }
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
