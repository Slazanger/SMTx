using SMTx.App.Settings;
using SMTx.App.World;
using SMTx.Core.Maps;
using SMTx.Map;

namespace SMTx.App.Maps;

/// <summary>What all map panels share: the scene, how it is laid out for the chosen text size, language and options, and the colours.</summary>
public sealed class MapWorkspace
{
    public const string PanelId = "map";

    private readonly Dictionary<string, MapNavigator> _maps = [];
    private readonly Dictionary<string, MapLook> _looks = [];
    private readonly Navigation _navigation;
    private readonly SettingsService _settings;
    private MapGeometrySet _geometries;
    private string _active = PanelId;
    private (NameLanguage Language, float TextSize, MapOptions Options) _wanted;
    private Task _making = Task.CompletedTask;

    public MapWorkspace(MapGeometrySet geometries, SettingsService settings, Navigation navigation)
    {
        (_geometries, _settings, _navigation) = (geometries, settings, navigation);
        _wanted = (geometries.Text.Language, geometries.Text.Size, geometries.Options);
        Theme = ColourSchemes.Current(settings.Current).Theme;
        Search = new MapSearch(Data);
        navigation.SelectionChanged += () =>
        {
            foreach (var map in _maps.Values)
            {
                map.Select(navigation.Selected);
            }
        };
        navigation.SystemRequested += system => InActiveMap(map => map.ShowSystem(system));
        navigation.ConstellationRequested += constellation => InActiveMap(map => map.ShowConstellation(constellation));
        navigation.RegionRequested += region => InActiveMap(map => map.ShowRegion(region));
        navigation.UniverseRequested += system => InActiveMap(map => map.ShowFromAfar(system));
    }

    public event Action? ThemeChanged;

    /// <summary>Maps are laid out for another language, text size or set of options now.</summary>
    public event Action? Replaced;

    public MapScene Scene => _geometries.Scene;

    public MapData Data => Scene.Data;

    public MapSearch Search { get; }

    public NameLanguage Language => _geometries.Text.Language;

    /// <summary>The text size and options that the maps are laid out for now.</summary>
    internal (float TextSize, MapOptions Options) Look => (_geometries.Text.Size, _geometries.Options);

    public MapTheme Theme { get; private set; }

    public MapOptions Options => _settings.Current.MapOptions;

    private LiveMarks _live = LiveMarks.None;
    private TravelMarks _travel = TravelMarks.None;
    private SystemId? _followed;

    /// <summary>The first layout of everything. Takes a moment, so call it off the UI thread.</summary>
    public static MapGeometrySet Prepare(MapData data, AppSettings settings, NameLanguage language) =>
        new(new MapScene(data), new MapText(language, settings.TextSize), settings.MapOptions);

    /// <summary>The view of one map panel. It outlives the panel, so a map that is opened again looks where it did before.</summary>
    public MapNavigator Map(string id)
    {
        if (!_maps.TryGetValue(id, out var map))
        {
            var saved = _settings.Current.Map(id);
            map = new MapNavigator(_geometries, saved.Layout, saved.Scale > 0 ? new MapCamera(new(saved.X, saved.Y), saved.Scale) : null);
            map.Select(_navigation.Selected);
            map.Live = _live;
            map.Travel = _travel;
            map.IsFollowing = saved.Follow;
            Follow(map);
            map.FollowingChanged += () => Follow(map);
            map.SelectionChanged += () => _navigation.Select(map.Selected);
            _maps.Add(id, map);
        }

        return map;
    }

    /// <summary>Shows new reports and characters on every map.</summary>
    public void Show(LiveMarks live)
    {
        _live = live;
        foreach (var map in _maps.Values)
        {
            map.Live = live;
        }
    }

    /// <summary>Shows a route and everything else about travelling on every map.</summary>
    public void Show(TravelMarks travel)
    {
        _travel = travel;
        foreach (var map in _maps.Values)
        {
            map.Travel = travel;
        }
    }

    /// <summary>Where the active character is now. Maps that follow go there.</summary>
    public void Follow(SystemId? system)
    {
        if (system != _followed)
        {
            _followed = system;
            foreach (var map in _maps.Values)
            {
                Follow(map);
            }
        }
    }

    /// <summary>The map that "show this system" moves: the last one that was used.</summary>
    public void Activate(string id) => _active = id;

    public string Active => _active;

    /// <summary>The alliance or faction whose systems alone the maps colour by owner. Null for all. Not saved.</summary>
    public long? PickedOwner { get; private set; }

    public event Action? OwnerPicked;

    public void PickOwner(long? owner)
    {
        PickedOwner = owner;
        OwnerPicked?.Invoke();
    }

    public void SaveViews() => _settings.Change(settings => _maps.Aggregate(settings, (current, map) =>
        current.WithMap(map.Key, new SavedMap(map.Value.LayoutKind, map.Value.Camera.Centre.X, map.Value.Camera.Centre.Y, map.Value.IsPlaced ? map.Value.Camera.Scale : 0, map.Value.IsFollowing,
            LookOf(map.Key).Lens, LookOf(map.Key).Ground))));

    /// <summary>What the player chose to see on a map.</summary>
    public MapLook LookOf(string id) => _looks.TryGetValue(id, out var look) ? look : _settings.Current.Map(id) is var saved ? new MapLook(saved.Lens, saved.Ground) : default;

    public void SetLook(string id, MapLook look) => _looks[id] = look;

    /// <summary>Takes over changed settings. Maps keep showing the old layout until the new one is ready.</summary>
    public async Task ApplyAsync(NameLanguage language)
    {
        var theme = ColourSchemes.Current(_settings.Current).Theme;
        if (theme != Theme)
        {
            Theme = theme;
            ThemeChanged?.Invoke();
        }

        var wanted = (language, _settings.Current.TextSize, _settings.Current.MapOptions);
        if (wanted != _wanted)
        {
            _wanted = wanted;
            _making = MakeAsync();
        }

        // Something newer may be asked for meanwhile. Whoever waits here wants the maps to be up to date.
        Task making;
        do
        {
            making = _making;
            await making;
        }
        while (making != _making);
    }

    private async Task MakeAsync()
    {
        var (scene, wanted) = (Scene, _wanted);
        var made = await Task.Run(() => new MapGeometrySet(scene, new MapText(wanted.Language, wanted.TextSize), wanted.Options));

        // While dragging a slider, only the last change counts.
        if (wanted == _wanted)
        {
            _geometries = made;
            foreach (var map in _maps.Values)
            {
                map.Replace(made);
            }

            Replaced?.Invoke();
        }
    }

    private void Follow(MapNavigator map)
    {
        if (map.IsFollowing && _followed is { } system)
        {
            map.Follow(system);
            _navigation.Select(system);
        }
    }

    private void InActiveMap(Action<MapNavigator> move)
    {
        move(Map(_active));
        _navigation.ShowPanel(_active);
    }
}
