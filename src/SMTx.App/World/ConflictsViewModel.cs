using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SMTx.App.Alerts;
using SMTx.App.Live;
using SMTx.App.Maps;
using SMTx.App.Panels;
using SMTx.App.Resources;
using SMTx.App.Settings;
using SMTx.Core.Maps;
using SMTx.Map;

namespace SMTx.App.World;

/// <summary>Trouble caused by EVE itself: incursions, insurgencies, storms and faction warfare. A summary with conflicts nearby, and a tab for each kind.</summary>
public sealed partial class ConflictsViewModel : PanelViewModel
{
    public const string PanelId = "conflicts";

    private readonly WorldData _world;
    private readonly MapWorkspace _maps;
    private readonly Navigation _navigation;
    private readonly SettingsService _settings;
    private readonly IReadOnlyList<ConflictPart> _kinds;
    private readonly WorldParts _sources;

    // What the map showed before something from this panel was highlighted on it.
    private (string Map, MapLook Look)? _before;

    public ConflictsViewModel(string id, LiveData live, WorldData world, MapWorkspace maps, Navigation navigation, SettingsService settings, SystemActions actions)
        : base(id)
    {
        (_world, _maps, _navigation, _settings, Actions) = (world, maps, navigation, settings, actions);
        Incursions = new(world, maps, navigation);
        Insurgencies = new(world, maps, navigation);
        Storms = new(world, maps, navigation, settings);
        War = new(world, maps, navigation, settings);
        _kinds = [Incursions, Insurgencies, Storms, War];
        _sources = _kinds.Aggregate(WorldParts.None, (all, kind) => all | kind.Source);
        Nearby = new(_kinds, live, world, maps, settings);
        Tabs =
        [
            new(ConflictTab.Overview, Strings.TabOverview), new(ConflictTab.Incursions, Strings.TabIncursions), new(ConflictTab.Insurgencies, Strings.TabInsurgencies),
            new(ConflictTab.Storms, Strings.TabStorms), new(ConflictTab.War, Strings.ValueWar),
        ];
        world.Changed += Refresh;
        live.CharactersChanged += OnCharactersChanged;
        live.Ticked += OnTicked;
        navigation.SelectionChanged += OnSelectionChanged;
        maps.LookChosen += OnLookChanged;
        maps.LooksReplaced += OnLookChanged;
        OnDispose(() =>
        {
            world.Changed -= Refresh;
            live.CharactersChanged -= OnCharactersChanged;
            live.Ticked -= OnTicked;
            navigation.SelectionChanged -= OnSelectionChanged;
            maps.LookChosen -= OnLookChanged;
            maps.LooksReplaced -= OnLookChanged;
        });

        void OnCharactersChanged()
        {
            if (IsShown && Nearby.IsOutdated)
            {
                Nearby.Refresh();
            }
        }

        void OnTicked()
        {
            if (IsShown)
            {
                foreach (var kind in _kinds)
                {
                    kind.UpdateTime();
                }
            }
        }

        void OnSelectionChanged()
        {
            OnPropertyChanged(nameof(SelectedSystem));
            Storms.NotifySelectedChanged();
        }

        void OnLookChanged() => OnPropertyChanged(nameof(IsHighlighted));
    }

    public static PanelInfo Info(AppServices app, SystemActions actions) => new(
        PanelId, () => Strings.PanelConflicts, Icons.Conflicts, id => new ConflictsViewModel(id, app.Live, app.World, app.Maps, app.Navigation, app.Settings, actions));

    public ConflictIncursions Incursions { get; }

    public ConflictInsurgencies Insurgencies { get; }

    public ConflictStorms Storms { get; }

    public ConflictWar War { get; }

    public ConflictsNearby Nearby { get; }

    /// <summary>The actions available for the selected system.</summary>
    public SystemActions Actions { get; }

    /// <summary>The system that is selected in every panel. Clicking a conflict selects its system.</summary>
    public SystemId? SelectedSystem
    {
        get => _navigation.Selected;
        set => _navigation.Select(value);
    }

    public IReadOnlyList<Choice<ConflictTab>> Tabs { get; }

