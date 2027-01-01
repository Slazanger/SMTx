using Avalonia;
using SMTx.App.Panels;
using WindowEdge = SMTx.App.Panels.WindowEdge;

namespace SMTx.App.Workspaces;

/// <summary>Where a panel ends up when it is dropped in the picture of a layout.</summary>
/// <param name="Preview">The area it will take up in the picture.</param>
public sealed record LayoutDrop(Rect Preview, Func<SavedLayout, SavedLayout> Apply)
{
    /// <summary>The width of a drop strip. At the edge of a group, each row and column that also ends there has one strip, outermost first.</summary>
    private const double Strip = 8;

    /// <summary>The share of a whole row or column that a dropped panel takes up.</summary>
    private const double OuterShare = 0.3;

    /// <param name="panel">The panel being dragged.</param>
    /// <param name="isMain">The panel belongs in the main area, where maps go, and cannot be a tab anywhere else.</param>
    /// <param name="areas">Every area of the layout by its path, with its position in the picture.</param>
    /// <param name="tabs">Every panel in the picture.</param>
    /// <returns>Null where dropping the panel would change nothing.</returns>
    public static LayoutDrop? At(Point point, string panel, bool isMain, SavedLayout layout, IReadOnlyList<(int[] Path, Rect Box)> areas, IReadOnlyList<(string Id, Rect Box)> tabs)
    {
        var groups = areas.Where(area => AreaAt(layout.Main, area.Path).Kind == AreaKind.Tabs).ToList();
        int index = groups.FindIndex(group => group.Box.Contains(point));
        if (index < 0)
        {
            return null;
        }

        var (path, box) = groups[index];
        var group = AreaAt(layout.Main, path);
        var ids = group.Panels ?? [];
        bool isAlone = ids.Count == 1 && ids[0] == panel;
        bool canBeTab = group.IsMain || !isMain;

        var (edge, distance) = new[]
        {
            (Edge: WindowEdge.Left, Distance: point.X - box.Left), (Edge: WindowEdge.Right, Distance: box.Right - point.X),
            (Edge: WindowEdge.Top, Distance: point.Y - box.Top), (Edge: WindowEdge.Bottom, Distance: box.Bottom - point.Y),
        }.MinBy(side => side.Distance / (side.Edge is WindowEdge.Left or WindowEdge.Right ? box.Width : box.Height));
        bool isAcross = edge is WindowEdge.Left or WindowEdge.Right;
        double size = isAcross ? box.Width : box.Height;

        // Rows and columns that end at the same edge but extend further along it.
        var outer = new List<(int[] Path, Rect Box)>();
        double length = isAcross ? box.Height : box.Width;
        for (int depth = path.Length - 1; depth >= 0; depth--)
        {
            var around = areas.First(area => area.Path.SequenceEqual(path.AsSpan(0, depth)));
            if (Math.Abs(SideOf(around.Box, edge) - SideOf(box, edge)) > 1)
            {
                break;
            }

            double longer = isAcross ? around.Box.Height : around.Box.Width;
            if (longer > length + 1)
            {
                outer.Insert(0, around);
                length = longer;
            }
        }

        int strip = (int)(distance / Strip);
        if (strip < outer.Count && distance < size * 0.4)
        {
            var (wide, all) = outer[strip];
            return new(Half(all, edge, OuterShare), before => before.MoveBeside(panel, wide, edge, isMain, OuterShare));
        }

        // Next to one of the tabs. Tabs fill narrow groups, so they take priority over the edge of the group itself.
        if (canBeTab && tabs.FirstOrDefault(tab => ids.Contains(tab.Id) && tab.Box.Contains(point)) is { Id: { } beside, Box: var tabBox })
        {
            bool isAfter = point.X > tabBox.Center.X;
            int at = ids.ToList().IndexOf(beside) + (isAfter ? 1 : 0);
            return beside == panel ? null : new(new Rect(isAfter ? tabBox.Right : tabBox.Left - 3, tabBox.Top, 3, tabBox.Height), before => before.MoveTo(panel, index, at));
        }

        if (distance < Math.Max(size * 0.25, (outer.Count + 1) * Strip) || !canBeTab)
        {
            return isAlone ? null : new(Half(box, edge, 0.5), before => before.MoveBeside(panel, path, edge, isMain));
        }

        return ids.Contains(panel) ? null : new(box, before => before.MoveTo(panel, index));
    }

    private static SavedArea AreaAt(SavedArea main, int[] path) => path.Aggregate(main, (area, i) => area.Areas![i]);

    private static double SideOf(Rect box, WindowEdge edge) => edge switch
    {
        WindowEdge.Left => box.Left,
        WindowEdge.Right => box.Right,
        WindowEdge.Top => box.Top,
        _ => box.Bottom,
    };

    private static Rect Half(Rect box, WindowEdge edge, double share) => edge switch
    {
        WindowEdge.Left => box.WithWidth(box.Width * share),
        WindowEdge.Right => new(box.Right - (box.Width * share), box.Top, box.Width * share, box.Height),
        WindowEdge.Top => box.WithHeight(box.Height * share),
        _ => new(box.Left, box.Bottom - (box.Height * share), box.Width, box.Height * share),
    };
}
