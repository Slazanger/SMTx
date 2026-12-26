using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SkiaSharp;
using SMTx.App.Alerts;
using SMTx.App.Live;
using SMTx.App.Maps;
using SMTx.App.Panels;
using SMTx.App.Resources;
using SMTx.App.Settings;
using SMTx.App.World;
using SMTx.Core.Characters;
using SMTx.Core.Organisations;
using SMTx.Core.Scans;

namespace SMTx.App.Scans;

/// <summary>Who is in a system, from a copied list of pilots, and what flies there, from a copied directional scan.</summary>
public sealed partial class PilotsViewModel : PanelViewModel
{
    public const string PanelId = "local";

    private const int MostGroups = 30, MostPilots = 300, MostOthers = 12, MostCorporations = 4;
    private static readonly SKColor Plain = new(0xFF8A95A3);

    private readonly ScanService _scans;
    private readonly WorldData _world;
    private readonly Situation _situation;
    private readonly MapWorkspace _maps;
    private readonly SettingsService _settings;
    private readonly PilotText _text;

    // The alliance or corporation whose pilots are listed. Null for all.
    private long? _only;
    private CharacterId? _open;
    private DateTimeOffset? _shown;

    public PilotsViewModel(string id, ScanService scans, LiveData live, WorldData world, Situation situation, MapWorkspace maps, SettingsService settings, ISystemServices services)
        : base(id)
    {
        (_scans, _world, _situation, _maps, _settings, _text) = (scans, world, situation, maps, settings, new PilotText(scans, world, maps, services));
        scans.Changed += Refresh;
        world.Changed += OnWorldChanged;
        situation.StandingsChanged += Refresh;
        live.CharactersChanged += Refresh;
        OnDispose(() =>
        {
            scans.Changed -= Refresh;
            world.Changed -= OnWorldChanged;
            situation.StandingsChanged -= Refresh;
            live.CharactersChanged -= Refresh;
        });

        void OnWorldChanged(WorldParts parts)
        {
            if (parts.HasFlag(WorldParts.Names))
            {
                Refresh();
            }
        }
    }

    public static PanelInfo Info(ScanService scans, LiveData live, WorldData world, Situation situation, MapWorkspace maps, SettingsService settings, ISystemServices services) => new(
        PanelId, () => Strings.PanelLocal, Icons.Local, id => new PilotsViewModel(id, scans, live, world, situation, maps, settings, services));

    [ObservableProperty]
    public partial string? News { get; private set; }

    [ObservableProperty]
    public partial bool IsEmpty { get; private set; } = true;

    /// <summary>Null without a scan.</summary>
    [ObservableProperty]
    public partial string? ScanTitle { get; private set; }

    /// <summary>The ships by class.</summary>
    [ObservableProperty]
    public partial IReadOnlyList<Row> Ships { get; private set; } = [];

    /// <summary>What else is there.</summary>
    [ObservableProperty]
    public partial string? Others { get; private set; }

    /// <summary>Null without a list.</summary>
    [ObservableProperty]
    public partial string? PilotsTitle { get; private set; }

    /// <summary>Whose standings these are. Null if there is only one character.</summary>
    [ObservableProperty]
    public partial string? Whose { get; private set; }

    [ObservableProperty]
    public partial IReadOnlyList<Row> Groups { get; private set; } = [];

    [ObservableProperty]
    public partial IReadOnlyList<PilotItem> Pilots { get; private set; } = [];

    /// <summary>Pilots that are left out of the list. Null if there are none.</summary>
    [ObservableProperty]
    public partial string? Hidden { get; private set; }

    /// <summary>Names that EVE does not know.</summary>
    [ObservableProperty]
    public partial string? Unknown { get; private set; }

    /// <summary>Only one alliance or corporation is listed. Null for all of them.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasFilter))]
    public partial string? Filter { get; private set; }

    public bool HasFilter => Filter is not null;

    /// <summary>Null if there is nobody left to ask about.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanLookUp))]
    public partial string? LookUpText { get; private set; }

