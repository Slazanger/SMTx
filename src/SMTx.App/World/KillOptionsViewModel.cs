using SMTx.App.Alerts;
using SMTx.App.Live;
using SMTx.App.Panels;
using SMTx.App.Resources;
using SMTx.App.Settings;

namespace SMTx.App.World;

/// <summary>Which kills are read, listed and marked on the map.</summary>
public sealed class KillOptionsViewModel : PanelViewModel
{
    public const string PanelId = "kills";

    private readonly SettingsService _settings;

    public KillOptionsViewModel(string id, SettingsService settings)
        : base(id)
    {
        _settings = settings;
        settings.Changed += OnSettingsChanged;
        OnDispose(() => settings.Changed -= OnSettingsChanged);

        void OnSettingsChanged(AppSettings before)
        {
            if (before.World != settings.Current.World)
            {
                OnPropertyChanged(string.Empty);
            }
        }
    }

    public static PanelInfo Info(SettingsService settings) => new(
        PanelId, () => Strings.PanelKills, Icons.Kills, id => new KillOptionsViewModel(id, settings));

    public IReadOnlyList<Choice<KillScope>> Scopes { get; } = ScopesByName();

    public Choice<KillScope> Scope
    {
        get => Scopes.FirstOrDefault(choice => choice.Value == Settings.Scope) ?? Scopes[0];
        set
        {
            if (value is not null)
            {
                Change(Settings with { Scope = value.Value });
            }
        }
    }

    public bool IsOn
    {
        get => Settings.Kills;
        set => Change(Settings with { Kills = value });
    }

    public bool ShowPods
    {
        get => Settings.Pods;
        set => Change(Settings with { Pods = value });
    }

    public decimal? Minutes
    {
        get => Settings.KillMinutes;
        set
        {
            if (value is { } minutes)
            {
                Change(Settings with { KillMinutes = (int)Math.Clamp(minutes, WorldSettings.FewestMinutes, WorldSettings.MostMinutes) });
            }
        }
    }

    public static decimal FewestMinutes => WorldSettings.FewestMinutes;

    public static decimal MostMinutes => WorldSettings.MostMinutes;

    private WorldSettings Settings => _settings.Current.World ?? new();

    private void Change(WorldSettings settings)
    {
        if (settings != Settings)
        {
            _settings.Change(s => s with { World = settings });
        }
    }

    /// <summary>Every scope with its name in the player's language.</summary>
    internal static IReadOnlyList<Choice<KillScope>> ScopesByName() =>
    [
        new(KillScope.Region, Strings.KillsInRegion), new(KillScope.Everywhere, Strings.KillsEverywhere),
        new(KillScope.Jumps5, Strings.Format(Strings.WithinJumps, 5)), new(KillScope.Jumps10, Strings.Format(Strings.WithinJumps, 10)), new(KillScope.Jumps20, Strings.Format(Strings.WithinJumps, 20)),
    ];
}
