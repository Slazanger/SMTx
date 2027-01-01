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

/// <summary>
/// One overlay: a small map around a character and their route. It has its own map, cut out of the full one, so that the main map does not slow down.
/// </summary>
public sealed partial class OverlayViewModel : ObservableObject, IDisposable
{
    private readonly string _key;
    private readonly OverlayService _service;
    private readonly MapWorkspace _maps;
    private readonly LiveData _live;
    private readonly WorldData _world;
    private readonly LiveSituation _situation;
    private readonly TravelService _travel;
    private readonly Navigation _navigation;
    private readonly SettingsService _settings;
    private readonly ValueCalculator _calculator;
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

    /// <param name="key">A character's name, or <see cref="OverlayService.Active"/>.</param>
    public OverlayViewModel(string key, OverlayService service, MapWorkspace maps, LiveData live, WorldData world, LiveSituation situation, TravelService travel, Navigation navigation, SettingsService settings)
    {
        (_key, _service, _maps, _live, _world, _situation, _travel, _navigation, _settings) = (key, service, maps, live, world, situation, travel, navigation, settings);
        (_calculator, _jumps) = (new ValueCalculator(maps, world, situation), new JumpMap(maps.Data));
        live.CharactersChanged += Refresh;
        live.StatusChanged += NotifyAllChanged;
        situation.MarksChanged += ShowMarks;
        situation.RewindChanged += NotifyAllChanged;
        travel.Changed += OnTravelChanged;
        world.StatusChanged += NotifyAllChanged;
        world.Changed += OnWorldChanged;
        maps.ThemeChanged += NotifyAllChanged;
        maps.Replaced += Refresh;
        navigation.SelectionChanged += OnSelectionChanged;
        settings.Changed += OnSettingsChanged;
        Refresh();
    }

    /// <summary>The map to show. Null while the character's location is unknown.</summary>
    [ObservableProperty]
    public partial MapNavigator? Navigator { get; private set; }

    public MapTheme Theme => _maps.Theme;

    public SKColor BackgroundColour => Theme.Background.WithAlpha((byte)Math.Round(Look.Background * 255));

    /// <summary>The background behind texts, which have to be readable on top of anything.</summary>
    public SKColor TextBackground => Theme.Background.WithAlpha(170);

    public SKColor TextColour => Theme.SystemName;

    public double Strength => Look.Strength;

    public string Name => Who?.Name ?? (_key.Length > 0 ? _key : Strings.OverlayNobody);

    /// <summary>The character's location, and a note if they have logged out.</summary>
    public string Place => Who is not { } who ? "" : $"{(who.System is { } system ? _maps.Name(system) : who.Place ?? Strings.PlaceUnknown)}{(who.IsOnline ? "" : $" · {Strings.Offline}")}";

    /// <summary>The title in the list of windows, where overlays have to be distinguishable from each other.</summary>
    public string Title => $"{Strings.PanelOverlay} · {Name}";

    /// <summary>Why there is no map. Null if there is one.</summary>
    public string? Message => Navigator is not null ? null : Who is null ? Strings.OverlayWaits : Strings.OverlayNoPlace;

    /// <summary>Why the overlay shows less than it seems to, because a quiet map must never look the same as a broken one.</summary>
    public string? Warning => _situation.Past is { } past ? Strings.Format(Strings.RewindShows, WorldText.Eve(past), WorldText.Length(_live.Now - past))
        : _live.Status.State != SourceState.Live ? SourcesViewModel.TextOf(_live.Status)
        : !_world.HasInternet ? Strings.ValueNoInternet
        : _situation.HasKills && _world.StatusOf(WorldSource.Kills).State == SourceState.Unavailable ? Strings.ValueKillsMissing
        : IsHunter ? _calculator.Problem(LookOfHunter with { Background = BackgroundKind.None }) : null; // the change is unknown for the first hour, which would cause a warning every day

    public OverlayMode Mode => Saved.Mode;

