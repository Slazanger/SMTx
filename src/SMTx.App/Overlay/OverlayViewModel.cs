using System.Collections.Immutable;
using System.Globalization;
using Avalonia;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SkiaSharp;
using SMTx.App.Live;
using SMTx.App.Maps;
using SMTx.App.Resources;
using SMTx.App.Settings;
using SMTx.App.Travel;
using SMTx.App.World;
using SMTx.Core.Characters;
using SMTx.Core.Maps;
using SMTx.Core.Routes;
using SMTx.Core.Sources;
using SMTx.Map;

namespace SMTx.App.Overlay;

/// <summary>One overlay: a small map around a character and their route. It has a map of its own, cut out of the whole one, so that the main map does not get slower.</summary>
public sealed partial class OverlayViewModel : ObservableObject, IDisposable
{
    private readonly string _key;
    private readonly OverlayService _service;
    private readonly MapWorkspace _maps;
    private readonly LiveData _live;
    private readonly WorldData _world;
    private readonly Situation _situation;
    private readonly TravelService _travel;
    private readonly Navigation _navigation;
    private readonly SettingsService _settings;
    private readonly Lenses _lenses;
    private readonly JumpMap _jumps;
    private MapKey? _made;
    private IReadOnlyDictionary<SystemId, int> _near = new Dictionary<SystemId, int>();
    private IReadOnlySet<SystemId>? _together;
    private SystemId? _place;
    private SystemId? _aim;
    private double _shape = 1;
    private ImmutableArray<JumpBridge> _bridges = [];
    private IDisposable? _use;
    private WorldParts _used;

    /// <param name="key">The name of a character, or <see cref="OverlayService.Active"/>.</param>
    public OverlayViewModel(string key, OverlayService service, MapWorkspace maps, LiveData live, WorldData world, Situation situation, TravelService travel, Navigation navigation, SettingsService settings)
    {
        (_key, _service, _maps, _live, _world, _situation, _travel, _navigation, _settings) = (key, service, maps, live, world, situation, travel, navigation, settings);
        (_lenses, _jumps) = (new Lenses(maps, world, situation), new JumpMap(maps.Data));
        live.CharactersChanged += Refresh;
        live.StatusChanged += Tell;
        situation.MarksChanged += ShowMarks;
        situation.RewindChanged += Tell;
        travel.Changed += OnTravelChanged;
        world.StatusChanged += Tell;
        world.Changed += OnWorldChanged;
        maps.ThemeChanged += Tell;
        maps.Replaced += Refresh;
        navigation.SelectionChanged += OnSelectionChanged;
        settings.Changed += OnSettingsChanged;
        Refresh();
    }

    /// <summary>The map to show. Null while nobody knows where the character is.</summary>
    [ObservableProperty]
    public partial MapNavigator? Navigator { get; private set; }

    public MapTheme Theme => _maps.Theme;

    public SKColor GroundColour => Theme.Background.WithAlpha((byte)Math.Round(Look.Ground * 255));

    /// <summary>Behind texts, which have to be readable above anything.</summary>
    public SKColor TextGround => Theme.Background.WithAlpha(170);

    public SKColor TextColour => Theme.SystemName;

    public double Strength => Look.Strength;

    public string Name => Who?.Name ?? (_key.Length > 0 ? _key : Strings.OverlayNobody);

    /// <summary>Where they are, and that they left if they did.</summary>
    public string Place => Who is not { } who ? "" : $"{(who.System is { } system ? _maps.Name(system) : who.Place ?? Strings.PlaceUnknown)}{(who.IsOnline ? "" : $" · {Strings.Offline}")}";

    /// <summary>For the list of windows, where every overlay has to be told from the others.</summary>
    public string Title => $"{Strings.PanelOverlay} · {Name}";

    /// <summary>Why there is no map. Null if there is one.</summary>
    public string? Message => Navigator is not null ? null : Who is null ? Strings.OverlayWaits : Strings.OverlayNoPlace;

