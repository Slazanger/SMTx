using System.Globalization;
using SMTx.App.Panels;
using SMTx.App.Resources;
using SMTx.App.Settings;
using SMTx.App.Updates;

namespace SMTx.App.Options;

/// <param name="Code">What is saved. Null follows the operating system.</param>
public sealed record LanguageChoice(string? Code, string Name);

public sealed record TextSizeChoice(float Size)
{
    public string Name => Size.ToString("P0", CultureInfo.CurrentCulture);
}

/// <summary>Language, text size, the window and new versions. Each choice works at once and is saved by itself.</summary>
public sealed class GeneralOptionsViewModel : PanelViewModel
{
    public const string PanelId = "general";

    private readonly SettingsService _settings;

    public GeneralOptionsViewModel(string id, SettingsService settings, Platform platform, UpdateViewModel update)
        : base(id)
    {
        (_settings, Update) = (settings, update);
        HasTray = platform.Tray is not null;
        MayNotStayOnTop = platform.Overlays?.Support.StaysOnTop == false;
        Languages = [new(null, Strings.LanguageSystem), .. AppLanguage.All.Select(language => new LanguageChoice(language.Code, language.Name))];
        settings.Changed += OnSettingsChanged;
        OnDispose(() => settings.Changed -= OnSettingsChanged);
    }

    public static PanelInfo Info(SettingsService settings, Platform platform, UpdateViewModel update) => new(
        PanelId, () => Strings.OptionsGeneral, Icons.Preferences, id => new GeneralOptionsViewModel(id, settings, platform, update));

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

    // A list box sets null while its items change. That is not a choice.
    private void Change(object? value, Func<AppSettings, AppSettings> change)
    {
        if (value is not null)
        {
            _settings.Change(change);
        }
    }

    private void OnSettingsChanged(AppSettings before)
    {
        if (_settings.Current.TextSize != before.TextSize)
        {
            OnPropertyChanged(nameof(TextSize));
        }
    }
}
