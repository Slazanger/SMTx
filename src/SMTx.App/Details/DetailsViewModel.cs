using CommunityToolkit.Mvvm.Input;
using SkiaSharp;
using SMTx.App.Characters;
using SMTx.App.Live;
using SMTx.App.Maps;
using SMTx.App.Panels;
using SMTx.App.Resources;
using SMTx.App.Scans;
using SMTx.App.Settings;
using SMTx.App.Travel;
using SMTx.App.World;
using SMTx.Core.Maps;
using SMTx.Core.Universe;
using SMTx.Map;

namespace SMTx.App.Details;

/// <summary>Everything about the selected system: a summary, and a tab each for getting there, for what happened there and for all that is known.</summary>
public sealed partial class DetailsViewModel : PanelViewModel
{
    public const string PanelId = "details";

    private readonly MapWorkspace _maps;
    private readonly WorldData _world;
    private readonly Navigation _navigation;
    private readonly SettingsService _settings;

    public DetailsViewModel(string id, MapWorkspace maps, LiveData live, WorldData world, Situation situation, TravelService travel, ScanService scans, Navigation navigation, SettingsService settings, SystemActions actions, CharacterSwitchViewModel characters)
        : base(id)
    {
        (_maps, _world, _navigation, _settings, Actions, Characters) = (maps, world, navigation, settings, actions, characters);
        Facts = new(maps, world, situation, navigation, settings);
        Hour = new(maps, world, navigation);
        News = new(maps, live, world, situation, travel, scans, navigation);
        Reports = new(maps, live, navigation);
        Route = new(maps, live, travel, navigation);
        Bookmark = new(maps, navigation, settings);

        world.Changed += OnWorldChanged;
        travel.Routes.Changed += OnRoutesChanged;
        travel.Game.Changed += RefreshRoute;
        live.CharactersChanged += RefreshRoute;
        scans.Changed += RefreshNews;
        situation.KillsChanged += RefreshNews;
        situation.StandingsChanged += RefreshNews;
        situation.ClonesChanged += RefreshNews;
        navigation.SelectionChanged += RefreshAll;
        settings.Changed += OnSettingsChanged;
        live.IntelChanged += OnIntelChanged;
        OnDispose(() =>
        {
            world.Changed -= OnWorldChanged;
            travel.Routes.Changed -= OnRoutesChanged;
            travel.Game.Changed -= RefreshRoute;
            live.CharactersChanged -= RefreshRoute;
            scans.Changed -= RefreshNews;
            situation.KillsChanged -= RefreshNews;
            situation.StandingsChanged -= RefreshNews;
            situation.ClonesChanged -= RefreshNews;
            navigation.SelectionChanged -= RefreshAll;
            settings.Changed -= OnSettingsChanged;
            live.IntelChanged -= OnIntelChanged;
        });

        void OnWorldChanged(WorldParts parts) => RefreshNews();

        void RefreshNews()
        {
            Facts.Refresh(IsShown);
            Hour.Refresh(IsShown);
            News.Refresh(IsShown);
        }

        void RefreshRoute() => Route.Refresh(IsShown);

        void OnRoutesChanged()
        {
            RefreshNews();
            RefreshRoute();
        }

        void OnIntelChanged() => Reports.Refresh(IsShown);

        void OnSettingsChanged(AppSettings before)
        {
            if (before.MapOptions != settings.Current.MapOptions)
            {
                Tell(nameof(SecurityColour), nameof(SecurityTextColour));
                Facts.Refresh();
            }

            if (before.Bookmarks != settings.Current.Bookmarks)
            {
                Bookmark.Refresh();
            }
        }
    }

    public static PanelInfo Info(MapWorkspace maps, LiveData live, WorldData world, Situation situation, TravelService travel, ScanService scans, Navigation navigation, SettingsService settings, SystemActions actions, CharacterSwitchViewModel characters) => new(
        PanelId, () => Strings.PanelDetails, Icons.Details, id => new DetailsViewModel(id, maps, live, world, situation, travel, scans, navigation, settings, actions, characters));

    public SystemActions Actions { get; }

    public SystemFacts Facts { get; }

    public SystemHour Hour { get; }

    public SystemNews News { get; }

    public SystemReports Reports { get; }

    public SystemRoute Route { get; }

    public SystemBookmark Bookmark { get; }

    public bool HasSystem => System is not null;

