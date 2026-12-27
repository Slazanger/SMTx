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
    // Jita in The Forge
    private static readonly RegionId SampleRegion = new(10000002);
    private static readonly SystemId SampleSystem = new(30000142);
    private MapGeometrySet _geometries;
    private string _active = PanelId;
    private (NameLanguage Language, float TextSize, MapOptions Options) _wanted;
    private Task _making = Task.CompletedTask;
    private bool _still;

    public MapWorkspace(MapGeometrySet geometries, SettingsService settings, Navigation navigation)
    {
        (_geometries, _settings, _navigation) = (geometries, settings, navigation);
        _wanted = (geometries.Text.Language, geometries.Text.Size, geometries.Options);
        Theme = ColourSchemes.ForMaps(settings.Current);
        _still = settings.Current.Look.Still;
        Search = new MapSearch(Data);
        navigation.SelectionChanged += () =>
        {
            foreach (var map in _maps.Values)
            {
                map.Select(navigation.Selected);
            }
        };
        navigation.SystemRequested += system => InActiveMap(map =>
        {
            if (map.Scene.Region is not null && map.Scene.IndexOf(system) < 0 && Data.Find(system) is { } wanted)
            {
                Open(map, wanted.Region);
            }

            map.ShowSystem(system);
        });
        navigation.ConstellationRequested += constellation => InActiveMap(map =>
        {
            if (map.Scene.Region is not null)
            {
                Open(map, Data[constellation].Region);
            }

            map.ShowConstellation(constellation);
        });
        navigation.RegionRequested += region => InActiveMap(map =>
        {
            if (map.Scene.Region is not null)
            {
                Open(map, region);
                map.ShowAll(animate: false);
            }
            else
            {
                map.ShowRegion(region);
            }
        });
        navigation.UniverseRequested += system => InActiveMap(map =>
        {
            Open(map, null);
            map.ShowFromAfar(system);
        });
    }

    public event Action? ThemeChanged;

    /// <summary>A map shows only one region now, another one, or the whole map again.</summary>
    public event Action<MapNavigator>? RegionChanged;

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
    public static MapGeometrySet Prepare(MapData data, AppSettings settings, NameLanguage language, MapFonts? fonts = null) =>
        new(new MapScene(data), new MapText(language, settings.TextSize, fonts), settings.MapOptions);

    /// <summary>The view of one map panel. It outlives the panel, so a map that is opened again looks where it did before.</summary>
    public MapNavigator Map(string id)
    {
        if (!_maps.TryGetValue(id, out var map))
        {
            var saved = _settings.Current.Map(id);
            map = new MapNavigator(saved.Region != 0 && new RegionId(saved.Region) is var region && IsOnMap(region) ? GeometryOf(region) : _geometries, saved.Layout, saved.Scale > 0 ? new MapCamera(new(saved.X, saved.Y), saved.Scale) : null);
            map.Select(_navigation.Selected);
            map.Live = _live;
            map.Travel = Resting(_travel);
            map.IsStill = _settings.Current.Look.Still;
            map.IsFollowing = saved.Follow;
            Follow(map);
            map.FollowingChanged += () => Follow(map);
            map.SelectionChanged += () => _navigation.Select(map.Selected);
            _maps.Add(id, map);
        }

        return map;
    }

    /// <summary>One region that belongs to no panel, to show what colours look like. It never changes and is not remembered.</summary>
    public MapNavigator Sample()
    {
        var map = new MapNavigator(GeometryOf(SampleRegion), LayoutKind.Schematic) { IsStill = true };
        map.ShowSystem(SampleSystem);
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
        bool newBridges = !_travel.Bridges.Select(Ends).SequenceEqual(travel.Bridges.Select(Ends));
        _travel = travel;
        var shown = Resting(travel);
        foreach (var map in _maps.Values)
        {
            // The far ends of bridges are on the map of a region.
            if (newBridges && map.Scene.Region is { } region)
            {
                map.Open(GeometryOf(region));
            }

            map.Travel = shown;
        }
    }

    /// <summary>Without dots that run along lines, if the player wants nothing to move.</summary>
    private TravelMarks Resting(TravelMarks travel) => _settings.Current.Look.Still && travel.Moves ? travel with { MovesRoute = false, MovesBridges = false } : travel;

    /// <summary>Shows only one region on a map, with the systems beyond its gates. Null for the whole map, in the same place.</summary>
    public void ShowOnly(string id, RegionId? region)
    {
        var map = Map(id);
        var before = map.Scene.Region;
        if (region == before || (region is { } wanted && !IsOnMap(wanted)))
        {
            return;
        }

        Open(map, region);
        if (region is null)
        {
            map.ShowRegion(before!.Value, animate: false);
        }
        else
        {
            map.ShowAll(animate: false);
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

    /// <summary>The alliance or faction that stands out between the others where the maps colour systems by owner. Null for nobody. Not saved.</summary>
    public long? HighlightedOwner { get; private set; }

    /// <summary>Somebody else stands out. It says whether the map in use has to show owners for that.</summary>
    public event Action<bool>? OwnerHighlighted;

    /// <param name="show">Lets the map in use show owners, and all of them.</param>
    public void HighlightOwner(long? owner, bool show = false)
    {
        if (owner == HighlightedOwner && !show)
        {
            return;
        }

        HighlightedOwner = owner;
        if (show && PickedOwner is not null)
        {
            PickOwner(null);
        }

        OwnerHighlighted?.Invoke(show);
    }

    public void SaveViews() => _settings.Change(settings => _maps.Aggregate(settings, (current, map) =>
        current.WithMap(map.Key, new SavedMap(map.Value.WholeLayout, map.Value.Camera.Centre.X, map.Value.Camera.Centre.Y, map.Value.IsPlaced ? map.Value.Camera.Scale : 0, map.Value.IsFollowing,
            LookOf(map.Key).Lens, LookOf(map.Key).Ground, map.Value.Scene.Region?.Value ?? 0))));

    /// <summary>What the player chose to see on a map.</summary>
    public MapLook LookOf(string id) => _looks.TryGetValue(id, out var look) ? look : _settings.Current.Map(id) is var saved ? new MapLook(saved.Lens, saved.Ground) : default;

    public void SetLook(string id, MapLook look)
    {
        _looks[id] = look;
        LookChosen?.Invoke();
    }

    /// <summary>The player chose what a map is about.</summary>
    public event Action? LookChosen;

    /// <summary>What every map shows, also those that are closed now.</summary>
    public IReadOnlyDictionary<string, MapLook> Looks => _maps.Keys.Concat(_settings.Current.Maps?.Keys ?? []).Append(PanelId).Distinct().ToDictionary(id => id, LookOf);

    /// <summary>Many maps are about something else now.</summary>
    public event Action? LooksReplaced;

    /// <param name="looks">By the ID of the map. Others stay as they are. Null for the look of a new installation on the first map.</param>
    public void SetLooks(IReadOnlyDictionary<string, MapLook>? looks)
    {
        foreach (var (id, look) in looks ?? new Dictionary<string, MapLook> { [PanelId] = new() })
        {
            _looks[id] = look;
        }

        LooksReplaced?.Invoke();
    }

    /// <summary>Takes over changed settings. Maps keep showing the old layout until the new one is ready.</summary>
    public async Task ApplyAsync(NameLanguage language)
    {
        var theme = ColourSchemes.ForMaps(_settings.Current);
        if (theme != Theme)
        {
            Theme = theme;
            ThemeChanged?.Invoke();
        }

        if (_still != _settings.Current.Look.Still)
        {
            _still = _settings.Current.Look.Still;
            foreach (var map in _maps.Values)
            {
                map.IsStill = _still;
            }

            Show(_travel);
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
        var (scene, wanted, fonts) = (Scene, _wanted, _geometries.Text.Own);
        var made = await Task.Run(() => new MapGeometrySet(scene, new MapText(wanted.Language, wanted.TextSize, fonts), wanted.Options));

        // While dragging a slider, only the last change counts.
        if (wanted == _wanted)
        {
            _geometries = made;
            foreach (var map in _maps.Values)
            {
                // A region takes a few milliseconds, so it need not wait for another thread.
                map.Open(map.Scene.Region is { } region ? GeometryOf(region) : made);
            }

            Replaced?.Invoke();
        }
    }

    private void Follow(MapNavigator map)
    {
        if (map.IsFollowing && _followed is { } system)
        {
            if (map.Scene.Region is { } region && Data.Find(system) is { } place && place.Region != region && IsOnMap(place.Region))
            {
                Open(map, place.Region);
                map.ShowAllAndFollow();
            }

            map.Follow(system);
            _navigation.Select(system);
        }
    }

    private static (SystemId, SystemId) Ends(BridgeMark bridge) => (bridge.A, bridge.B);

    private bool IsOnMap(RegionId region) => Data.Regions.Any(other => other.Id == region && !other.Hidden);

    private MapGeometrySet GeometryOf(RegionId region) =>
        new(new MapScene(RegionCut.Of(Data, region, Scene.Schematic.Spacing, _travel.Bridges.Select(Ends)), region), _geometries.Text, _geometries.Options);

    private void Open(MapNavigator map, RegionId? region)
    {
        if (map.Scene.Region != region && (region is not { } wanted || IsOnMap(wanted)))
        {
            map.Open(region is { } only ? GeometryOf(only) : _geometries);
            RegionChanged?.Invoke(map);
        }
    }

    private void InActiveMap(Action<MapNavigator> move)
    {
        move(Map(_active));
        _navigation.ShowPanel(_active);
    }
}
