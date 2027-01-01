using Avalonia.Controls;
using SMTx.App.Resources;

namespace SMTx.App.Docking;

/// <summary>Replaces the docking library's own English menu texts with the app's.</summary>
internal static class DockTexts
{
    public static void Apply(IResourceDictionary resources)
    {
        foreach (var (text, keys) in new (string, string[])[]
        {
            (Strings.DockClose, ["DocumentTabStripItemCloseString", "ToolChromeControlCloseString", "ToolPinItemControlCloseString", "ToolTabStripItemCloseString"]),
            (Strings.DockCloseAll, ["DocumentTabStripItemCloseAllTabsString"]),
            (Strings.DockCloseOthers, ["DocumentTabStripItemCloseOtherTabsString"]),
            (Strings.DockCloseLeft, ["DocumentTabStripItemCloseTabsLeftString"]),
            (Strings.DockCloseRight, ["DocumentTabStripItemCloseTabsRightString"]),
            (Strings.DockCloseAbove, ["DocumentTabStripItemCloseTabsAboveString"]),
            (Strings.DockCloseBelow, ["DocumentTabStripItemCloseTabsBelowString"]),
            (Strings.DockFloat, ["DocumentTabStripItemFloatString", "ToolChromeControlFloatString", "ToolPinItemControlFloatString", "ToolTabStripItemFloatString", "DragPreviewControlFloatString"]),
            (Strings.DockFloatAll, ["DocumentTabStripItemFloatAllString", "ToolTabStripItemFloatAllString"]),
            (Strings.DockBack, ["ToolChromeControlDockString", "ToolTabStripItemDockString", "DragPreviewControlDockString"]),
            (Strings.DockAsTab, ["ToolChromeControlDockAsDocumentString", "ToolPinItemControlDockAsDocumentString", "ToolTabStripItemDockAsDocumentString"]),
            (Strings.DockFold, ["ToolChromeControlAutoHideString", "ToolTabStripItemAutoHideString"]),
            (Strings.DockShow, ["ToolPinItemControlShowString"]),
            (Strings.DockSplitBeside, ["DocumentTabStripItemNewVerticalDockString"]),
            (Strings.DockSplitBelow, ["DocumentTabStripItemNewHorizontalDockString"]),
            (Strings.DockTabs, ["DocumentTabStripItemTabLayoutString", "DocumentTabStripItemLayoutModeTabbedString"]),
            (Strings.DockTabsTop, ["DocumentTabStripItemTabLayoutTopString"]),
            (Strings.DockTabsLeft, ["DocumentTabStripItemTabLayoutLeftString"]),
            (Strings.DockTabsRight, ["DocumentTabStripItemTabLayoutRightString"]),
            (Strings.DockArrangement, ["DocumentTabStripItemLayoutModeString"]),
            (Strings.DockWindows, ["DocumentTabStripItemLayoutModeMdiString"]),
        })
        {
            foreach (string key in keys)
            {
                resources[key] = text;
            }
        }
    }
}
