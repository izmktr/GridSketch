using System.Windows;
using System.Windows.Media;

namespace GridSketch;

public sealed partial class SceneSurface
{
    public CanvasTextEditSession? TextEdit { get; set; }
    public bool TextCaretVisible { get; set; } = true;
    private void DrawCanvasTextEdit(DrawingContext dc)
    {
        if(TextEdit is not {} edit || Renderer is null || CleanPreview) return;
        var node=edit.Node;dc.PushTransform(new MatrixTransform(Renderer.Document.World(node)));
        if(node.Kind==ObjectKind.TextFrame) dc.PushClip(new RectangleGeometry(new TextFrameMetrics(node).Bounds));
        var selected=new SolidColorBrush(Color.FromArgb(85,45,120,230));
        foreach(var cell in edit.Cells.Where(c=>c.Index>=edit.SelectionStart && c.Index<edit.SelectionEnd)) dc.DrawRectangle(selected,null,cell.Bounds);
        // Newline/section-break selection markers have no printed glyph.
        var drawn=edit.Cells.Select(c=>c.Index).ToHashSet();
        foreach(var caret in edit.Carets.Where(c=>c.Index>=edit.SelectionStart && c.Index<edit.SelectionEnd && !drawn.Contains(c.Index)))
            dc.DrawRectangle(selected,null,new Rect(caret.Position.X-2,caret.Position.Y-2,4,4));
        if(TextCaretVisible)
        {
            var p=edit.Current.Position;var direction=edit.Vertical?new Vector(node.FontSize/2,0):new Vector(0,node.FontSize/2);
            var matrix=Renderer.Document.World(node);double scale=Math.Max(.01,Math.Max(new Vector(matrix.M11,matrix.M12).Length,new Vector(matrix.M21,matrix.M22).Length)*Math.Abs(LayoutTransform.Value.M11));
            dc.DrawLine(new Pen(Brushes.White,3/scale),p-direction,p+direction);dc.DrawLine(new Pen(Brushes.Black,1.3/scale),p-direction,p+direction);
        }
        if(node.Kind==ObjectKind.TextFrame) dc.Pop();dc.Pop();
    }
}
