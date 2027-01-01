using Dock.Model.Core;
using Dock.Model.Mvvm.Controls;
using SMTx.App.Panels;

namespace SMTx.App.Docking;

/// <summary>A panel as the docking library sees it.</summary>
internal interface IPanelDockable : IDockable
{
    Panel Panel { get; }
}

/// <summary>A panel that can go anywhere, and can be folded away at an edge.</summary>
internal sealed class PanelTool : Tool, IPanelDockable
{
    public PanelTool(Panel panel) => (Panel, Id, Title) = (panel, panel.Id, panel.Title);

    public Panel Panel { get; }
}

/// <summary>A panel that belongs in the largest area.</summary>
internal sealed class PanelDocument : Document, IPanelDockable
{
    public PanelDocument(Panel panel) => (Panel, Id, Title) = (panel, panel.Id, panel.Title);

    public Panel Panel { get; }
}
