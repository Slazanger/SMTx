using System.Collections.Immutable;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SMTx.App.Alerts;
using SMTx.App.Events;
using SMTx.App.Intel;
using SMTx.App.Live;
using SMTx.App.Maps;
using SMTx.App.Panels;
using SMTx.App.Resources;
using SMTx.App.Settings;
using SMTx.Core.Intel;
using SMTx.Core.Kills;
using SMTx.Core.Maps;

namespace SMTx.App.World;

/// <summary>Which kills the panels list. Saved, so never rename one.</summary>
public enum KillScope
{
    /// <summary>In the region that the map shows, or everywhere while it shows several.</summary>
    Region,
    Everywhere,
    Jumps5,
    Jumps10,
    Jumps20,
}

/// <summary>What the panels about kills share: the place that the player chose, and when to look again.</summary>
public abstract partial class KillPanelViewModel : PanelViewModel
{
    private readonly LiveData _live;
    private readonly Situation _situation;
    private readonly Navigation _navigation;
    private readonly SettingsService _settings;
    private RegionId? _region;

    protected KillPanelViewModel(string id, LiveData live, WorldData world, Situation situation, MapWorkspace maps, Navigation navigation, SettingsService settings)
        : base(id)
    {
        (_live, World, _situation, Maps, _navigation, _settings) = (live, world, situation, maps, navigation, settings);
        situation.KillsChanged += Refresh;
        world.Changed += OnWorldChanged;
        live.CharactersChanged += Refresh;
        live.Ticked += OnTicked;
        settings.Changed += OnChanged;
        OnDispose(() =>
        {
            situation.KillsChanged -= Refresh;
            world.Changed -= OnWorldChanged;
            live.CharactersChanged -= Refresh;
            live.Ticked -= OnTicked;
            settings.Changed -= OnChanged;
        });

        void OnWorldChanged(WorldParts parts)
        {
            if (parts.HasFlag(WorldParts.Names))
            {
                Refresh();
            }
        }

        void OnChanged(AppSettings before)
        {
            if (before.World != settings.Current.World)
            {
                OnPropertyChanged(nameof(Scope));
                OnSettingsChanged();
                Refresh();
            }
        }

        void OnTicked()
        {
            if (Settings.Scope == KillScope.Region && RegionInView != _region)
            {
                Refresh();
            }
        }
    }

    /// <summary>Why there is nothing to see. Null if there is something.</summary>
    [ObservableProperty]
    public partial string? Empty { get; protected set; }

    public IReadOnlyList<Choice<KillScope>> Scopes { get; } = KillOptionsViewModel.ScopesByName();

    /// <summary>What the list is about. It is the same choice in the options and in every panel about kills.</summary>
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

    protected WorldData World { get; }

    protected MapWorkspace Maps { get; }

    protected EventCache Made { get; } = new();

    protected WorldSettings Settings => _settings.Current.World ?? new();

    private RegionId? RegionInView => Maps.Map(Maps.Active).RegionInView;

    protected override void OnShown() => Refresh();

    protected virtual void OnSettingsChanged()
    {
    }

    /// <summary>Makes the rows. Only called while somebody sees the panel.</summary>
    protected abstract void Fill(KillPicture picture);

    [RelayCommand]
    private void OpenOptions() => _navigation.ShowOptions(KillOptionsViewModel.PanelId);

    protected void Change(WorldSettings changed)
    {
        if (changed != Settings)
        {
            _settings.Change(s => s with { World = changed });
        }
    }

    protected void Refresh()
    {
        // Names cost requests, so nothing is looked up for a panel that nobody sees.
        if (IsShown)
        {
            _region = RegionInView;
            Made.Start();
            Fill(_situation.Kills);
        }
    }

    /// <summary>Null if there are kills.</summary>
    protected string? WhyNoKills(KillPicture picture) =>
        !World.HasInternet ? Strings.LensNoInternet
        : !Settings.Kills ? Strings.KillsOff
        : picture.Kills.IsEmpty ? Strings.KillsNothingYet
        : null;

    protected bool IsInScope(SystemId system) => Settings.Scope switch
    {
        KillScope.Region => _region is not { } region || Maps.Data.Find(system)?.Region == region,
        KillScope.Jumps5 => IsWithin(system, 5),
        KillScope.Jumps10 => IsWithin(system, 10),
        KillScope.Jumps20 => IsWithin(system, 20),
        _ => true,
    };

    private bool IsWithin(SystemId system, int jumps) => _live.NearestTo(system) is { } near && near.Jumps <= jumps;

    protected EventItem Item(
        long id, DateTimeOffset time, SystemId system, (string Name, int Jumps)? near, EventKind kind, string sender, string channel,
        ImmutableArray<ImmutableArray<IntelWord>> lines, ImmutableArray<ImmutableArray<IntelWord>> brief, string? worth = null, IAsyncRelayCommand? open = null) => new(
        id, time, time.ToLocalTime().ToString("t", Strings.Culture), channel, sender, Maps.Name(system), system,
        near is { } nearest ? Strings.Format(Strings.JumpsFrom, nearest.Jumps, nearest.Name) : null, near is { } jumps ? Strings.Format(Strings.JumpsShort, jumps.Jumps) : null,
        kind, EventLook.NameOf(kind), IsOld: false, lines, brief, worth, new RelayCommand(() => _navigation.ShowSystem(system)), open);

    protected (string Name, int Jumps)? Near(SystemId system) => _live.NearestTo(system) is { } near ? (near.Character.Name, near.Jumps) : null;

    protected static IntelWord Plain(string text) => new(text, IntelPartKind.Text, false);
}