    /// <summary>What makes the overlay say less than it seems to, because a quiet map must never look the same as a broken one.</summary>
    public string? Warning => _situation.Past is { } past ? Strings.Format(Strings.RewindShows, WorldText.Eve(past), WorldText.Length(_live.Now - past))
        : _live.Status.State != SourceState.Live ? SourcesViewModel.TextOf(_live.Status)
        : !_world.HasInternet ? Strings.LensNoInternet
        : _situation.HasKills && _world.StatusOf(WorldSource.Kills).State == SourceState.Unavailable ? Strings.LensKillsMissing
        : IsHunter ? _lenses.Problem(LookOfHunter with { Ground = GroundKind.None }) : null; // the change is not known for the first hour, which would be a warning every day

    public OverlayMode Mode => Saved.Mode;

    public bool IsHunter => Mode == OverlayMode.Hunter;

    public string ModeText => TextOf(Mode);

    /// <summary>The buttons can be used, because clicks do not go through.</summary>
    public bool HasButtons => !_service.IsClickThrough;

    public bool CanClickThrough => _service.Support.ClickThrough;

    /// <summary>How to get the buttons back. Null while they are there.</summary>
    public string? ThroughHint => HasButtons ? null : _service.HasHotkey ? Strings.OverlayBackByKeys : Strings.OverlayBackByPanel;

    /// <summary>The route as dots, the next system first.</summary>
    public ImmutableArray<StripDot> Dots { get; private set; } = [];

    /// <summary>The same in words. Null without a route.</summary>
    public string? RouteLine { get; private set; }

    /// <summary>What the menu is about. Not simply the selected system, because that can change while the menu is open.</summary>
    public string SystemName => _aim is { } system ? _maps.Name(system) : "";

    public SavedOverlay Saved => _settings.Current.Overlay.Window(_key);

    /// <summary>How many other overlays are open.</summary>
    public int Others => _service.OpenKeys.Count(key => key != _key);

    private OverlaySettings Look => _settings.Current.Overlay.Checked;

    private MapLook LookOfHunter => new(Look.NpcKills ? LensKind.Ratting : LensKind.Security, Look.NpcChange ? GroundKind.NpcChange : GroundKind.None);

    private Character? Who => _key.Length == 0 ? _live.ActiveCharacter : _live.Characters.FirstOrDefault(character => character.Name == _key);

    private SystemId? Selected => _navigation.Selected;

    private bool CanTravel => _aim is not null && Who is not null;

    public static string TextOf(OverlayMode mode) => mode == OverlayMode.Hunter ? Strings.OverlayHunter : Strings.OverlayGatherer;

    /// <summary>The player put the window somewhere.</summary>
    public void Remember(PixelPoint position, Size size) =>
        _service.Remember(_key, saved => saved with { X = position.X, Y = position.Y, Width = Math.Round(size.Width), Height = Math.Round(size.Height) });

    /// <summary>The map has another size.</summary>
    public void Resize(Size size)
    {
        double shape = size.Width / Math.Max(size.Height, 1);
        if (size is { Width: > 0, Height: > 0 } && Math.Abs((shape / _shape) - 1) > 0.15)
        {
            // Hunter does not need it, but the player can switch.
            _shape = shape;
            Refresh();
            Fit();
        }
        else
        {
            Fit();
        }
    }

    public void OnClickThrough() => Tell();

    /// <summary>The player asked for the menu of a system.</summary>
    public void Aim(SystemId system)
    {
        _aim = system;
        Tell();
    }

