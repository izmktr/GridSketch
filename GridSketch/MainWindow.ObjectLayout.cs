using System.Windows;

namespace GridSketch;

public partial class MainWindow
{
    private void ObjectLayoutProperties(SceneObject node)
    {
        if (node.Kind is ObjectKind.Line or ObjectKind.TextFrame) return;
        if (document.UsesGridCoordinates(node))
        {
            RegionIcons("基準", node.LayoutRegion == "親の内側" ? "余白の内側" : "マス全体", "マス全体", "余白の内側",
                v => node.LayoutRegion = v == "余白の内側" ? "親の内側" : "親の外側");
            SizeIcons("サイズの扱い", node.LayoutSizing, v => node.LayoutSizing = v);
            AlignmentIcons("位置合わせ", node.LayoutAnchor, v => node.LayoutAnchor = v);
            Pair("ずらし量 X（px）", node.PlacementOffsetX, v => node.PlacementOffsetX = v,
                "ずらし量 Y（px）", node.PlacementOffsetY, v => node.PlacementOffsetY = v);
            return;
        }
        if (node.IsOrganizer) return;
        var regions = document.ParentRegions(node);
        string Describe(Rect r) => $"X {r.X:0.##}, Y {r.Y:0.##} / {r.Width:0.##} × {r.Height:0.##}";
        if (regions.Outer is not null || regions.Inner is not null) Label("親の配置範囲");
        if (regions.Outer is { } outer) Label("外側：" + Describe(outer));
        if (regions.Inner is { } inner) Label("内側：" + Describe(inner));
        if (node.Kind == ObjectKind.Canvas) return;
        if (node.IsGridContent) return;
        if (node.Kind == ObjectKind.Group && node.OrganizeOnly) return;
        if (document.SelectionOwner(node) is { UseObjectLayout: false })
        {
            return;
        }
        if (regions.Outer is null)
        {
            Label("親の配置範囲がないため、通常の座標で配置します。");
            return;
        }
        RegionIcons("配置先", node.LayoutRegion, "親の外側", "親の内側", v => node.LayoutRegion = v, regions.Inner is not null);
        SizeIcons("サイズの扱い", node.LayoutSizing, v => node.LayoutSizing = v);
        AlignmentIcons("位置合わせ", node.LayoutAnchor, v => node.LayoutAnchor = v);
    }
    private void InitializeObjectLayout(SceneObject node, SceneObject parent)
    {
        if(node.Kind==ObjectKind.TextFrame) {node.Text="文章を入力してください。";return;}
        if (node.Kind == ObjectKind.Line)
        {
            node.PointLine = true;
            if (document.CoordinateGrid(parent) is { } lineGrid)
            {
                node.GridColumn = (Surface.ActiveCell?.Column ?? 0) + 1; node.GridRow = (Surface.ActiveCell?.Row ?? 0) + 1;
                node.EndX = lineGrid.CellSize * 2; node.EndY = lineGrid.CellHeight;
                node.ControlX = lineGrid.CellSize; node.ControlY = -lineGrid.CellHeight;
                var metrics=GridGeometry.For(lineGrid);
                var start=metrics.FromGrid(new(node.GridColumn.Value,node.GridRow.Value));
                var end=metrics.FromGrid(new(node.GridColumn.Value+2,node.GridRow.Value+1))-start;
                var control=metrics.FromGrid(new(node.GridColumn.Value+1,node.GridRow.Value-1))-start;
                node.EndX=end.X;node.EndY=end.Y;node.ControlX=control.X;node.ControlY=control.Y;
                node.LineCellWidth = lineGrid.CellSize; node.LineCellHeight = lineGrid.CellHeight;
                node.LineColumnWidths=lineGrid.ColumnWidths.Count>0?metrics.Horizontal.Sizes.ToArray():null;
                node.LineRowHeights=lineGrid.RowHeights.Count>0?metrics.Vertical.Sizes.ToArray():null;
            }
            LinePath.Ensure(node);
            return;
        }
        var layoutParent = parent;
        while (layoutParent.IsOrganizer && document.Parent(layoutParent) is { } ancestor) layoutParent = ancestor;
        if (node.Kind != ObjectKind.Canvas && !node.IsGridContent && !(node.Kind == ObjectKind.Group && node.OrganizeOnly))
        {
            node.UseParentLayout = true; node.LayoutSizing = "固定";
            node.LayoutRegion = layoutParent.IsFrame && layoutParent.LayoutHasInner ? "親の内側" : "親の外側";
        }
        if (node.Kind == ObjectKind.Image && node.ImageData is { } data)
        {
            var bitmap = Document.DecodeImage(data);
            node.Width = bitmap.PixelWidth; node.Height = bitmap.PixelHeight;
        }
        if (node.Kind == ObjectKind.Shape)
            node.Width = node.Height = document.InitialSquareSize(parent);
        if (node.IsFrame) { node.HasLayoutFrame = true; node.Width = node.Height = 100; }
        if (document.CoordinateGrid(parent) is not null && SceneDocument.CanUseGridCoordinates(node))
            SceneDocument.InitializeGridCoordinates(node, (Surface.ActiveCell?.Column ?? 0) + 1, (Surface.ActiveCell?.Row ?? 0) + 1);
        if (!node.IsOrganizer && layoutParent.IsStateSelector && layoutParent.UseObjectLayout)
        {
            node.UseParentLayout = true; node.LayoutRegion = "親の内側"; node.LayoutSizing = "固定"; node.LayoutAnchor = "中央";
        }
    }
}
