using SMTx.Core.Maps;

namespace SMTx.App;

/// <summary>
/// The only way for panels to take the player somewhere. A panel asks to "show this system", and the maps and the layout do it.
/// The selected system is shared by every panel.
/// </summary>
public sealed class Navigation
{
    public event Action? SelectionChanged;

    public event Action<SystemId>? SystemRequested;

    public event Action<ConstellationId>? ConstellationRequested;

    public event Action<RegionId>? RegionRequested;

    /// <summary>Raised to show a system from far away, with a good part of the map around it.</summary>
    public event Action<SystemId>? UniverseRequested;

    /// <summary>Raised to bring a panel to the front, opening it if necessary.</summary>
    public event Action<string>? PanelRequested;

    /// <summary>Raised to open the options at the given tab. Null for the last one shown.</summary>
    public event Action<string?>? OptionsRequested;

    /// <summary>Raised to open the characters window at the given character's page. Null for the last one shown, and an empty name for the sign-in page.</summary>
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
