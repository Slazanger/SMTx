using SMTx.App.Live;
using SMTx.App.Panels;
using SMTx.App.Resources;
using SMTx.App.Settings;

namespace SMTx.App.Characters;

/// <summary>How the active character is chosen. Settings for a single character are in the characters window.</summary>
public sealed class CharacterOptionsViewModel : PanelViewModel
{
    public const string PanelId = "characters";

    private readonly SettingsService _settings;

    public CharacterOptionsViewModel(string id, CharacterSwitchViewModel characters, SettingsService settings, Platform platform)
        : base(id)
    {
        (Switch, _settings) = (characters, settings);
        CanFollowWindow = platform.EveWindows is not null;
        settings.Changed += OnSettingsChanged;
        OnDispose(() => settings.Changed -= OnSettingsChanged);

        void OnSettingsChanged(AppSettings before)
        {
            if (before.Live != settings.Current.Live)
            {
                OnPropertyChanged(nameof(FollowWindow));
            }
        }
    }

    public static PanelInfo Info(CharacterSwitchViewModel characters, SettingsService settings, Platform platform) => new(
        PanelId, () => Strings.PanelCharacters, Icons.Characters, id => new CharacterOptionsViewModel(id, characters, settings, platform));

    /// <summary>The active character, and whether they are pinned.</summary>
    public CharacterSwitchViewModel Switch { get; }

    /// <summary>Whether the app can tell which EVE window is in use. Not possible on every system.</summary>
    public bool CanFollowWindow { get; }

    /// <summary>Makes the character whose EVE window is in use the active one.</summary>
    public bool FollowWindow
    {
        get => _settings.Current.Live.FollowWindow;
        set => _settings.Change(s => s with { Live = s.Live with { FollowWindow = value } });
    }
}