    /// <summary>The same as <see cref="Tab"/>, for the drop-down that narrow panels have instead of tabs.</summary>
    public Choice<ConflictTab> TabChoice
    {
        get => Tabs.FirstOrDefault(choice => choice.Value == Tab) ?? Tabs[0];
        set => Tab = value?.Value ?? Tab;
    }

    /// <summary>The visible tab. All tabs are always kept up to date, so switching requests nothing.</summary>
    public ConflictTab Tab
    {
        get => Saved.Tab;
        set
        {
            if (value != Tab)
            {
                Save(Saved with { Tab = value });
                foreach (string name in new[] { nameof(Tab), nameof(TabChoice), nameof(IsOverview), nameof(IsIncursions), nameof(IsInsurgencies), nameof(IsStorms), nameof(IsWar), nameof(IsHighlighted) })
                {
                    OnPropertyChanged(name);
                }
            }
        }
    }

    // For the five tab buttons. A button that is released changes nothing: the one that is pressed does.
    public bool IsOverview
    {
        get => Tab == ConflictTab.Overview;
        set => Tab = value ? ConflictTab.Overview : Tab;
    }

    public bool IsIncursions
    {
        get => Tab == ConflictTab.Incursions;
        set => Tab = value ? ConflictTab.Incursions : Tab;
    }

    public bool IsInsurgencies
    {
        get => Tab == ConflictTab.Insurgencies;
        set => Tab = value ? ConflictTab.Insurgencies : Tab;
    }

    public bool IsStorms
    {
        get => Tab == ConflictTab.Storms;
        set => Tab = value ? ConflictTab.Storms : Tab;
    }

    public bool IsWar
    {
        get => Tab == ConflictTab.War;
        set => Tab = value ? ConflictTab.War : Tab;
    }

    /// <summary>One summary for each kind of conflict.</summary>
    [ObservableProperty]
    public partial IReadOnlyList<ConflictSummary> Summaries { get; private set; } = [];

    /// <summary>The active map shows the conflicts of the current tab. Turning this off brings back what the map showed before.</summary>
    public bool IsHighlighted
    {
        get => Kind is { } kind && kind.Highlight(Look) == Look;
        set
        {
            if (value == IsHighlighted || Kind is not { } kind)
            {
                return;
            }

            string map = _maps.Active;
            if (value)
            {
                _before = (map, Look);
                _maps.HighlightLook(map, kind.Highlight(Look));
                return;
            }

            // The player may have highlighted another tab too.
            var before = _before is { } known && known.Map == map && kind.Highlight(known.Look) != known.Look ? known.Look : new MapLook();
            _before = null;
            _maps.HighlightLook(map, kind.EndHighlight(Look, before));
        }
    }

    /// <summary>The kind of conflict on the current tab. Null for the overview.</summary>
    private ConflictPart? Kind => _kinds.FirstOrDefault(kind => kind.Tab == Tab);

    private MapLook Look => _maps.LookOf(_maps.Active);

    private ConflictSettings Saved => _settings.Current.Conflicts;

    protected override void OnShown()
    {
        Refresh(_sources);
        OnPropertyChanged(nameof(IsHighlighted));
        OnPropertyChanged(nameof(SelectedSystem));
        Storms.NotifySelectedChanged();
    }

    protected override IDisposable? Lease() => _world.Use(_sources);

    [RelayCommand]
    private void Open(ConflictTab tab) => Tab = tab;

    private void Save(ConflictSettings settings) => _settings.Change(s => s with { Conflicts = settings });

    /// <summary>Only rebuilds the parts that have changed.</summary>
    private void Refresh(WorldParts parts)
    {
        if (!IsShown)
        {
            return;
        }

        if (parts.HasFlag(WorldParts.Names))
        {
            foreach (var kind in _kinds)
            {
                kind.OnNamesChanged();
            }
        }

        if ((parts & _sources) == 0)
        {
            return;
        }

        foreach (var kind in _kinds.Where(kind => parts.HasFlag(kind.Source)))
        {
            kind.Refresh();
        }

        Summaries = Lists.Keep(Summaries, [.. _kinds.Select(kind => kind.Summarise())]);
        Nearby.Refresh();
    }
}