    public bool IsHunter => Mode == OverlayMode.Hunter;

    public string ModeText => TextOf(Mode);

    /// <summary>Whether the buttons can be used, which is when clicks do not go through.</summary>
    public bool HasButtons => !_service.IsClickThrough;

    public bool CanClickThrough => _service.Support.ClickThrough;

    /// <summary>How to get the buttons back. Null while they are shown.</summary>
    public string? ThroughHint => HasButtons ? null : _service.HasHotkey ? Strings.OverlayBackByKeys : Strings.OverlayBackByPanel;

    /// <summary>The route as dots, starting with the next system.</summary>
    public ImmutableArray<StripDot> Dots { get; private set; } = [];

    /// <summary>The route in words. Null if there is none.</summary>
    public string? RouteLine { get; private set; }

    /// <summary>The system that the menu applies to. This is not always the selected system, because the selection can change while the menu is open.</summary>
    public string SystemName => _aim is { } system ? _maps.Name(system) : "";

    public SavedOverlay Saved => _settings.Current.Overlay.Window(_key);

    /// <summary>How many other overlays are open.</summary>
    public int Others => _service.OpenKeys.Count(key => key != _key);

    private OverlaySettings Look => _settings.Current.Overlay.Checked;

    private MapLook LookOfHunter => new(Look.NpcKills ? ValueKind.Ratting : ValueKind.Security, Look.NpcChange ? BackgroundKind.NpcChange : BackgroundKind.None);

    private Character? Who => _key.Length == 0 ? _live.ActiveCharacter : _live.Characters.FirstOrDefault(character => character.Name == _key);

    private SystemId? Selected => _navigation.Selected;

    private bool CanTravel => _aim is not null && Who is not null;

    public static string TextOf(OverlayMode mode) => mode == OverlayMode.Hunter ? Strings.OverlayHunter : Strings.OverlayGatherer;

    /// <summary>Called when the player has moved or resized the window.</summary>
    public void Remember(PixelPoint position, Size size) =>
        _service.Remember(_key, saved => saved with { X = position.X, Y = position.Y, Width = Math.Round(size.Width), Height = Math.Round(size.Height) });

    /// <summary>Called when the map's size changes.</summary>
    public void Resize(Size size)
    {
        double shape = size.Width / Math.Max(size.Height, 1);
        if (size is { Width: > 0, Height: > 0 } && Math.Abs((shape / _shape) - 1) > 0.15)
        {
            // Hunter mode does not need the shape, but the player can switch modes.
            _shape = shape;
            Refresh();
            Fit();
        }
        else
        {
            Fit();
        }
    }

    public void OnClickThrough() => NotifyAllChanged();

    /// <summary>Called when the player opens the menu for a system.</summary>
    public void Aim(SystemId system)
    {
        _aim = system;
        NotifyAllChanged();
    }

    /// <summary>The tooltip with everything known about a system on this map. Null if the pointer is not on a system.</summary>
    /// <param name="index">The system's index in the map's scene.</param>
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

        // Dangers are only tracked while there is a route.
        if (_travel.RouteOf(_key.Length > 0 ? _key : null).Jumps > 0 && TravelText.Of(_travel.Routes.Dangers.Of(system)) is { } danger)
        {
            lines.Add(danger);
        }

        // The latest report about the system, if the map still shows it.
        if (_situation.Marks.Hostiles.Any(mark => mark.System == system)
            && _live.Intel.Reports.Where(report => report.Places.Any(place => place.System == system) && report.Time <= _situation.Moment).MaxBy(report => report.Time) is { } report)
        {
            lines.AddRange(report.Messages.Select(message => $"{WorldText.Eve(message.Time)} {message.Sender}: {message.Text}"));
        }