    /// <summary>What is known about a system on this map, for the pointer. Null if it is on none.</summary>
    /// <param name="index">In the scene of the map.</param>
    public string? HintOf(int index)
    {
        if (index < 0 || Navigator is not { } navigator || index >= navigator.Scene.Systems.Length)
        {
            return null;
        }

        var system = navigator.Scene.Systems[index].Id;
        var lines = new List<string> { $"{_maps.Name(system)} · {_maps.Place(system)}" };
        if (IsHunter && Look.NpcKills && _world.Activity?[system] is { } hour)
        {
            lines.Add(Strings.Format(Strings.NpcKillsCount, hour.NpcKills.ToString("N0", Strings.Culture)) + (_world.NpcChange?.GetValueOrDefault(system) is { } change ? $" ({WorldText.Signed(change)})" : ""));
        }

        // Dangers are only looked for while somebody travels.
        if (_travel.RouteOf(_key.Length > 0 ? _key : null).Jumps > 0 && TravelText.Of(_travel.Routes.Dangers.Of(system)) is { } danger)
        {
            lines.Add(danger);
        }

        // What was said there last, if the map still shows it.
        if (_situation.Marks.Hostiles.Any(mark => mark.System == system)
            && _live.Intel.Reports.Where(report => report.Places.Any(place => place.System == system) && report.Time <= _situation.Moment).MaxBy(report => report.Time) is { } report)
        {
            lines.AddRange(report.Messages.Select(message => $"{WorldText.Eve(message.Time)} {message.Sender}: {message.Text}"));
        }

        lines.AddRange(_travel.Routes.Ways(system, _maps, _live.Now, Who?.Name).Select(way => $"{way.Label} {way.Text}"));
        return string.Join('\n', lines);
    }

    public void Dispose()
    {
        _live.CharactersChanged -= Refresh;
        _live.StatusChanged -= Tell;
        _situation.MarksChanged -= ShowMarks;
        _situation.RewindChanged -= Tell;
        _travel.Changed -= OnTravelChanged;
        _world.StatusChanged -= Tell;
        _world.Changed -= OnWorldChanged;
        _maps.ThemeChanged -= Tell;
        _maps.Replaced -= Refresh;
        _navigation.SelectionChanged -= OnSelectionChanged;
        _settings.Changed -= OnSettingsChanged;
        _use?.Dispose();
    }

    [RelayCommand]
    private void SwitchMode() => _service.Remember(_key, saved => saved with { Mode = IsHunter ? OverlayMode.Gatherer : OverlayMode.Hunter });

    [RelayCommand]
    private void LetClicksThrough() => _service.SetClickThrough(true);

    [RelayCommand]
    private void Close() => _service.Close(_key);

    [RelayCommand(CanExecute = nameof(CanTravel))]
    private void SetDestination() => _travel.Routes.SetDestination(_aim!.Value, Who!.Name);

    [RelayCommand(CanExecute = nameof(CanTravel))]
    private void AddWaypoint() => _travel.Routes.AddStop(_aim!.Value, Who!.Name);

    [RelayCommand]
    private void ClearRoute()
    {
        if (Who is { } who)
        {
            _travel.Routes.Clear(who.Name);
        }
    }

    private void Refresh()
    {
        var needs = IsHunter ? _lenses.Needs(LookOfHunter) : WorldParts.None;
        if (_use is null || needs != _used)
        {
            var use = _world.Use(needs);
            _use?.Dispose();
            (_use, _used) = (use, needs);
        }

        MakeMap();
        ShowAll();
    }

    private void ShowAll()
    {
        ShowLens();
        ShowMarks();
        ShowRoute();
        Tell();
    }

