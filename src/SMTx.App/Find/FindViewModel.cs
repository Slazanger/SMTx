using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SMTx.App.Maps;
using SMTx.App.Panels;
using SMTx.App.Resources;
using SMTx.Core.Maps;

namespace SMTx.App.Find;

/// <summary>An action that the player can run by typing its name.</summary>
public sealed record AppCommand(string Name, Action Run);

public sealed record FindResult(string Name, string Detail, string Icon, Action Run);

/// <summary>One box for finding a system, constellation or region, or for running a command.</summary>
/// <param name="commands">The commands currently available. They change with the selected system and the player's own lenses.</param>
public sealed partial class FindViewModel(MapWorkspace maps, Navigation navigation, Func<IEnumerable<AppCommand>> commands) : ObservableObject
{
    private const int MaxResults = 30;

    [ObservableProperty]
    public partial bool IsOpen { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasNoResults))]
    public partial string Text { get; set; } = "";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasNoResults))]
    public partial IReadOnlyList<FindResult> Results { get; private set; } = [];

    [ObservableProperty]
    public partial FindResult? Chosen { get; set; }

    public bool HasNoResults => Results.Count == 0 && Text.Trim().Length > 0;

    [RelayCommand]
    public void Open()
    {
        Text = "";
        Search();
        IsOpen = true;
    }

    [RelayCommand]
    public void Close() => IsOpen = false;

    /// <summary>Goes to the chosen result.</summary>
    [RelayCommand]
    public void Run()
    {
        if (Chosen is { } chosen)
        {
            IsOpen = false;
            chosen.Run();
        }
    }

    public void Move(int steps)
    {
        if (Results.Count > 0)
        {
            int at = Chosen is null ? -1 : Results.ToList().IndexOf(Chosen);
            Chosen = Results[Math.Clamp(at + steps, 0, Results.Count - 1)];
        }
    }

    partial void OnTextChanged(string value) => Search();

    private void Search()
    {
        string text = Text.Trim();
        var matching = commands().Where(command => command.Name.Contains(text, StringComparison.CurrentCultureIgnoreCase))
            .Select(command => new FindResult(command.Name, Strings.KindCommand, Icons.Command, command.Run));

        // A command typed in full is what the player means, even if places match as well.
        var exact = matching.ToLookup(command => string.Equals(command.Name, text, StringComparison.CurrentCultureIgnoreCase));
        Results = [.. exact[true], .. maps.Search.Find(text, MaxResults).Select(Result), .. exact[false]];
        Chosen = Results.Count > 0 ? Results[0] : null;
    }

    private FindResult Result(Place place)
    {
        var data = maps.Data;
        string name = place.Name.In(maps.Language);
        switch (place.Kind)
        {
            case PlaceKind.System:
                var system = data[new SystemId(place.Id)];
                return new(name, $"{system.Security.ToShortText()}  {Strings.Format(Strings.KindSystem, Text(data[system.Region].Name))}", Icons.System, () => navigation.ShowSystem(system.Id));
            case PlaceKind.Constellation:
                var constellation = data[new ConstellationId(place.Id)];
                return new(name, Strings.Format(Strings.KindConstellation, Text(data[constellation.Region].Name)), Icons.Constellation, () => navigation.ShowConstellation(constellation.Id));
            default:
                return new(name, Strings.KindRegion, Icons.Regions, () => navigation.ShowRegion(new RegionId(place.Id)));
        }

        string Text(LocalizedName region) => region.In(maps.Language);
    }
}
