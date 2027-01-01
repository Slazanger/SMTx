using System.Collections.Immutable;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SMTx.App.Live;
using SMTx.App.Panels;
using SMTx.App.Resources;
using SMTx.App.Settings;
using SMTx.Core.Alerts;

namespace SMTx.App.Alerts;

/// <summary>A selectable value, with its name in the player's language.</summary>
public sealed record Choice<T>(T Value, string Name)
{
    public override string ToString() => Name;
}

/// <summary>One rule, as the player edits it. Every change applies immediately.</summary>
public sealed partial class RuleItem(AlertRule rule, AlertService alerts, Action<AlertRule> changed, Action<RuleItem> remove) : ObservableObject
{
    public AlertRule Rule { get; private set; } = rule;

    public IReadOnlyList<Choice<AlertTrigger>> Triggers { get; } = [.. new Choice<AlertTrigger>[]
    {
        new(AlertTrigger.Report, Strings.TriggerReport),
        new(AlertTrigger.Kill, Strings.TriggerKill),
        new(AlertTrigger.DecloakedByObservatory, Strings.TriggerObservatory),
        new(AlertTrigger.DecloakedByGate, Strings.TriggerGate),
        new(AlertTrigger.Decloaked, Strings.TriggerDecloaked),
        new(AlertTrigger.UnderAttack, Strings.TriggerUnderAttack),
    }.Where(choice => alerts.CanHappen(choice.Value))];

    public IReadOnlyList<Choice<AlertArea>> Areas { get; } =
        [new(AlertArea.Anywhere, Strings.AnyDistance), new(AlertArea.Jumps, Strings.AreaJumps), new(AlertArea.DangerZone, Strings.AreaDangerZone), new(AlertArea.Bookmarks, Strings.AreaBookmarks)];

    public IReadOnlyList<Choice<string>> SoundChoices { get; } = [.. Sounds.All.Select(sound => new Choice<string>(sound.Id, sound.Name()))];

    public Choice<AlertTrigger> Trigger
    {
        get => Triggers.First(choice => choice.Value == Rule.Trigger);
        set => ChangeIf(value, value is null ? Rule : Rule with { Trigger = value.Value });
    }

    public Choice<AlertArea> Area
    {
        get => Areas.First(choice => choice.Value == Rule.Area);
        set => ChangeIf(value, value is null ? Rule : Rule with { Area = value.Value });
    }

    public Choice<string> Sound
    {
        get => SoundChoices.FirstOrDefault(choice => choice.Value == Rule.Sound) ?? SoundChoices[0];
        set => ChangeIf(value, value is null ? Rule : Rule with { Sound = value.Value });
    }

    public bool IsOn
    {
        get => Rule.IsOn;
        set => Change(Rule with { IsOn = value });
    }

    public bool PlaysSound
    {
        get => Rule.Actions.HasFlag(AlertActions.Sound);
        set => Set(AlertActions.Sound, value);
    }

    public bool Notifies
    {
        get => Rule.Actions.HasFlag(AlertActions.Notification);
        set => Set(AlertActions.Notification, value);
    }

    public bool Flashes
    {
        get => Rule.Actions.HasFlag(AlertActions.Flash);
        set => Set(AlertActions.Flash, value);
    }

    public bool Speaks
    {
        get => Rule.Actions.HasFlag(AlertActions.Speech);
        set => Set(AlertActions.Speech, value);
    }

    public bool CanPlaySound => alerts.Possible.HasFlag(AlertActions.Sound);

    public bool CanNotify => alerts.Possible.HasFlag(AlertActions.Notification);

    public bool CanFlash => alerts.Possible.HasFlag(AlertActions.Flash);

    public bool CanSpeak => alerts.Possible.HasFlag(AlertActions.Speech);

    /// <summary>Speech falls back to the sound, so it needs a sound too.</summary>
    public bool NeedsSound => CanPlaySound && (PlaysSound || Speaks);

    /// <summary>Whether the trigger happens at a location, which can be near or far.</summary>
    public bool HasPlace => Rule.Trigger is AlertTrigger.Report or AlertTrigger.Kill;

    /// <summary>A kill has no text.</summary>
    public bool HasTexts => Rule.Trigger != AlertTrigger.Kill;

    public bool HasArea => HasPlace && Rule.Area != AlertArea.Anywhere;

    public bool HasJumps => HasPlace && Rule.Area == AlertArea.Jumps;

    public decimal? Jumps
    {
        get => Rule.Jumps;
        set => Change(value is { } jumps ? Rule with { Jumps = (int)Math.Clamp(jumps, 0, 50) } : Rule);
    }

    public bool AlsoUnknown
    {
        get => Rule.AlsoUnknown;
        set => Change(Rule with { AlsoUnknown = value });
    }

