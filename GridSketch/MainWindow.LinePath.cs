using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

namespace GridSketch;

public partial class MainWindow
{
    private void LinePathProperties(SceneObject node)
    {
        Choice("経路", LinePath.Kind(node), LinePath.Kinds, v => LinePath.SetKind(node,v));
        var choice=(ComboBox)Properties.Children[^1];
        choice.SelectionChanged += (_,_) => Dispatcher.BeginInvoke(new Action(() => { if (Selected==node) BuildProperties(); }));
        if(LinePath.Kind(node)=="角丸折れ線") Number("角丸半径（px）",node.CornerRadius,v=>node.CornerRadius=v,0,1000);
        LinePointFields(node,LineHandle.Start,"始点");
        var vertices=LinePath.Vertices(node);
        for(int i=1;i<vertices.Count-1;i++)
        {
            int index=i;
            LinePointFields(node,LinePath.Anchor(i,vertices.Count),(LinePath.Kind(node)=="B-スプライン"?"制御点 ":"中間点 ")+i);
            Button($"点 {i} を削除",()=>Change(()=> { RequireEditable(node); LinePath.Ensure(node); node.LineVertices!.RemoveAt(index); }));
        }
        if(LinePath.Kind(node)=="ベジェ曲線")
            for(int i=0;i<vertices.Count;i++)
            {
                if(i>0) LinePointFields(node,LinePath.Tangent(i,false),$"点 {i+1} 入りハンドル");
                if(i<vertices.Count-1) LinePointFields(node,LinePath.Tangent(i,true),$"点 {i+1} 出ハンドル");
            }
        LinePointFields(node,LineHandle.End,"終点");
        Button("中間点を追加",()=>Change(()=> { RequireEditable(node); RequireLineCapacity(node); LinePath.Insert(node,LinePath.Segments(node).Count-1,.5); }));
    }
    private static void RequireLineCapacity(SceneObject node)
    {
        if(LinePath.Vertices(node).Count>=1000) throw new InvalidOperationException("ラインの点は1000個までです。");
    }
    private bool InsertLinePoint(Point surfacePoint)
    {
        var node=Selected;
        if(cellEditMode || node.Kind!=ObjectKind.Line || !document.Shown(node) || !document.Editable(node)) return false;
        var hit=LinePath.Nearest(node,Surface.ToWorld(surfacePoint),document.World(node));
        if(hit.Distance*Zoom.Value>9) return false;
        Change(()=> { RequireEditable(node); RequireLineCapacity(node); LinePath.Insert(node,hit.Segment,hit.T); });
        return true;
    }
    private bool LinePointContext(MouseButtonEventArgs e)
    {
        var node=Selected;
        if(cellEditMode || node.Kind!=ObjectKind.Line || !document.Editable(node) || !document.Shown(node)) return false;
        if(Surface.LineHandleAt(e.GetPosition(Surface)) is not { } handle) return false;
        var menu=new ContextMenu(); var item=new MenuItem { Header="この点を削除" };
        item.IsEnabled=handle!=LineHandle.Start && handle!=LineHandle.End && !LinePath.IsTangent(handle)
            && LinePath.Vertices(node).Count > 2;
        item.Click+=(_,_)=>Change(()=>
        {
            RequireEditable(node);
            int index=handle==LineHandle.Control?1:LinePath.Index(handle,LinePath.Vertices(node).Count);
            LinePath.Ensure(node); node.LineVertices!.RemoveAt(index);
        });
        menu.Items.Add(item); menu.PlacementTarget=Surface; menu.IsOpen=true; e.Handled=true; return true;
    }
}