        lines.AddRange(_travel.Routes.Connections(system, _maps, _live.Now, Who?.Name).Select(way => $"{way.Label} {way.Text}"));
        return string.Join('\n', lines);
    }

    public void Dispose()
    {
        _live.CharactersChanged -= Refresh;
        _live.StatusChanged -= NotifyAllChanged;
        _situation.MarksChanged -= ShowMarks;
        _situation.RewindChanged -= NotifyAllChanged;
        _travel.Changed -= OnTravelChanged;
        _world.StatusChanged -= NotifyAllChanged;
        _world.Changed -= OnWorldChanged;
        _maps.ThemeChanged -= NotifyAllChanged;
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
        var needs = IsHunter ? _calculator.Needs(LookOfHunter) : WorldParts.None;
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
        ShowValue();
        ShowMarks();
        ShowRoute();
        NotifyAllChanged();
    }

    /// <summary>
    /// Cuts out another part of the map if the character's location or the options call for it. Within the same region the map stays and only the character moves.
    /// </summary>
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

            // This also leaves out systems that are not on the map, such as those in regions that nobody can visit.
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
            // Return to the character, in case the player had moved the map.
            Fit();
        }
    }

    /// <summary>The systems that can be shown together close up. A gate can lead right across the map, in which case the system behind it is shown as a label.</summary>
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

    private void ShowValue()
    {
        if (Navigator is not { } navigator)
        {
            return;
        }

        var before = navigator.MapValues;
        var all = IsHunter ? _calculator.Make(LookOfHunter, MapValues.Security)
            : new MapValues(ValueKind.Distance, [.. _near.OrderBy(near => near.Key.Value).Select(near => new SystemValue(
                near.Key, near.Value.ToString(CultureInfo.InvariantCulture), ValueColours.Of(ValueKind.Distance, (double)near.Value / Look.Jumps), _maps.Place(near.Key)))], [], []);

        // Keep only the values on this map. Otherwise a picture would be made for every value.
        ImmutableArray<SystemValue> values = [.. all.Values.Where(value => navigator.Scene.IndexOf(value.System) >= 0)];
        ImmutableArray<BackgroundMark> background = [.. all.Background.Where(mark => navigator.Scene.IndexOf(mark.System) >= 0)];
        var made = new MapValues(all.Kind, before.Values.SequenceEqual(values) ? before.Values : values, [], before.Background.SequenceEqual(background) ? before.Background : background);
        navigator.MapValues = made == before ? before : made;
    }

    private void ShowMarks()
    {
        if (Navigator is { } navigator)
        {
            // This overlay's character is the active one here, whoever is active on the main map. Their name is already in the title, and would often be cut off on a small map.
            var marks = _situation.Marks;
            string name = _settings.Current.Layers.CharacterNames ? Who?.Name ?? "" : "";
            ImmutableArray<CharacterMark> characters = [.. marks.Characters.Select(mark => mark.System == _place && mark.Name == name ? mark with { IsActive = true, Name = "" } : mark with { IsActive = false })];
            marks = marks with { Characters = navigator.Live.Characters.SequenceEqual(characters) ? navigator.Live.Characters : characters };
            navigator.Live = marks == navigator.Live ? navigator.Live : marks;
        }
    }

    private void ShowRoute()
    {
        // The overlay of the active character has no character of its own, and neither has the route it shows.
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

    /// <summary>Names the start of a route that begins somewhere else. Such a route is only a plan, and dangers ahead on it are not ahead of the ship.</summary>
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
            ShowValue();
            NotifyAllChanged();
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

    // All of these properties are computed when they are read.
    private void NotifyAllChanged()
    {
        OnPropertyChanged(string.Empty);
        SetDestinationCommand.NotifyCanExecuteChanged();
        AddWaypointCommand.NotifyCanExecuteChanged();
    }

    /// <summary>Everything that a map was made for. The map is recreated when any of it changes.</summary>
    private sealed record MapKey(OverlayMode Mode, int Place, int Jumps, double Shape, NameLanguage Language, float TextSize, MapOptions Options, ImmutableArray<JumpBridge> Bridges);
}