    /// <summary>Cuts out another part of the map if the character or the player wants one. In the same region the map stays and only the character moves.</summary>
    private void MakeMap()
    {
        var system = Who?.System is { } id ? _maps.Data.Find(id) : null;
        if (system is null || _maps.Scene.IndexOf(system.Id) < 0)
        {
            (Navigator, _made, _place) = (null, null, null);
            return;
        }

        _bridges = _travel.Routes.Bridges;
        var bridges = _bridges.Select(bridge => (bridge.A, bridge.B));
        bool isWhole = IsHunter && Look.WholeRegion, moved = _place != system.Id;
        _place = system.Id;
        var key = new MapKey(Mode, isWhole ? system.Region.Value : system.Id.Value, isWhole ? 0 : Look.Jumps, IsHunter ? 0 : _shape, _maps.Language, _maps.Look.TextSize, _maps.Look.Options, IsHunter ? _bridges : []);
        if (key != _made)
        {
            _made = key;

            // Systems that are not on the map, such as in regions that nobody can visit, are left out here too.
            _near = isWhole ? new Dictionary<SystemId, int>() : _jumps.Within(system.Id, Look.Jumps).Where(near => _maps.Scene.IndexOf(near.Key) >= 0).ToDictionary();
            var data = isWhole ? MapExtract.OfRegion(_maps.Data, system.Region, bridges) : IsHunter ? MapExtract.Of(_maps.Data, _near.Keys.ToHashSet(), bridges) : MapExtract.InRows(_maps.Data, _near, _shape);
            var navigator = new MapNavigator(new MapGeometrySet(new MapScene(data), new MapText(_maps.Language, _maps.Look.TextSize), _maps.Look.Options with { ConstellationBorders = IsHunter && _maps.Look.Options.ConstellationBorders }));
            navigator.Select(Selected);
            navigator.SelectionChanged += () => _navigation.Select(navigator.Selected);
            _together = isWhole ? data.Systems.Where(other => other.Region == system.Region).Select(other => other.Id).ToHashSet() : IsHunter ? Together(navigator, system.Id) : null;
            Navigator = navigator;
            Fit();
        }
        else if (moved)
        {
            // Back to where the character is, if the player looked somewhere else.
            Fit();
        }
    }

    /// <summary>What can be shown close up. A gate can lead right across the map, and the system behind it has a label then.</summary>
    private static HashSet<SystemId> Together(MapNavigator navigator, SystemId start)
    {
        var (scene, found) = (navigator.Scene, new HashSet<SystemId> { start });
        var links = scene.Gates.Where(gate => !navigator.Geometry.IsFar(gate)).SelectMany(gate => new[] { (gate.A, gate.B), (A: gate.B, B: gate.A) }).ToLookup(link => link.A, link => link.B);
        var queue = new Queue<int>([scene.IndexOf(start)]);
        while (queue.TryDequeue(out int system))
        {
            foreach (int next in links[system])
            {
                if (found.Add(scene.Systems[next].Id))
                {
                    queue.Enqueue(next);
                }
            }
        }

        return found;
    }

    private void Fit()
    {
        if (Navigator is { } navigator)
        {
            if (_together is { } systems)
            {
                navigator.ShowSystems(systems, animate: false);
            }
            else
            {
                navigator.ShowAll(animate: false);
            }
        }
    }

    private void ShowLens()
    {
        if (Navigator is not { } navigator)
        {
            return;
        }

        var before = navigator.Lens;
        var all = IsHunter ? _lenses.Make(LookOfHunter, LensView.Security)
            : new LensView(LensKind.Distance, [.. _near.OrderBy(near => near.Key.Value).Select(near => new LensValue(
                near.Key, near.Value.ToString(CultureInfo.InvariantCulture), LensColours.Of(LensKind.Distance, (double)near.Value / Look.Jumps), _maps.Place(near.Key)))], [], []);

        // Only what is on this map. Each value would otherwise get its picture.
        ImmutableArray<LensValue> values = [.. all.Values.Where(value => navigator.Scene.IndexOf(value.System) >= 0)];
        ImmutableArray<GroundMark> ground = [.. all.Ground.Where(mark => navigator.Scene.IndexOf(mark.System) >= 0)];
        var made = new LensView(all.Kind, before.Values.SequenceEqual(values) ? before.Values : values, [], before.Ground.SequenceEqual(ground) ? before.Ground : ground);
        navigator.Lens = made == before ? before : made;
    }