    public bool CanLookUp => LookUpText is not null && !IsLooking;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanLookUp))]
    public partial bool IsLooking { get; private set; }

    public IReadOnlyList<Choice<PilotOrder>> Orders { get; } =
        [new(PilotOrder.Threat, Strings.OrderThreat), new(PilotOrder.Name, Strings.OrderName), new(PilotOrder.Corporation, Strings.OrderCorporation), new(PilotOrder.Alliance, Strings.OrderAlliance)];

    // A list gives null for a moment while it is made anew.
    public Choice<PilotOrder>? Order
    {
        get => Orders.First(order => order.Value == Settings.Order);
        set
        {
            if (value is not null)
            {
                Change(Settings with { Order = value.Value });
            }
        }
    }

    public bool ShowFriends
    {
        get => Settings.ShowFriends;
        set => Change(Settings with { ShowFriends = value });
    }

    private LocalSettings Settings => _settings.Current.Local ?? new();

    protected override void OnShown() => Refresh();

    protected override IDisposable? Lease() => _world.Use(WorldParts.Standings);

    [RelayCommand]
    private Task Paste() => _scans.PasteAsync();

    [RelayCommand]
    private Task LookUp() => _scans.LookUpAsync();

    [RelayCommand]
    private void Stop() => _scans.StopLooking();

    [RelayCommand]
    private void ShowAll()
    {
        _only = null;
        Refresh();
    }

    private void Change(LocalSettings changed)
    {
        if (changed != Settings)
        {
            _settings.Change(s => s with { Local = changed });
            OnPropertyChanged(nameof(Order));
            OnPropertyChanged(nameof(ShowFriends));
            Refresh();
        }
    }

    private void Refresh()
    {
        // Names cost requests, so nothing is looked up for a panel that nobody sees.
        if (!IsShown)
        {
            return;
        }

        if (_shown != _scans.Local?.Time)
        {
            (_shown, _only, _open) = (_scans.Local?.Time, null, null);
        }

        News = _scans.IsSearching ? Strings.PilotsSearching : _scans.Pilots.Problem ?? _scans.News;
        IsLooking = _scans.IsLooking;
        IsEmpty = _scans.Scan is null && _scans.Local is null;
        ShowScan();
        ShowPilots();
    }

    private void ShowScan()
    {
        if (_scans.Scan is not { } scan)
        {
            (ScanTitle, Ships, Others) = (null, [], null);
            return;
        }

        ScanTitle = $"{Strings.Format(Strings.ScanTitle, scan.ShipCount)} · {WorldText.Eve(_scans.ScanTime)}";
        Ships =
        [
            .. scan.Ships.GroupBy(ship => ship.Ship.Class).OrderByDescending(group => group.Sum(ship => ship.Count)).Select(group => new Row(
                $"{group.Sum(ship => ship.Count)} × {group.Key.In(_maps.Language)}", string.Join(" · ", group.Select(ship => $"{ship.Count} {ship.Ship.Name.In(_maps.Language)}")), Plain, new RelayCommand(() => { }),
                group.Sum(ship => ship.Near) is > 0 and int near ? Strings.Format(Strings.ScanNear, near) : null)),
        ];
        string[] others =
        [
            .. scan.Capsules > 0 ? [$"{scan.Capsules} {Strings.Pod}"] : Array.Empty<string>(),
            .. scan.Others.Take(MostOthers).Select(thing => $"{thing.Count} {thing.Type}"),
            .. scan.Others.Length > MostOthers ? ["…"] : Array.Empty<string>(),
        ];
        Others = others.Length > 0 ? Strings.Format(Strings.ScanOthers, string.Join(" · ", others)) : null;
    }

    private void ShowPilots()
    {
        if (_scans.Local is not { } pasted)
        {
            (PilotsTitle, Groups, Pilots, Hidden, Unknown, Filter, LookUpText) = (null, [], [], null, null, null, null);
            return;
        }

        var all = pasted.Found?.Pilots ?? [];
        PilotsTitle = $"{Strings.Format(Strings.PilotsTitle, pasted.Names.Length)} · {WorldText.Eve(pasted.Time)}";
        Whose = WorldText.Whose(_situation, _scans.Judge);
        Groups = [.. all.GroupBy(KeyOf).OrderByDescending(group => group.Count()).Take(MostGroups).Select(Make)];
        Filter = _only is { } only ? _text.NameOf(only) : null;

        // Whoever asks for one group wants to see it, friends or not.
        var listed = all.Where(pilot => _only is { } group ? KeyOf(pilot) == group : ShowFriends || !_scans.IsFriend(pilot)).ToList();
        Pilots = [.. Sorted(listed).Take(MostPilots).Select(pilot => _text.Make(pilot, _open == pilot.Id, () => Toggle(pilot.Id)))];
        int friends = _only is null ? all.Length - listed.Count : 0;
        Hidden = friends > 0 ? Strings.Format(Strings.PilotsHidden, friends) : null;
        Unknown = pasted.Found is { Unknown: { IsEmpty: false } unknown } ? Strings.Format(Strings.PilotsUnknown, string.Join(", ", unknown)) : null;
        int left = _scans.ToLookUp.Length, now = Math.Min(left, ScanService.MostRecords);
        LookUpText = left == 0 ? null : left > now ? Strings.Format(Strings.PilotsLookUpSome, now, left) : Strings.Format(Strings.PilotsLookUp, left);
    }

    private IEnumerable<Pilot> Sorted(IEnumerable<Pilot> pilots)
    {
        var names = StringComparer.Create(Strings.Culture ?? System.Globalization.CultureInfo.InvariantCulture, ignoreCase: true);
        return (Settings.Order switch
        {
            // Those that nobody asked about come last.
            PilotOrder.Threat => pilots.OrderByDescending(pilot => _scans.RecordOf(pilot.Id)?.Threat ?? -1),
            PilotOrder.Corporation => pilots.OrderBy(pilot => _text.NameOf(pilot.Affiliation.Corporation.Value), names),
            PilotOrder.Alliance => pilots.OrderBy(pilot => pilot.Affiliation.Alliance is null).ThenBy(pilot => pilot.Affiliation.Alliance is { } alliance ? _text.NameOf(alliance.Value) : "", names),
            _ => pilots.OrderBy(pilot => pilot.Name, names),
        }).ThenBy(pilot => pilot.Name, names);
    }

    private void Toggle(CharacterId pilot)
    {
        _open = _open == pilot ? null : pilot;
        Refresh();
    }

    private static long KeyOf(Pilot pilot) => pilot.Affiliation.Alliance?.Value ?? pilot.Affiliation.Corporation.Value;

    private Row Make(IGrouping<long, Pilot> group)
    {
        var first = group.First();
        var level = _scans.StandingOf(first);
        var corporations = first.Affiliation.Alliance is null ? [] : group.GroupBy(pilot => pilot.Affiliation.Corporation).OrderByDescending(corporation => corporation.Count()).ToList();
        string text = string.Join(" · ", corporations.Take(MostCorporations).Select(corporation => $"{corporation.Count()} {_text.NameOf(corporation.Key.Value)}").Concat(corporations.Count > MostCorporations ? ["…"] : []));
        return new Row($"{group.Count()} × {_text.NameOf(group.Key)}", text, PilotText.ColourOf(level), new RelayCommand(() =>
        {
            _only = _only == group.Key ? null : group.Key;
            Refresh();
        }), level == StandingLevel.Neutral ? null : WorldText.Of(level));
    }
}
