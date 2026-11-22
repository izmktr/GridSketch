using System.Windows;
using System.Windows.Input;

namespace GridSketch;

public partial class MainWindow
{
    private GridResizeHandle? gridResize;
    private SceneObject? resizeGrid;
    private Point resizeOrigin;
    private double resizeSize;
    private double? resizeOverride;

    private bool StartGridResize(Point point, bool reset)
    {
        if(Surface.GridResizeAt(point) is not {} handle || Surface.ResizableGrid is not {} grid) return false;
        CommitPropertyEdit(); RequireEditable(grid);
        if(reset)
        {
            Change(() =>
            {
                var columns=new Dictionary<int,double>(grid.ColumnWidths);var rows=new Dictionary<int,double>(grid.RowHeights);
                (handle.Rows?rows:columns).Remove(handle.Index);document.SetGridAxisSizes(grid,columns,rows);
            });
            return true;
        }
        BreakUndoMerge(); dragSnapshot=document.Snapshot();dragStart=Surface.ToWorld(point);
        gridResize=handle;resizeGrid=grid;resizeOrigin=Surface.ToLocal(grid,point);
        resizeOverride=(handle.Rows?grid.RowHeights:grid.ColumnWidths).TryGetValue(handle.Index,out var original)?original:null;
        var metric=GridGeometry.For(grid);resizeSize=(handle.Rows?metric.Vertical:metric.Horizontal).Size(handle.Index);
        Surface.ActiveGridResize=handle;Viewport.Focus();Surface.CaptureMouse();Surface.InvalidateVisual();return true;
    }
    private void MoveGridResize(Point point)
    {
        if(gridResize is not {} handle || resizeGrid is not {} grid) return;
        var delta=Surface.ToLocal(grid,point)-resizeOrigin;
        double minimum=Math.Max(12,Math.Floor(2*(handle.Rows?grid.MarginY:grid.Margin))+1);
        double size=Math.Clamp(Math.Round(resizeSize+(handle.Rows?delta.Y:delta.X),MidpointRounding.AwayFromZero),minimum,2048);
        var columns=new Dictionary<int,double>(grid.ColumnWidths);var rows=new Dictionary<int,double>(grid.RowHeights);
        var values=handle.Rows?rows:columns;
        if(size==resizeSize && resizeOverride is null) values.Remove(handle.Index);else values[handle.Index]=size;
        if(columns.Count==grid.ColumnWidths.Count && columns.All(p=>grid.ColumnWidths.GetValueOrDefault(p.Key)==p.Value) && rows.Count==grid.RowHeights.Count && rows.All(p=>grid.RowHeights.GetValueOrDefault(p.Key)==p.Value)) return;
        document.SetGridAxisSizes(grid,columns,rows);RefreshSurface();
        Status.Text=$"{handle.Index+1}{(handle.Rows?"行の高さ":"列の幅")}：{size:g} px（Escで取り消し）";
    }
    private void FinishGridResize(bool cancel)
    {
        if(gridResize is null) return;
        gridResize=null;resizeGrid=null;dragStart=null;Surface.ActiveGridResize=null;Surface.HoveredGridResize=null;
        var before=dragSnapshot;dragSnapshot=null;
        if(before is not null)
        {
            if(cancel) document=SceneDocument.Restore(before);
            else
            {
                try { document.CapturePartOverrides(SceneDocument.Restore(before));document.Validate();if(before!=document.Snapshot()) RecordUndo(before,null); }
                catch {document=SceneDocument.Restore(before);}
            }
        }
        BreakUndoMerge();Surface.ReleaseMouseCapture();Surface.Cursor=null;RefreshAll();
    }
    private void CancelGridResize(object sender,KeyEventArgs e)
    {
        if(e.Key!=Key.Escape || gridResize is null) return;
        FinishGridResize(true);e.Handled=true;
    }
}