    public string Name => System is { } system ? Text(system.Name) : "";

    /// <summary>The English name as well when the app shows another language, because chat and other tools use it.</summary>
    public string? OtherName => System is { } system && Name != system.Name.English ? system.Name.English : null;

    /// <summary>Who gets the commands for routes: the active character of the whole app.</summary>
    public CharacterSwitchViewModel Characters { get; }

    /// <summary>The part on show. All parts read the same data, so another one asks for nothing.</summary>
    public DetailsTab Tab
    {
        get => Saved.Tab;
        set
        {
            if (value != Tab)
            {
                Save(saved => saved with { Tab = value });
                Tell(nameof(Tab), nameof(IsOverview), nameof(IsNavigation), nameof(IsActivity), nameof(IsDetails));
            }
        }
    }

    // For the four buttons. One that goes up says nothing: the one that goes down does.
    public bool IsOverview
    {
        get => Tab == DetailsTab.Overview;
        set => Tab = value ? DetailsTab.Overview : Tab;
    }

    public bool IsNavigation
    {
        get => Tab == DetailsTab.Navigation;
        set => Tab = value ? DetailsTab.Navigation : Tab;
    }

    public bool IsActivity
    {
        get => Tab == DetailsTab.Activity;
        set => Tab = value ? DetailsTab.Activity : Tab;
    }

    public bool IsDetails
    {
        get => Tab == DetailsTab.Details;
        set => Tab = value ? DetailsTab.Details : Tab;
    }

    public bool ShowsAdvanced
    {
        get => Saved.ShowsAdvanced;
        set
        {
            if (value != ShowsAdvanced)
            {
                Save(saved => saved with { ShowsAdvanced = value });
                OnPropertyChanged();
            }
        }
    }

    public bool ShowsSeveral
    {
        get => Saved.ShowsSeveral;
        set
        {
            if (value != ShowsSeveral)
            {
                Save(saved => saved with { ShowsSeveral = value });
                OnPropertyChanged();
            }
        }
    }

    public string Security => System?.Security.ToShortText() ?? "";

    public string SecurityName => System is { } system ? WorldText.Of(system.Security.Class) : "";

    public SKColor SecurityColour => System is { } system ? MapTheme.Of(system.Security, _settings.Current.MapOptions) : default;

    public SKColor SecurityTextColour => MapTheme.TextOn(SecurityColour);

    public string Constellation => System is { } system ? Text(_maps.Data[system.Constellation].Name) : "";

    public string Region => System is { } system ? Text(_maps.Data[system.Region].Name) : "";

    public string OpenRouteText => Strings.Format(Strings.OpenPanelNamed, Strings.PanelRoute);

    public string OpenIntelText => Strings.Format(Strings.OpenPanelNamed, Strings.PanelIntel);

    public string OpenKillsText => Strings.Format(Strings.OpenPanelNamed, Strings.PanelKills);

    private SolarSystem? System => _navigation.Selected is { } id ? _maps.Data.Find(id) : null;

    private DetailsSettings Saved => _settings.Current.Details;

    [RelayCommand]
    private void OpenRoute() => _navigation.ShowPanel(RouteViewModel.PanelId);

    [RelayCommand]
    private void OpenIntel() => _navigation.ShowPanel("intel");

    [RelayCommand]
    private void OpenKills() => _navigation.ShowPanel("kills");

    [RelayCommand]
    private Task Copy(string text) => Actions.CopyAsync(text);

    private void Tell(params ReadOnlySpan<string> names)
    {
        foreach (string name in names)
        {
            OnPropertyChanged(name);
        }
    }

    private void Save(Func<DetailsSettings, DetailsSettings> change) => _settings.Change(s => s with { Details = change(s.Details) });

    protected override IDisposable? Lease() =>
        _world.Use(WorldParts.Activity | WorldParts.Sovereignty | WorldParts.Campaigns | WorldParts.War | WorldParts.Incursions | WorldParts.Insurgencies | WorldParts.Storms | WorldParts.Standings);

    protected override void OnShown() => RefreshAll();

    private void RefreshAll()
    {
        OnPropertyChanged(string.Empty);
        foreach (DetailsPart part in (DetailsPart[])[Facts, Hour, News, Reports, Route, Bookmark])
        {
            part.Refresh();
        }
    }

    private string Text(LocalizedName name) => name.In(_maps.Language);
}