    private void ShowMarks()
    {
        if (Navigator is { } navigator)
        {
            // This one is the active one here, whoever is on the main map. The title has the name already, and on a small map it would often be cut off.
            var marks = _situation.Marks;
            string name = _settings.Current.Layers.CharacterNames ? Who?.Name ?? "" : "";
            ImmutableArray<CharacterMark> characters = [.. marks.Characters.Select(mark => mark.System == _place && mark.Name == name ? mark with { IsActive = true, Name = "" } : mark with { IsActive = false })];
            marks = marks with { Characters = navigator.Live.Characters.SequenceEqual(characters) ? navigator.Live.Characters : characters };
            navigator.Live = marks == navigator.Live ? navigator.Live : marks;
        }
    }

    private void ShowRoute()
    {
        // Nobody's plan belongs to nobody's overlay.
        string? who = _key.Length > 0 ? _key : null;
        if (Navigator is { } navigator)
        {
            var marks = _travel.MarksOf(who, navigator.Travel);
            navigator.Travel = marks == navigator.Travel ? navigator.Travel : marks;
        }

        var route = Look.Strip ? _travel.RouteOf(who) : Route.None;
        var ahead = RouteAhead.Of(route, _travel.Routes.Dangers);
        Dots =
        [
            .. ahead.Steps.Select((step, index) => new StripDot(
                string.Join(" · ", new[] { string.Create(CultureInfo.InvariantCulture, $"{index + 1}  {_maps.Name(step.System)}"), TravelText.Of(step.By), TravelText.Of(step.Danger) }.OfType<string>()),
                step.Level, step.IsStop, step.By.Kind == LinkKind.Stargate)),
        ];
        RouteLine = route.Unreachable is { } stop ? Strings.Format(Strings.RouteNoWay, _maps.Name(stop))
            : route.Jumps == 0 ? null
            : $"{StartText(who)}{Strings.Format(Strings.JumpsCount, route.Jumps)} · {(ahead.FirstDanger is { } first ? Strings.Format(Strings.OverlayDangerAhead, first, _maps.Name(ahead.Steps[first - 1].System), TravelText.Of(ahead.Steps[first - 1].Danger)) : Strings.OverlayNoDanger)}";
        OnPropertyChanged(nameof(Dots));
        OnPropertyChanged(nameof(RouteLine));
    }

    /// <summary>A route that starts somewhere else is only a plan, and what is ahead on it is not ahead of the ship.</summary>
    private string StartText(string? who) =>
        (who is null ? _travel.Routes.HasOwnStart : _travel.Routes.IsOnlyPlan(who)) && _travel.RouteOf(who) is { Steps.Length: > 0 } route ? $"{Strings.Format(Strings.RouteFrom, _maps.Name(route.Steps[0].System))} · " : "";

    private void OnTravelChanged()
    {
        if (_bridges != _travel.Routes.Bridges)
        {
            MakeMap();
            ShowAll();
        }
        else
        {
            ShowRoute();
        }
    }

    private void OnWorldChanged(WorldParts parts)
    {
        if ((parts & _used) != 0)
        {
            ShowLens();
            Tell();
        }
    }

    private void OnSelectionChanged()
    {
        Navigator?.Select(Selected);
    }

    private void OnSettingsChanged(AppSettings before)
    {
        if (before.Overlay != _settings.Current.Overlay || before.Live != _settings.Current.Live || before.Layers != _settings.Current.Layers)
        {
            Refresh();
        }
    }

    // Everything that is said here is worked out when it is asked for.
    private void Tell()
    {
        OnPropertyChanged(string.Empty);
        SetDestinationCommand.NotifyCanExecuteChanged();
        AddWaypointCommand.NotifyCanExecuteChanged();
    }

    /// <summary>What a map was made for. It is made again when any of this changes.</summary>
    private sealed record MapKey(OverlayMode Mode, int Place, int Jumps, double Shape, NameLanguage Language, float TextSize, MapOptions Options, ImmutableArray<JumpBridge> Bridges);
}
