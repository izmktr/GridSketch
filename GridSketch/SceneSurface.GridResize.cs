using System.Globalization;
using System.Windows;
using System.Windows.Media;

namespace GridSketch;

public readonly record struct GridResizeHandle(bool Rows, int Index);

public sealed partial class SceneSurface
{
    public GridResizeHandle? HoveredGridResize { get; set; }
    public GridResizeHandle? ActiveGridResize { get; set; }
    public SceneObject? ResizableGrid => !CleanPreview && !ShowSelectionBounds && Selected is { Kind: ObjectKind.Grid } grid
        && Renderer is { } renderer && renderer.Document.Shown(grid) && renderer.Document.Editable(grid) ? grid : null;

    private (double X, double Y) HeaderScale(SceneObject grid)
    {
        var m = Renderer!.Document.World(grid);
        double zoom = Math.Max(.01, Math.Abs(LayoutTransform.Value.M11));
        return (Math.Max(.001, new Vector(m.M11,m.M12).Length * zoom), Math.Max(.001, new Vector(m.M21,m.M22).Length * zoom));
    }
    public GridResizeHandle? GridResizeAt(Point surfacePoint)
    {
        if (ResizableGrid is not { } grid) return null;
        var p = ToLocal(grid,surfacePoint); var metric = GridGeometry.For(grid); var scale = HeaderScale(grid);
        bool rows;
        if(p.Y >= -24/scale.Y && p.Y < 0 && p.X >= 0 && p.X <= metric.Width+5/scale.X) rows=false;
        else if(p.X >= -24/scale.X && p.X < 0 && p.Y >= 0 && p.Y <= metric.Height+5/scale.Y) rows=true;
        else return null;
        var axis=rows?metric.Vertical:metric.Horizontal; double position=rows?p.Y:p.X;
        double tolerance=5/(rows?scale.Y:scale.X), best=tolerance; int index=-1;
        for(int i=0;i<axis.Sizes.Length;i++)
        {
            double distance=Math.Abs(position-axis.Pixel(i+1));
            if(distance<=best) {best=distance;index=i;}
        }
        return index<0?null:new(rows,index);
    }
    private void DrawGridResizeHeaders(DrawingContext dc)
    {
        if(ResizableGrid is not {} grid) return;
        var metric=GridGeometry.For(grid); var scale=HeaderScale(grid);
        dc.PushTransform(new MatrixTransform(Renderer!.Document.World(grid)));
        var active=ActiveGridResize ?? HoveredGridResize;
        foreach(bool rows in new[]{false,true})
        {
            var axis=rows?metric.Vertical:metric.Horizontal;
            for(int i=0;i<axis.Sizes.Length;i++)
            {
                var rect=rows?new Rect(-24/scale.X,axis.Pixel(i),24/scale.X,axis.Size(i)):new Rect(axis.Pixel(i),-24/scale.Y,axis.Size(i),24/scale.Y);
                bool highlighted=active==new GridResizeHandle(rows,i);
                dc.DrawRectangle(highlighted?Brushes.LightSkyBlue:Brushes.AliceBlue,new Pen(Brushes.SlateGray,1/Math.Max(scale.X,scale.Y)),rect);
                // Draw labels in screen-sized local coordinates, clipped when cells are narrow.
                dc.PushClip(new RectangleGeometry(rect));
                dc.PushTransform(new TranslateTransform(rect.X+rect.Width/2,rect.Y+rect.Height/2));
                dc.PushTransform(new ScaleTransform(1/scale.X,1/scale.Y));
                var text=new FormattedText((i+1).ToString(),CultureInfo.CurrentCulture,FlowDirection.LeftToRight,new Typeface("Segoe UI"),11,Brushes.DarkSlateGray,VisualTreeHelper.GetDpi(this).PixelsPerDip);
                dc.DrawText(text,new(-text.Width/2,-text.Height/2)); dc.Pop();dc.Pop();dc.Pop();
            }
        }
        if(active is {} handle)
        {
            var axis=handle.Rows?metric.Vertical:metric.Horizontal;double edge=axis.Pixel(handle.Index+1);
            dc.DrawLine(new Pen(Brushes.DodgerBlue,2/(handle.Rows?scale.Y:scale.X)),handle.Rows?new(0,edge):new(edge,0),handle.Rows?new(metric.Width,edge):new(edge,metric.Height));
            var point=handle.Rows?new Point(4/scale.X,edge+4/scale.Y):new Point(edge+4/scale.X,4/scale.Y);
            dc.PushTransform(new TranslateTransform(point.X,point.Y));dc.PushTransform(new ScaleTransform(1/scale.X,1/scale.Y));
            var text=new FormattedText($"{handle.Index+1}{(handle.Rows?"行":"列")}：{axis.Size(handle.Index):g} px",CultureInfo.CurrentCulture,FlowDirection.LeftToRight,new Typeface("Segoe UI"),12,Brushes.DarkBlue,VisualTreeHelper.GetDpi(this).PixelsPerDip);
            dc.DrawRectangle(Brushes.AliceBlue,null,new Rect(-3,-2,text.Width+6,text.Height+4));dc.DrawText(text,new());dc.Pop();dc.Pop();
        }
        dc.Pop();
    }
}
