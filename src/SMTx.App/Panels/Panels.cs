using CommunityToolkit.Mvvm.ComponentModel;
using SMTx.App.Resources;

namespace SMTx.App.Panels;

/// <summary>Device capabilities that a panel depends on. A layout leaves out panels whose needs the device cannot meet.</summary>
[Flags]
public enum Capabilities
{
    None = 0,

    /// <summary>EVE's log files, which only exist on the computer that EVE runs on.</summary>
    ClientLogs = 1,

    /// <summary>Windows above the game.</summary>
    Overlays = 2,

    /// <summary>Panels that the player can move, and separate windows beside the main one.</summary>
    Docking = 4,
}

/// <summary>A panel's description of itself. It never says where the panel is placed: that is up to the layout (decision 0003).</summary>
/// <param name="Id">Saved in layouts, so it must never change.</param>
/// <param name="Icon">SVG path data in a 24 by 24 box.</param>
/// <param name="IsMain">Whether the panel needs the largest area, as a map does.</param>
/// <param name="CanHaveSeveral">Whether the player can open more than one. The additional ones have "-2", "-3" after the ID.</param>
public sealed record PanelInfo(
    string Id,
    Func<string> Name,
    string Icon,
    Func<string, PanelViewModel> Create,
    Capabilities Needs = Capabilities.None,
    bool SuitsSmallScreen = true,
    bool IsMain = false,
    bool CanHaveSeveral = false);

/// <summary>The base class of every panel's view model.</summary>
public abstract class PanelViewModel(string id) : ObservableObject, IDisposable
{
    private Action? _release;
    private IDisposable? _lease;
    private int _places;

    public string Id { get; } = id;

    /// <summary>A tab name for what the panel currently shows. Null to use the panel's name.</summary>
    public virtual string? TabName => null;

    /// <summary>Whether the player can see the panel. Data from the internet is only requested while they can.</summary>
    public bool IsShown => _places > 0;

    /// <summary>Called when the panel comes into view somewhere or leaves it. A panel that is being moved is briefly in two places.</summary>
    public void Appear(bool isThere)
    {
        bool before = IsShown;
        _places += isThere ? 1 : -1;
        if (IsShown == before)
        {
            return;
        }

        _lease?.Dispose();
        _lease = null;
        if (IsShown)
        {
            _lease = Lease();
            OnShown();
        }
        else
        {
            OnHidden();
        }

        OnPropertyChanged(nameof(TabName));
    }

    public void Dispose()
    {
        _lease?.Dispose();
        _lease = null;
        _release?.Invoke();
        _release = null;
        GC.SuppressFinalize(this);
    }

    /// <summary>
    /// Registers clean-up for when the panel is no longer used: above all, removing event handlers from the map, settings and navigation, which outlive it.
    /// </summary>
    protected void OnDispose(Action release) => _release += release;

    /// <summary>A name with a count. The count is left out while the panel is hidden, because it is not kept up to date then.</summary>
    protected string? Counted(string name, int count, int most = int.MaxValue) =>
        !IsShown || count == 0 ? null : $"{name} ({count.ToString(Strings.Culture)}{(count >= most ? "+" : "")})";

    /// <summary>Requests the data that the panel needs. The lease is released when the panel is no longer visible.</summary>
    protected virtual IDisposable? Lease() => null;

    protected virtual void OnShown()
    {
    }

    /// <summary>Called when the panel is no longer visible.</summary>
    protected virtual void OnHidden()
    {
    }

    /// <summary>Call this when the data that the panel needs has changed.</summary>
    protected void RenewLease()
    {
        if (IsShown)
        {
            // Take the new lease first, so that data needed by both is not stopped in between.
            var lease = Lease();
            _lease?.Dispose();
            _lease = lease;
        }
    }
}

/// <summary>A panel in use.</summary>
/// <param name="Id">The ID of this instance, such as "map-2".</param>
public sealed record Panel(string Id, string Name, PanelInfo Info, PanelViewModel Content)
{
    /// <summary>The text on the panel's tab.</summary>
    public string Title => Content.TabName ?? Name;
}

/// <summary>All panels that this device can show. Each is created when first needed and then kept, so closing one loses nothing.</summary>
public sealed class PanelSet : IDisposable
{
    private readonly Dictionary<string, Panel> _made = [];

    /// <param name="onlySmall">Leaves out panels that do not suit a small screen.</param>
    public PanelSet(IEnumerable<PanelInfo> panels, Capabilities device, bool onlySmall = false) =>
        Available = [.. panels.Where(panel => (panel.Needs & ~device) == 0 && (panel.SuitsSmallScreen || !onlySmall))];

    public IReadOnlyList<PanelInfo> Available { get; }

    /// <summary>Raised when the title on a panel's tab changes.</summary>
    public event Action<Panel>? TitleChanged;

    /// <summary>The panel with this ID. Null if this device or version does not have it.</summary>
    public Panel? Find(string id)
    {
        if (_made.TryGetValue(id, out var made))
        {
            return made;
        }

        if (Describe(id) is not var (info, name))
        {
            return null;
        }

        var panel = _made[id] = new Panel(id, name, info, info.Create(id));
        panel.Content.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(PanelViewModel.TabName))
            {
                TitleChanged?.Invoke(panel);
            }
        };
        return panel;
    }

    /// <summary>A panel's description and name, without creating the panel. Null if this device or version does not have it.</summary>
    public (PanelInfo Info, string Name)? Describe(string id)
    {
        int dash = id.LastIndexOf('-');
        int number = 1;
        string kind = id;
        if (dash > 0 && int.TryParse(id.AsSpan(dash + 1), out number))
        {
            kind = id[..dash];
        }

        var info = Available.FirstOrDefault(panel => panel.Id == kind);
        if (info is null || (kind != id && (!info.CanHaveSeveral || number < 2)))
        {
            return null;
        }

        return (info, kind == id ? info.Name() : $"{info.Name()} {number}");
    }

    public void Dispose()
    {
        foreach (var panel in _made.Values)
        {
            panel.Content.Dispose();
        }
    }

    /// <summary>An unused ID for another panel of the same kind.</summary>
    public static string NextId(string kind, IReadOnlySet<string> taken)
    {
        if (!taken.Contains(kind))
        {
            return kind;
        }

        int number = 2;
        while (taken.Contains($"{kind}-{number}"))
        {
            number++;
        }

        return $"{kind}-{number}";
    }
}
