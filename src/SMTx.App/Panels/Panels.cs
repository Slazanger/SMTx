using CommunityToolkit.Mvvm.ComponentModel;
using SMTx.App.Resources;

namespace SMTx.App.Panels;

/// <summary>What a panel cannot do without. A layout leaves out panels that need something the device does not have.</summary>
[Flags]
public enum Capabilities
{
    None = 0,

    /// <summary>EVE's log files, which only exist on the computer it runs on.</summary>
    ClientLogs = 1,

    /// <summary>Windows above the game.</summary>
    Overlays = 2,

    /// <summary>Panels that the player can move, and windows beside the main one.</summary>
    Docking = 4,
}

/// <summary>What a panel says about itself. Never where it is placed: that is up to the layout (decision 0003).</summary>
/// <param name="Id">Saved in layouts, so it must never change.</param>
/// <param name="Icon">SVG path data in a box of 24 by 24.</param>
/// <param name="IsMain">Wants the largest place, such as a map.</param>
/// <param name="CanHaveSeveral">The player can open more than one. The others have "-2", "-3" after the ID.</param>
public sealed record PanelInfo(
    string Id,
    Func<string> Name,
    string Icon,
    Func<string, PanelViewModel> Create,
    Capabilities Needs = Capabilities.None,
    bool SuitsSmallScreen = true,
    bool IsMain = false,
    bool CanHaveSeveral = false);

/// <summary>The base of every panel's view model.</summary>
public abstract class PanelViewModel(string id) : ObservableObject, IDisposable
{
    private Action? _release;
    private IDisposable? _lease;
    private int _places;

    public string Id { get; } = id;

    /// <summary>What it shows now, for its tab. Null for the name of the panel.</summary>
    public virtual string? TabName => null;

    /// <summary>The player can see it. Data from the internet is only asked for then.</summary>
    public bool IsShown => _places > 0;

    /// <summary>It came into view somewhere, or left. A panel that is moved is in two places for a moment.</summary>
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

    /// <summary>What to undo when the panel is no longer used: above all, handlers of events of the map, settings and navigation, which live on.</summary>
    protected void OnDispose(Action release) => _release += release;

    /// <summary>A name with how much there is. Without the number while nobody sees the panel, because then it is not kept up to date.</summary>
    protected string? Counted(string name, int count, int most = int.MaxValue) =>
        !IsShown || count == 0 ? null : $"{name} ({count.ToString(Strings.Culture)}{(count >= most ? "+" : "")})";

    /// <summary>Asks for the data the panel needs. It is let go when nobody sees the panel any more.</summary>
    protected virtual IDisposable? Lease() => null;

    protected virtual void OnShown()
    {
    }

    /// <summary>Nobody sees it any more.</summary>
    protected virtual void OnHidden()
    {
    }

    /// <summary>What it needs has changed.</summary>
    protected void RenewLease()
    {
        if (IsShown)
        {
            // The new one first, so that what both need is not stopped in between.
            var lease = Lease();
            _lease?.Dispose();
            _lease = lease;
        }
    }
}

/// <summary>A panel in use.</summary>
/// <param name="Id">The ID of this one, such as "map-2".</param>
public sealed record Panel(string Id, string Name, PanelInfo Info, PanelViewModel Content)
{
    /// <summary>What its tab says.</summary>
    public string Title => Content.TabName ?? Name;
}

/// <summary>All panels this device can show. Each is made when it is first needed and then kept, so closing one loses nothing.</summary>
public sealed class PanelSet : IDisposable
{
    private readonly Dictionary<string, Panel> _made = [];

    /// <param name="onlySmall">Leaves out what does not suit a small screen.</param>
    public PanelSet(IEnumerable<PanelInfo> panels, Capabilities device, bool onlySmall = false) =>
        Available = [.. panels.Where(panel => (panel.Needs & ~device) == 0 && (panel.SuitsSmallScreen || !onlySmall))];

    public IReadOnlyList<PanelInfo> Available { get; }

    /// <summary>The tab of a panel says something else now.</summary>
    public event Action<Panel>? TitleChanged;

    /// <summary>The panel with an ID, or null if this device or version does not have it.</summary>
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

    /// <summary>What is known about a panel without making it. Null if this device or version does not have it.</summary>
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

    /// <summary>An ID for one more panel of a kind.</summary>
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
