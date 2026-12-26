using CommunityToolkit.Mvvm.ComponentModel;
using SMTx.App.Panels;
using SMTx.App.Resources;

namespace SMTx.App.Options;

/// <summary>One subject of the options.</summary>
/// <param name="Icon">SVG path data in a box of 24 by 24.</param>
public sealed record OptionsTab(string Id, string Name, string Icon);

/// <summary>All options, with a tab for each subject. Like panels, a page is made when it is first needed.</summary>
public sealed class OptionsViewModel : ObservableObject, ISideWindow, IDisposable
{
    private readonly PanelSet _pages;
    private readonly Navigation _navigation;

    public OptionsViewModel(PanelSet pages, Navigation navigation)
    {
        (_pages, _navigation) = (pages, navigation);
        Tabs = [.. pages.Available.Select(page => new OptionsTab(page.Id, page.Name(), page.Icon))];
        Selected = Tabs[0];
        navigation.OptionsRequested += Open;
    }

    /// <summary>The options should come into view, also if they already are somewhere.</summary>
    public event Action? Requested;

    public string Title { get; } = $"{Strings.Options} - {Strings.AppName}";

    public IReadOnlyList<OptionsTab> Tabs { get; }

    public OptionsTab Selected
    {
        get;
        set
        {
            // A list box sets null while its items change. That is not a choice.
            if (value is not null && value != field)
            {
                field = value;
                OnPropertyChanged();
                OnPropertyChanged(nameof(Page));
            }
        }
    }

    public PanelViewModel Page => Find(Selected.Id)!;

    /// <summary>The player has them open.</summary>
    public bool IsOpen { get; private set; }

    /// <summary>The options of one subject, or null if this device does not have them.</summary>
    public PanelViewModel? Find(string id) => _pages.Find(id)?.Content;

    /// <param name="id">The tab to show. Null for the one that was shown last.</param>
    public void Open(string? id)
    {
        Selected = Tabs.FirstOrDefault(tab => tab.Id == id) ?? Selected;
        IsOpen = true;
        Requested?.Invoke();
    }

    public void Close() => IsOpen = false;

    public void Dispose()
    {
        _navigation.OptionsRequested -= Open;
        _pages.Dispose();
    }
}
