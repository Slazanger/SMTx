using SMTx.App.Panels;
using SMTx.App.Resources;

namespace SMTx.App.Travel;

/// <summary>Which wormholes and jump bridges the maps show.</summary>
public sealed class ConnectionOptionsViewModel : PanelViewModel
{
    public const string PanelId = "connections";

    private readonly RouteService _routes;

    public ConnectionOptionsViewModel(string id, RouteService routes)
        : base(id)
    {
        _routes = routes;
        routes.Changed += Refresh;
        OnDispose(() => routes.Changed -= Refresh);
    }

    public static PanelInfo Info(RouteService routes) => new(
        PanelId, () => Strings.PanelConnections, Icons.Connections, id => new ConnectionOptionsViewModel(id, routes));

    public bool ShowBridges
    {
        get => _routes.Settings.ShowBridges;
        set => _routes.ChangeSettings(s => s with { ShowBridges = value });
    }

    public bool AnimateBridges
    {
        get => _routes.Settings.AnimateBridges;
        set => _routes.ChangeSettings(s => s with { AnimateBridges = value });
    }

    public bool ShowHoles
    {
        get => _routes.Settings.ShowHoles;
        set => _routes.ChangeSettings(s => s with { ShowHoles = value });
    }

    private void Refresh() => OnPropertyChanged(string.Empty);
}
