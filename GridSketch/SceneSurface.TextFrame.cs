using System.Windows;
using System.Windows.Media;

namespace GridSketch;

public sealed partial class SceneSurface
{
    public int? HoveredTextFrameHandle { get; set; }
    public int? ActiveTextFrameHandle { get; set; }
    public static readonly Point[] TextFrameHandleDirections = [new(-1,-1),new(0,-1),new(1,-1),new(1,0),new(1,1),new(0,1),new(-1,1),new(-1,0)];
    public SceneObject? EditableTextFrame => !CleanPreview && Selected is {Kind:ObjectKind.TextFrame} frame && Renderer is {} renderer
        && renderer.Document.Shown(frame) && renderer.Document.Editable(frame)?frame:null;
    public static Point FrameHandlePoint(Size size,int handle) => new((TextFrameHandleDirections[handle].X+1)*size.Width/2,(TextFrameHandleDirections[handle].Y+1)*size.Height/2);
    public int? TextFrameHandleAt(Point point)
    {
        if(TextEdit is not null) return null;
        if(!ShowSelectionBounds || EditableTextFrame is not {} node) return null;
        var matrix=Renderer!.Document.World(node);var size=new TextFrameMetrics(node).Size;var world=ToWorld(point);
        double zoom=Math.Max(.01,Math.Abs(LayoutTransform.Value.M11));
        return Enumerable.Range(0,8).Where(i=>(matrix.Transform(FrameHandlePoint(size,i))-world).Length<=7/zoom).Select(i=>(int?)i).FirstOrDefault();
    }
    private void DrawTextFrameGuides(DrawingContext dc)
    {
        if(CleanPreview || Selected is not {Kind:ObjectKind.TextFrame} node || Renderer is null || !Renderer.Document.Shown(node)) return;
        var metric=new TextFrameMetrics(node);var matrix=Renderer.Document.World(node);double zoom=Math.Max(.01,Math.Abs(LayoutTransform.Value.M11));
        var f=node.TextFrame;var pen=new Pen(Brushes.LightSlateGray,.6/zoom) {DashStyle=DashStyles.Dot};
        Point At(Point p)=>matrix.Transform(p);
        void Box(Rect r,Pen stroke)
        {
            dc.DrawLine(stroke,At(r.TopLeft),At(r.TopRight));dc.DrawLine(stroke,At(r.TopRight),At(r.BottomRight));
            dc.DrawLine(stroke,At(r.BottomRight),At(r.BottomLeft));dc.DrawLine(stroke,At(r.BottomLeft),At(r.TopLeft));
        }
        if(GuideMode!="非表示")
        {
            for(int section=0;section<f.Sections;section++)
            {
                Box(metric.Section(section),pen);
                // Omit cell details when too dense to distinguish at the current zoom.
                if(Math.Min(metric.Advance,metric.LineAdvance)*zoom<4 || f.Characters*f.Lines*f.Sections>10000) continue;
                for(int line=0;line<f.Lines;line++) for(int c=0;c<f.Characters;c++)
                {
                    var center=metric.Center(section,line,c);Box(new Rect(center.X-node.FontSize/2,center.Y-node.FontSize/2,node.FontSize,node.FontSize),pen);
                }
            }
            foreach(var (section,line) in TextFrameComposer.Compose(node,Renderer.Document.TextRules).Violations)
            {var center=At(metric.Center(section,line,0));dc.DrawEllipse(Brushes.DarkOrange,null,center,3/zoom,3/zoom);}
        }
        Box(metric.Bounds,new Pen(Brushes.SteelBlue,1/zoom));
        if(TextEdit is not null || !ShowSelectionBounds || EditableTextFrame is null) return;
        for(int i=0;i<8;i++)
        {
            var p=At(FrameHandlePoint(metric.Size,i));double radius=4/zoom;
            dc.DrawRectangle(i==(ActiveTextFrameHandle??HoveredTextFrameHandle)?Brushes.DodgerBlue:Brushes.White,new Pen(Brushes.DodgerBlue,1/zoom),new Rect(p.X-radius,p.Y-radius,radius*2,radius*2));
        }
    }
}
