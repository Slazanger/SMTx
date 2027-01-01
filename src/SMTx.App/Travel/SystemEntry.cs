using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SMTx.App.Maps;
using SMTx.App.Resources;
using SMTx.App.World;
using SMTx.Core.Maps;

namespace SMTx.App.Travel;

public sealed record SystemMatch(SystemId System, string Name, string Place);

/// <summary>A box for choosing one system. The player types part of its name and picks a match, or uses the system selected on the map.</summary>
public sealed partial class SystemEntry : ObservableObject
{
    private const int MaxMatches = 6, MaxPlaces = 30;

    private readonly MapWorkspace _maps;
    private readonly Navigation _navigation;
    private readonly Func<SystemId?> _get;
    private readonly Action<SystemId?> _set;
    private SystemId? _shown;
    private bool _isTyping = true;

    public SystemEntry(MapWorkspace maps, Navigation navigation, string label, Func<SystemId?> get, Action<SystemId?> set)
    {
        (_maps, _navigation, Label, _get, _set) = (maps, navigation, label, get, set);
        Refresh();
    }

    public string Label { get; }

    [ObservableProperty]
    public partial string Text { get; set; } = "";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasMatches), nameof(HasNoResults))]
    public partial IReadOnlyList<SystemMatch> Matches { get; private set; } = [];

    [ObservableProperty]
    public partial SystemMatch? Chosen { get; set; }

    public bool HasMatches => Matches.Count > 0;

    public bool HasNoResults => Matches.Count == 0 && Text.Trim().Length > 0 && Text != NameOfShown;

    /// <summary>The system's security and region. Null without one.</summary>
    public SystemLook? Look => _shown is { } system ? _maps.LookOf(system) : null;

    /// <summary>Describes what <see cref="TakeSelectedCommand"/> would do.</summary>
    public string SelectedText => _navigation.Selected is { } system ? Strings.Format(Strings.JumpUseSelected, _maps.Name(system)) : Strings.AddStopNothing;

    private bool HasSelected => _navigation.Selected is { } system && _maps.Data.Find(system) is not null;

    private string NameOfShown => _shown is { } system ? _maps.Name(system) : "";

    /// <summary>Accepts the chosen match. An empty box clears the system.</summary>
    public void Take()
    {
        if (Chosen is { } chosen)
        {
            Set(chosen.System);
        }
        else if (Text.Trim().Length == 0)
        {
            Set(null);
        }
    }

    public void Move(int steps)
    {
        if (HasMatches)
        {
            int at = Chosen is null ? -1 : Matches.ToList().IndexOf(Chosen);
            Chosen = Matches[Math.Clamp(at + steps, 0, Matches.Count - 1)];
        }
    }

    /// <summary>Discards the typed text and shows the system again.</summary>
    public void Revert()
    {
        _isTyping = false;
        Text = NameOfShown;
        _isTyping = true;
        (Matches, Chosen) = ([], null);
        OnPropertyChanged(nameof(HasNoResults));
    }

    /// <summary>Shows the system if it has changed. Otherwise the player's typing is left alone.</summary>
    internal void Refresh()
    {
        if (_get() != _shown)
        {
            _shown = _get();
            Revert();
            OnPropertyChanged(nameof(Look));
        }
    }

    internal void NotifySelectedChanged()
    {
        OnPropertyChanged(nameof(SelectedText));
        TakeSelectedCommand.NotifyCanExecuteChanged();
    }

    [RelayCommand(CanExecute = nameof(HasSelected))]
    private void TakeSelected() => Set(_navigation.Selected);

    partial void OnTextChanged(string value)
    {
        if (_isTyping)
        {
            Matches = [.. _maps.Search.Find(value, MaxPlaces).Where(place => place.Kind == PlaceKind.System).Take(MaxMatches).Select(place => new SystemId(place.Id)).Select(system => new SystemMatch(system, _maps.Name(system), _maps.Place(system)))];
            Chosen = HasMatches ? Matches[0] : null;
            OnPropertyChanged(nameof(HasNoResults));
        }
    }

    private void Set(SystemId? system)
    {
        _set(system);
        Refresh();
        Revert(); // even if the system has not changed
    }
}
