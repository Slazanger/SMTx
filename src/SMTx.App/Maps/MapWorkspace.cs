using SMTx.App.Settings;
using SMTx.App.World;
using SMTx.Core.Maps;
using SMTx.Map;

namespace SMTx.App.Maps;

/// <summary>Everything that all map panels share: the scene, its layout for the chosen text size, language and options, and the colours.</summary>
public sealed class MapWorkspace
{
    public const string PanelId = "map";

    private readonly Dictionary<string, MapNavigator> _maps = [];
    private readonly Dictionary<string, MapLook> _looks = [], _warLooks = [];
    private readonly Navigation _navigation;
    private readonly SettingsService _settings;

    /// <summary>What a warzone map shows until the player chooses something else.</summary>
    internal static readonly MapLook WarLook = new(ValueKind.War, BackgroundKind.Occupier);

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
            if (!map.Scene.Part.IsWhole && map.Scene.IndexOf(system) < 0 && Data.Find(system) is { } wanted)
            {
                Open(map, PartWith(map.Scene, wanted));
            }

            map.ShowSystem(system);
        });
        navigation.ConstellationRequested += constellation => InActiveMap(map =>
        {
            // A warzone contains only some of the systems in the constellations around it.
            bool isHere = map.Scene.Warzone is not null && Enumerable.Range(0, map.Scene.Systems.Length).Any(i => map.Scene.Systems[i].Constellation == constellation && !map.Scene.IsOutside(i));
            if (!map.Scene.Part.IsWhole && !isHere)
            {
                Open(map, Data[constellation].Region);
            }

            map.ShowConstellation(constellation);
        });
        navigation.RegionRequested += region => InActiveMap(map =>
        {
            if (!map.Scene.Part.IsWhole)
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
            Open(map, default);
            map.ShowFromAfar(system);
        });
    }

    public event Action? ThemeChanged;

    /// <summary>Raised when a map switches to a single region or warzone, to another one, or back to the whole map.</summary>
    public event Action<MapNavigator>? RegionChanged;

    /// <summary>Raised when maps have a new layout for another language, text size or set of options.</summary>
    public event Action? Replaced;

    public MapScene Scene => _geometries.Scene;

    public MapData Data => Scene.Data;

    public MapSearch Search { get; }

    public NameLanguage Language => _geometries.Text.Language;

    /// <summary>The text size and options of the maps' current layout.</summary>
    internal (float TextSize, MapOptions Options) Look => (_geometries.Text.Size, _geometries.Options);

    public MapTheme Theme { get; private set; }

    public MapOptions Options => _settings.Current.MapOptions;

    private LiveMarks _live = LiveMarks.None;
    private TravelMarks _travel = TravelMarks.None;
    private SystemId? _followed;

    /// <summary>Creates the initial layout of everything. This takes a moment, so call it off the UI thread.</summary>
    public static MapGeometrySet Prepare(MapData data, AppSettings settings, NameLanguage language, MapFonts? fonts = null) =>
        new(new MapScene(data), new MapText(language, settings.TextSize, fonts), settings.MapOptions);

    /// <summary>The view of one map panel. It outlives the panel, so a reopened map shows the same place as before.</summary>
    public MapNavigator Map(string id)
    {
        if (!_maps.TryGetValue(id, out var map))
        {
            var saved = _settings.Current.Map(id);
            map = new MapNavigator(GeometryOf(PartOf(saved)), saved.Layout, saved.Scale > 0 ? new MapCamera(new(saved.X, saved.Y), saved.Scale) : null);
            map.Select(_navigation.Selected);
            map.Live = _live;
            map.Travel = Resting(_travel);
            map.IsAnimationOff = _settings.Current.Look.Still;
            map.IsFollowing = saved.Follow;
            Follow(map);
            map.FollowingChanged += () => Follow(map);
            map.SelectionChanged += () => _navigation.Select(map.Selected);
            _maps.Add(id, map);
        }

        return map;
    }

    /// <summary>A map of one region that belongs to no panel, as a preview of the colours. It never changes and is not saved.</summary>
    public MapNavigator Sample()
    {
        var map = new MapNavigator(GeometryOf(SampleRegion), LayoutKind.Schematic) { IsAnimationOff = true };
        map.ShowSystem(SampleSystem);
        return map;
    }

    /// <summary>Shows updated reports and characters on every map.</summary>
    public void Show(LiveMarks live)
    {
        _live = live;
        foreach (var map in _maps.Values)
        {
            map.Live = live;
        }
    }

    /// <summary>Shows a route and everything else related to travel on every map.</summary>
    public void Show(TravelMarks travel)
    {
        bool newBridges = !_travel.Bridges.Select(Ends).SequenceEqual(travel.Bridges.Select(Ends));
        _travel = travel;
        var shown = Resting(travel);
        foreach (var map in _maps.Values)
        {
            // The map of a region includes the far ends of its jump bridges.
            if (newBridges && map.Scene.Region is { } region)
            {
                map.Open(GeometryOf(region));
            }

            map.Travel = shown;
        }
    }

    /// <summary>Removes the dots that run along lines, if the player wants no movement.</summary>
    private TravelMarks Resting(TravelMarks travel) => _settings.Current.Look.Still && travel.Moves ? travel with { MovesRoute = false, MovesBridges = false } : travel;

    /// <summary>Shows only one region or warzone on a map, with the systems next to it. The default is the whole map, in the same place.</summary>
    public void ShowOnly(string id, MapPart part)
    {
        var map = Map(id);
        var before = map.Scene;
        if (part == before.Part || !IsOnMap(part))
        {
            return;
        }

        Open(map, part);
        if (part.IsWhole)
        {
            map.ShowSystems(before.Systems.Where((_, i) => !before.IsOutside(i)).Select(system => system.Id).ToHashSet(), animate: false);
        }
        else
        {
            map.ShowAll(animate: false);
        }
    }

    /// <summary>Sets the active character's location. Maps that follow the character move there.</summary>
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

    /// <summary>Sets the map that "show this system" moves, which is the last one used.</summary>
    public void Activate(string id) => _active = id;

    public string Active => _active;

    /// <summary>The only alliance or faction whose systems are coloured when maps show owners. Null for all. Not saved.</summary>
    public long? PickedOwner { get; private set; }

    public event Action? OwnerPicked;

    public void PickOwner(long? owner)
    {
        PickedOwner = owner;
        OwnerPicked?.Invoke();
    }

    /// <summary>The alliance or faction that stands out from the others when maps show owners. Null for none. Not saved.</summary>
    public long? HighlightedOwner { get; private set; }

    /// <summary>Raised when the highlighted owner changes. The argument says whether the map in use has to switch to showing owners.</summary>
    public event Action<bool>? OwnerHighlighted;

    /// <param name="show">Makes the map in use show owners, and all of them.</param>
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

    public void SaveViews() => _settings.Change(settings => _maps.Keys.Aggregate(settings, (current, id) => current.WithMap(id, ViewOf(id))));

    private SavedMap ViewOf(string id)
    {
        var (map, look) = (Map(id), OwnLookOf(id));
        return new SavedMap(map.WholeLayout, map.Camera.Centre.X, map.Camera.Centre.Y, map.IsPlaced ? map.Camera.Scale : 0, map.IsFollowing,
            look.Value, look.Background, map.Scene.Region?.Value ?? 0, map.Scene.Part.Warzone, _warLooks.TryGetValue(id, out var war) ? war : _settings.Current.Map(id).WarLook);
    }

    /// <summary>Called when another workspace sets starting points for different maps. Maps that no longer have one return to where the player had them.</summary>
    /// <param name="starts">Starting points by map ID.</param>
    /// <param name="opens">Whether a map should go to its starting point now. Otherwise it stays where it is.</param>
    public void SetStarts(IReadOnlyDictionary<string, MapStart>? starts, Func<string, bool> opens)
    {
        starts ??= new Dictionary<string, MapStart>();
        var before = new Dictionary<string, SavedMap>(_settings.Current.MapsBefore ?? new Dictionary<string, SavedMap>());
        if (before.Count == 0 && starts.Count == 0)
        {
            return;
        }

        foreach (string id in before.Keys.Except(starts.Keys).ToList())
        {
            before.Remove(id, out var saved);
            var map = Map(id);
            Open(map, PartOf(saved!));
            map.Return(saved!.Layout, saved.Scale > 0 ? new MapCamera(new(saved.X, saved.Y), saved.Scale) : null);
            map.IsFollowing = saved.Follow;
            _warLooks[id] = saved.WarLook ?? WarLook;
        }

        foreach (var (id, start) in starts)
        {
            before.TryAdd(id, ViewOf(id));
            if (!opens(id))
            {
                continue;
            }

            var map = Map(id);
            if (!start.Part.IsWhole)
            {
                // Otherwise it would move away with the character immediately.
                map.IsFollowing = false;
            }

            if (start.Part != map.Scene.Part && IsOnMap(start.Part))
            {
                Open(map, start.Part);
                map.ShowAll(animate: false);
            }

            if (start.Warzone is not null)
            {
                _warLooks[id] = start.WarLook ?? WarLook;
            }
        }

        _settings.Change(settings => settings with { MapsBefore = before.Count > 0 ? before : null });
        LooksReplaced?.Invoke();
    }

    /// <summary>What a map currently shows. Warzones have their own settings, so that a player who comes back from one finds the map as it was.</summary>
    public MapLook LookOf(string id) => !IsAtWar(id) ? OwnLookOf(id) : _warLooks.TryGetValue(id, out var look) ? look : _settings.Current.Map(id).WarLook ?? WarLook;

    /// <summary>What the player chose to show on a map, apart from warzones. This is the part that belongs to a workspace.</summary>
    public MapLook OwnLookOf(string id) => _looks.TryGetValue(id, out var look) ? look : _settings.Current.Map(id) is var saved ? new MapLook(saved.Value, saved.Background) : default;

    public void SetLook(string id, MapLook look)
    {
        if (IsAtWar(id))
        {
            HighlightLook(id, look);
            return;
        }

        _looks[id] = look;
        LookChosen?.Invoke();
    }

    /// <summary>Changes what a map shows without making it a choice for the workspace.</summary>
    public void HighlightLook(string id, MapLook look)
    {
        (IsAtWar(id) ? _warLooks : _looks)[id] = look;
        LooksReplaced?.Invoke();
    }

    /// <summary>Raised when the player chooses what a map shows.</summary>
    public event Action? LookChosen;

    /// <summary>What every map shows, including maps that are currently closed.</summary>
    public IReadOnlyDictionary<string, MapLook> Looks => _maps.Keys.Concat(_settings.Current.Maps?.Keys ?? []).Append(PanelId).Distinct().ToDictionary(id => id, OwnLookOf);

    /// <summary>Raised when what several maps show is replaced at once.</summary>
    public event Action? LooksReplaced;

    /// <param name="looks">What to show, by map ID. Other maps stay as they are. Null for the first map's defaults in a new installation.</param>
    public void SetLooks(IReadOnlyDictionary<string, MapLook>? looks)
    {
        foreach (var (id, look) in looks ?? new Dictionary<string, MapLook> { [PanelId] = new() })
        {
            _looks[id] = look;
        }

        LooksReplaced?.Invoke();
    }

    /// <summary>Applies changed settings. Maps keep showing the old layout until the new one is ready.</summary>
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
                map.IsAnimationOff = _still;
            }

            Show(_travel);
        }

        var wanted = (language, _settings.Current.TextSize, _settings.Current.MapOptions);
        if (wanted != _wanted)
        {
            _wanted = wanted;
            _making = MakeAsync();
        }

        // Newer settings may arrive in the meantime, and callers waiting here want the maps to be up to date.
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

        // While a slider is being dragged, only the last change counts.
        if (wanted == _wanted)
        {
            _geometries = made;
            foreach (var map in _maps.Values)
            {
                // A region or warzone takes only a few milliseconds, so it does not need another thread.
                map.Open(GeometryOf(map.Scene.Part));
            }

            Replaced?.Invoke();
        }
    }

    private void Follow(MapNavigator map)
    {
        if (map.IsFollowing && _followed is { } system)
        {
            if (Data.Find(system) is { } place && IsOnMap(place.Region) && (map.Scene.Region is { } region ? place.Region != region : map.Scene.Warzone is not null && map.Scene.IndexOf(system) < 0))
            {
                Open(map, PartWith(map.Scene, place));
                map.ShowAllAndFollow();
            }

            map.Follow(system);
            _navigation.Select(system);
        }
    }

    private static (SystemId, SystemId) Ends(BridgeMark bridge) => (bridge.A, bridge.B);

    /// <summary>Which map to show for a system outside the current region or warzone: the other warzone, or the system's region.</summary>
    private MapPart PartWith(MapScene scene, SolarSystem system) =>
        scene.Warzone is not null && Data.Warzones.FirstOrDefault(map => map.Places.Any(place => place.IsInside && place.System == system.Id)) is { } other ? other.Zone : system.Region;

    private MapPart PartOf(SavedMap saved)
    {
        MapPart part = saved.Warzone is { } zone ? zone : saved.Region != 0 ? new RegionId(saved.Region) : default(MapPart);
        return IsOnMap(part) ? part : default;
    }

    private bool IsAtWar(string id) => (_maps.TryGetValue(id, out var map) ? map.Scene.Part : PartOf(_settings.Current.Map(id))).Warzone is not null;

    private bool IsOnMap(MapPart part) => part.Warzone is { } zone ? Data.Find(zone) is not null : part.Region is not { } region || IsOnMap(region);

    private bool IsOnMap(RegionId region) => Data.Regions.Any(other => other.Id == region && !other.Hidden);

    private MapGeometrySet GeometryOf(MapPart part) => part.IsWhole ? _geometries
        : part.Warzone is { } zone ? new(new MapScene(WarzoneMapBuilder.Of(Data, Data.Find(zone)!), zone), _geometries.Text, _geometries.Options)
        : GeometryOf(part.Region!.Value);

    private MapGeometrySet GeometryOf(RegionId region) =>
        new(new MapScene(RegionMapBuilder.Of(Data, region, Scene.Schematic.Spacing, _travel.Bridges.Select(Ends)), region), _geometries.Text, _geometries.Options);

    private void Open(MapNavigator map, MapPart part)
    {
        if (map.Scene.Part != part && IsOnMap(part))
        {
            bool isOtherLook = map.Scene.Part.Warzone is null != part.Warzone is null;
            map.Open(GeometryOf(part));
            RegionChanged?.Invoke(map);
            if (isOtherLook)
            {
                LooksReplaced?.Invoke();
            }
        }
    }

    private void InActiveMap(Action<MapNavigator> move)
    {
        move(Map(_active));
        _navigation.ShowPanel(_active);
    }
}
