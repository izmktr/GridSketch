using System.Windows;
using System.Windows.Input;
using System.Windows.Media;

namespace GridSketch;

public partial class MainWindow
{
    private int? textFrameHandle;
    private SceneObject? resizingTextFrame;
    private SceneObject? textFrameOrigin;
    private Matrix textFrameWorld;
    private Point textFramePointer;
    private bool StartTextFrameResize(Point point)
    {
        if(Surface.TextFrameHandleAt(point) is not {} handle || Surface.EditableTextFrame is not {} node) return false;
        CommitPropertyEdit();RequireEditable(node);BreakUndoMerge();dragSnapshot=document.Snapshot();dragStart=Surface.ToWorld(point);
        textFrameOrigin=SceneDocument.Restore(dragSnapshot).Find(node.Id)!;resizingTextFrame=node;textFrameHandle=handle;
        textFrameWorld=document.World(node);var inverse=textFrameWorld;inverse.Invert();textFramePointer=inverse.Transform(Surface.ToWorld(point));
        Surface.ActiveTextFrameHandle=handle;Viewport.Focus();Surface.CaptureMouse();Surface.InvalidateVisual();return true;
    }
    private void MoveTextFrameResize(Point point)
    {
        if(textFrameHandle is not {} handle || resizingTextFrame is not {} node || textFrameOrigin is not {} original) return;
        var inverse=textFrameWorld;inverse.Invert();var delta=inverse.Transform(Surface.ToWorld(point))-textFramePointer;
        var direction=SceneSurface.TextFrameHandleDirections[handle];var metrics=new TextFrameMetrics(original);
        var size=new Size(Math.Max(1,metrics.Size.Width+delta.X*direction.X),Math.Max(1,metrics.Size.Height+delta.Y*direction.Y));
        var counts=metrics.Counts(size);
        bool changesCharacters=original.TextFrame.Vertical?direction.Y!=0:direction.X!=0;
        bool changesLines=original.TextFrame.Vertical?direction.X!=0:direction.Y!=0;
        if(changesLines) counts.Lines=Math.Min(counts.Lines,40000/(counts.Characters*node.TextFrame.Sections));
        else if(changesCharacters) counts.Characters=Math.Min(counts.Characters,40000/(counts.Lines*node.TextFrame.Sections));
        node.TextFrame.Characters=counts.Characters;node.TextFrame.Lines=counts.Lines;
        node.X=original.X;node.Y=original.Y;
        // Keep the opposite edge/corner fixed, including rotated and transformed parents.
        Point Opposite(Size s)=>new(direction.X<0?s.Width:direction.X>0?0:s.Width/2,direction.Y<0?s.Height:direction.Y>0?0:s.Height/2);
        var anchor=textFrameWorld.Transform(Opposite(metrics.Size));var current=document.World(node).Transform(Opposite(new TextFrameMetrics(node).Size));
        var parent=document.Parent(node);var parentInverse=parent is null?Matrix.Identity:document.World(parent);parentInverse.Invert();
        var shift=parentInverse.Transform(anchor)-parentInverse.Transform(current);node.X+=shift.X;node.Y+=shift.Y;
        RefreshSurface();Status.Text=$"{counts.Characters}文字 × {counts.Lines}行・{node.TextFrame.Sections}段（Escで取り消し）";
    }
    private void FinishTextFrameResize(bool cancel)
    {
        if(textFrameHandle is null) return;
        textFrameHandle=null;resizingTextFrame=null;textFrameOrigin=null;dragStart=null;
        Surface.ActiveTextFrameHandle=null;Surface.HoveredTextFrameHandle=null;var before=dragSnapshot;dragSnapshot=null;
        if(before is not null)
        {
            if(cancel) document=SceneDocument.Restore(before);
            else
            {
                try {document.CapturePartOverrides(SceneDocument.Restore(before));document.Validate();if(before!=document.Snapshot()) RecordUndo(before,null);}
                catch {document=SceneDocument.Restore(before);}
            }
        }
        BreakUndoMerge();Surface.ReleaseMouseCapture();Surface.Cursor=null;RefreshAll();
    }
    private void CancelTextFrameResize(object sender,KeyEventArgs e)
    {
        if(e.Key!=Key.Escape || textFrameHandle is null) return;FinishTextFrameResize(true);e.Handled=true;
    }
}
