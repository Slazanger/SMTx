using System.Globalization;
using CommunityToolkit.Mvvm.Input;
using SkiaSharp;
using SMTx.App.Intel;
using SMTx.App.Live;
using SMTx.App.Maps;
using SMTx.App.Panels;
using SMTx.App.Resources;
using SMTx.App.Settings;
using SMTx.Core.Maps;
using SMTx.Map;

namespace SMTx.App.Details;

public sealed record Fact(string Label, string Value);

/// <summary>A system one gate away.</summary>
/// <param name="Region">Only when it is in another region.</param>
public sealed record Neighbour(string Name, string Security, SKColor Colour, SKColor TextColour, string? Region, IRelayCommand Show);

/// <summary>Everything about the selected system.</summary>
public sealed partial class DetailsViewModel : PanelViewModel
{
    private readonly MapWorkspace _maps;
    private readonly LiveData _live;
    private readonly Navigation _navigation;
    private readonly SettingsService _settings;

    public DetailsViewModel(string id, MapWorkspace maps, LiveData live, Navigation navigation, SettingsService settings, SystemActions actions)
        : base(id)
    {
        (_maps, _live, _navigation, _settings, Actions) = (maps, live, navigation, settings, actions);
        navigation.SelectionChanged += OnSelectionChanged;
        settings.Changed += OnSettingsChanged;
        live.IntelChanged += OnIntelChanged;
        OnDispose(() =>
        {
            navigation.SelectionChanged -= OnSelectionChanged;
            settings.Changed -= OnSettingsChanged;
            live.IntelChanged -= OnIntelChanged;
        });

        void OnIntelChanged()
        {
            OnPropertyChanged(nameof(Reports));
            OnPropertyChanged(nameof(HasReports));
        }

        void OnSelectionChanged() => OnPropertyChanged(string.Empty);
        void OnSettingsChanged(AppSettings before) => OnPropertyChanged(nameof(Neighbours));
    }

    public static PanelInfo Info(MapWorkspace maps, LiveData live, Navigation navigation, SettingsService settings, SystemActions actions) => new(
        "details", () => Strings.PanelDetails, Icons.Details, id => new DetailsViewModel(id, maps, live, navigation, settings, actions));

    public SystemActions Actions { get; }

    public bool HasSystem => System is not null;

    public string Name => System is { } system ? Text(system.Name) : "";

    /// <summary>The English name as well when the app shows another language, because chat and other tools use it.</summary>
    public string? OtherName => System is { } system && Name != system.Name.English ? system.Name.English : null;

    public IReadOnlyList<Fact> Facts => System is { } system ? [.. FactsOf(system)] : [];

    public IReadOnlyList<Neighbour> Neighbours => System is not { } system ? [] :
    [
        .. _maps.Data.NeighboursOf(system.Id).Select(other =>
        {
            var colour = MapTheme.Of(other.Security, _settings.Current.MapOptions);
            return new Neighbour(Text(other.Name), other.Security.ToShortText(), colour, MapTheme.TextOn(colour),
                other.Region == system.Region ? null : Text(_maps.Data[other.Region].Name),
                new RelayCommand(() => _navigation.ShowSystem(other.Id)));
        }),
    ];

    /// <summary>What was said about this system in the last hour, the newest first.</summary>
    public IReadOnlyList<Fact> Reports => _navigation.Selected is not { } id ? [] :
    [
        .. _live.Intel.Reports.Where(report => report.Places.Any(place => place.System == id)).Reverse()
            .Select(report => new Fact($"{report.Time.ToLocalTime().ToString("t", Strings.Culture)} · {IntelViewModel.StateOf(report)}", string.Join("\n", report.Messages.Select(message => message.Text)))),
    ];

    public bool HasReports => Reports.Count > 0;

    private SolarSystem? System => _navigation.Selected is { } id ? _maps.Data.Find(id) : null;

    public static string InvasionText(InvasionOutcome outcome) => outcome switch
    {
        InvasionOutcome.EdencomFortress => Strings.InvasionEdencomFortress,
        InvasionOutcome.EdencomMinorVictory => Strings.InvasionEdencomMinorVictory,
        InvasionOutcome.TriglavianMinorVictory => Strings.InvasionTriglavianMinorVictory,
        _ => "",
    };

    [RelayCommand]
    private void ShowRegion() => _navigation.ShowRegion(System!.Region);

    [RelayCommand]
    private void ShowConstellation() => _navigation.ShowConstellation(System!.Constellation);

    private IEnumerable<Fact> FactsOf(SolarSystem system)
    {
        var region = _maps.Data[system.Region];
        yield return new(Strings.Security, Strings.Format(Strings.SecurityValue, system.Security.ToShortText(), system.Security.ToExactText(), system.Security.Class switch
        {
            SecurityClass.High => Strings.SecurityHigh,
            SecurityClass.Low => Strings.SecurityLow,
            _ => Strings.SecurityNull,
        }));
        yield return new(Strings.Constellation, Text(_maps.Data[system.Constellation].Name));
        yield return new(Strings.Region, Text(region.Name));
        if (region.Faction is { } faction)
        {
            yield return new(Strings.Faction, Text(faction));
        }

        yield return new(Strings.Stations, system.NpcStations.ToString(CultureInfo.CurrentCulture));
        yield return new(Strings.Radius, Strings.Format(Strings.RadiusValue, system.RadiusAu));
        if (system.Invasion != InvasionOutcome.None)
        {
            yield return new(Strings.Invasion, InvasionText(system.Invasion));
        }

        string[] also = [.. new[]
        {
            (SystemFeatures.BlueStar, Strings.BlueStar), (SystemFeatures.IceBelt, Strings.IceBelt), (SystemFeatures.JoveObservatory, Strings.JoveObservatory), (SystemFeatures.JoveGate, Strings.JoveGate),
        }.Where(feature => system.Features.HasFlag(feature.Item1)).Select(feature => feature.Item2)];
        if (also.Length > 0)
        {
            yield return new(Strings.AlsoHere, string.Join("\n", also));
        }

        foreach (var point in _maps.Data.PointsOfInterest.Where(point => point.System == system.Id))
        {
            yield return new(point.Kind == PointOfInterestKind.MarketHub ? Strings.MarketHub : Strings.PointOfInterest, Text(point.Description));
        }
    }

    private string Text(LocalizedName name) => name.In(_maps.Language);
}
