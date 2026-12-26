using SMTx.Core.Maps;

namespace SMTx.App;

/// <summary>
/// The one way for panels to move the player somewhere. A panel asks for "show this system"; the maps and the layout do it.
/// The selected system is shared by every panel.
/// </summary>
public sealed class Navigation
{
    public event Action? SelectionChanged;

    public event Action<SystemId>? SystemRequested;

    public event Action<ConstellationId>? ConstellationRequested;

    public event Action<RegionId>? RegionRequested;

    /// <summary>Show this system from far away, with a good part of the map around it.</summary>
    public event Action<SystemId>? UniverseRequested;

    /// <summary>Bring a panel to the front, and open it if it is not open.</summary>
    public event Action<string>? PanelRequested;

    /// <summary>Open the options at this tab, or where they were last.</summary>
    public event Action<string?>? OptionsRequested;

    /// <summary>Open the window of the characters at the page of this one, or where it was last. An empty name is the page for signing in.</summary>
    public event Action<string?>? CharactersRequested;

    public SystemId? Selected { get; private set; }

    public void Select(SystemId? system)
    {
        if (system != Selected)
        {
            Selected = system;
            SelectionChanged?.Invoke();
        }
    }

    public void ShowSystem(SystemId system)
    {
        Select(system);
        SystemRequested?.Invoke(system);
    }

    public void ShowConstellation(ConstellationId constellation) => ConstellationRequested?.Invoke(constellation);

    public void ShowRegion(RegionId region) => RegionRequested?.Invoke(region);

    public void ShowInUniverse(SystemId system)
    {
        Select(system);
        UniverseRequested?.Invoke(system);
    }

    public void ShowPanel(string id) => PanelRequested?.Invoke(id);

    public void ShowOptions(string? id = null) => OptionsRequested?.Invoke(id);

    public void ShowCharacters(string? name = null) => CharactersRequested?.Invoke(name);
}
