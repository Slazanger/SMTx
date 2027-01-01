using SMTx.App.Panels;
using SMTx.App.Resources;
using SMTx.App.Settings;
using SMTx.App.Updates;

namespace SMTx.App.Options;

/// <param name="Code">The saved value. Null to follow the operating system.</param>
public sealed record LanguageChoice(string? Code, string Name);

/// <summary>Language, window behaviour and updates. Each choice takes effect immediately and is saved automatically.</summary>
public sealed class GeneralOptionsViewModel : PanelViewModel
{
    public const string PanelId = "general";

    private readonly SettingsService _settings;

    public GeneralOptionsViewModel(string id, SettingsService settings, Platform platform, UpdateViewModel update)
        : base(id)
    {
        (_settings, Update) = (settings, update);
        HasWindow = !platform.IsCompanion;
        HasTray = platform.Tray is not null;
        MayNotStayOnTop = platform.Overlays?.Support.StaysOnTop == false;
        Languages = [new(null, Strings.LanguageSystem), .. AppLanguage.All.Select(language => new LanguageChoice(language.Code, platform.MapFonts is null || Equals(language.Culture, Strings.Culture) ? language.Name : language.LatinName ?? language.Name))]; // when the app brings its own fonts, only those for the current language are loaded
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

    /// <summary>Whether the app has a window that the player can place, and installs its own updates. Elsewhere the system does both.</summary>
    public bool HasWindow { get; }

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

    private DesktopSettings Desktop => _settings.Current.Desktop;

    // A list box sets null while its items change. That is not a choice by the player.
    private void Change(object? value, Func<AppSettings, AppSettings> change)
    {
        if (value is not null)
        {
            _settings.Change(change);
        }
    }
}
