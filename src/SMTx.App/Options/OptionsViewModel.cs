using CommunityToolkit.Mvvm.ComponentModel;
using SMTx.App.Panels;
using SMTx.App.Resources;

namespace SMTx.App.Options;

/// <summary>One tab of the options.</summary>
/// <param name="Icon">SVG path data in a 24 by 24 box.</param>
public sealed record OptionsTab(string Id, string Name, string Icon);

/// <summary>All options, with a tab for each subject. Like panels, pages are created when first needed.</summary>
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

    /// <summary>Raised when the options should come into view, even if they are already open.</summary>
    public event Action? Requested;

    public string Title { get; } = $"{Strings.Options} - {Strings.AppName}";

    public IReadOnlyList<OptionsTab> Tabs { get; }

    public OptionsTab Selected
    {
        get;
        set
        {
            // A list box sets null while its items change. That is not a choice by the player.
            if (value is not null && value != field)
            {
                field = value;
                OnPropertyChanged();
                OnPropertyChanged(nameof(Page));
            }
        }
    }

    public PanelViewModel Page => Find(Selected.Id)!;

    /// <summary>Whether the player has the options open.</summary>
    public bool IsOpen { get; private set; }

    /// <summary>The options for one subject. Null if this device does not have them.</summary>
    public PanelViewModel? Find(string id) => _pages.Find(id)?.Content;

    /// <param name="id">The tab to show. Null for the last one shown.</param>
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