    public decimal? QuietSeconds
    {
        get => Rule.QuietSeconds;
        set => Change(value is { } seconds ? Rule with { QuietSeconds = (int)Math.Clamp(seconds, 0, 3600) } : Rule);
    }

    /// <summary>One text per line.</summary>
    public string Texts
    {
        get => TextLines.Join(Rule.Texts);
        set => Change(Rule with { Texts = TextLines.Split(value) });
    }

    /// <summary>One name per line.</summary>
    public string Characters
    {
        get => TextLines.Join(Rule.Characters);
        set => Change(Rule with { Characters = TextLines.Split(value) });
    }

    [RelayCommand]
    private void Try() => alerts.PlaySound(Rule.Sound);

    [RelayCommand]
    private void Remove() => remove(this);

    // A list box sets null while its items change. That is not a choice by the player.
    private void ChangeIf(object? value, AlertRule rule)
    {
        if (value is not null)
        {
            Change(rule);
        }
    }

    private void Set(AlertActions action, bool on) => Change(Rule with { Actions = on ? Rule.Actions | action : Rule.Actions & ~action });

    private void Change(AlertRule rule)
    {
        if (rule != Rule)
        {
            Rule = rule;
            changed(rule);
            OnPropertyChanged(string.Empty);
        }
    }
}

/// <summary>When and how the player is alerted.</summary>
public sealed partial class AlertsViewModel : PanelViewModel
{
    public const string PanelId = "alerts";

    private readonly AlertService _alerts;
    private readonly SettingsService _settings;

    // Rules from another device that cannot work on this one. They are kept but not shown, as a rule that looks active but never triggers would be worse than none.
    private ImmutableArray<AlertRule> _notHere = [];

    public AlertsViewModel(string id, AlertService alerts, SettingsService settings)
        : base(id)
    {
        (_alerts, _settings) = (alerts, settings);
        Rules = ReadRules();
        settings.Changed += OnSettingsChanged;
        OnDispose(() => settings.Changed -= OnSettingsChanged);

        void OnSettingsChanged(AppSettings before)
        {
            if (before.Characters != settings.Current.Characters)
            {
                OnPropertyChanged(nameof(OffFor));
            }
        }
    }

    public static PanelInfo Info(AlertService alerts, SettingsService settings) => new(
        PanelId, () => Strings.PanelAlerts, Icons.Alerts, id => new AlertsViewModel(id, alerts, settings));

    [ObservableProperty]
    public partial ImmutableArray<RuleItem> Rules { get; private set; }

    /// <summary>The characters with alerts turned off. Null if there are none.</summary>
    public string? OffFor => (_settings.Current.Characters ?? new Dictionary<string, CharacterSettings>()).Where(character => !character.Value.Alerts).Select(character => character.Key)
        .Order(StringComparer.Ordinal).ToArray() is { Length: > 0 } names ? Strings.Format(Strings.AlertsOffFor, string.Join(", ", names)) : null;

    /// <summary>As a percentage.</summary>
    public double Volume
    {
        get => Settings.Volume * 100;
        set
        {
            _settings.Change(s => s with { Alerts = Settings with { Volume = Math.Round(Math.Clamp(value, 0, 100)) / 100 } });
            OnPropertyChanged();
        }
    }

    public bool Muted
    {
        get => Settings.Muted;
        set => _settings.Change(s => s with { Alerts = Settings with { Muted = value } });
    }

    private AlertSettings Settings => _settings.Current.Alerts;

    [RelayCommand]
    private void AddRule()
    {
        Rules = Rules.Add(Make(new AlertRule(Guid.NewGuid().ToString("N"), _alerts.CanHappen(AlertTrigger.Report) ? AlertTrigger.Report : AlertTrigger.Kill)));
        Save();
    }

    [RelayCommand]
    private void ResetRules()
    {
        _settings.Change(s => s with { Alerts = Settings with { Rules = null } });
        Rules = ReadRules();
    }

    [RelayCommand]
    private void TrySound() => _alerts.PlaySound(Sounds.All[0].Id);

    private ImmutableArray<RuleItem> ReadRules()
    {
        var rules = Settings.ActiveRules.ToLookup(rule => _alerts.CanHappen(rule.Trigger));
        _notHere = [.. rules[false]];
        return [.. rules[true].Select(Make)];
    }

    private RuleItem Make(AlertRule rule) => new(rule, _alerts, _ => Save(), item =>
    {
        Rules = Rules.Remove(item);
        Save();
    });

    private void Save() => _settings.Change(s => s with { Alerts = Settings with { Rules = [.. Rules.Select(item => item.Rule), .. _notHere], Version = AlertSettings.CurrentVersion } });
}
