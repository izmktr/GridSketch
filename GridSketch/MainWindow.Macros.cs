using System.Text.Json;
using System.Windows;
using System.Windows.Controls;

namespace GridSketch;

public partial class MainWindow
{
    private readonly Dictionary<EditorTab,MacroWindow> macroWindows=[];
    private void MacroMenuOpened(object sender,RoutedEventArgs e)
    {if(e.Source==MacroMenu) foreach(var item in MacroMenu.Items.OfType<MenuItem>()) item.IsEnabled=activeTab is not null;}
    private void MacroOpenClick(object sender,RoutedEventArgs e)
    {
        if(activeTab is null) return;
        FinishPageInput();var owner=activeTab;
        if(macroWindows.TryGetValue(owner,out var existing)){existing.Show();existing.Activate();return;}
        MacroContext? Context()
        {
            if(!editorTabs.Contains(owner)) return null;
            var scene=activeTab==owner?document:owner.Document;
            var selection=activeTab==owner?SelectedLayers().Select(n=>n.Id).ToArray():owner.Selection.ToArray();
            var selected=scene.Find(activeTab==owner?selectedId:owner.SelectedId);
            return new(scene,owner.Path is null?owner.Name:System.IO.Path.GetFileNameWithoutExtension(owner.Path),selection,selected is null?null:scene.GridFor(selected)?.Id,
                activeTab==owner?Surface.ActiveCell:owner.Cell,activeTab==owner?Surface.RangeEnd:owner.Range);
        }
        void Prepare()
        {
            if(!editorTabs.Contains(owner)) throw new InvalidOperationException("対象のプロジェクトは閉じられています。");
            if(activeTab!=owner) SwitchTab(owner);
            FinishPageInput();
        }
        void Save(string id,Dictionary<string,JsonElement> values)
        {
            Prepare();
            if(document.MacroInputs.TryGetValue(id,out var old) && JsonSerializer.Serialize(old)==JsonSerializer.Serialize(values)) return;
            Change(()=>document.MacroInputs[id]=values);
        }
        var window=new MacroWindow(Context,Save,target=>{Prepare();NavigateMacroTarget(target);},Prepare){Owner=this};
        macroWindows[owner]=window;window.Closed+=(_,_)=>macroWindows.Remove(owner);window.Show();window.ChooseFile();
    }
    private void NavigateMacroTarget(MacroTarget target)
    {
        var node=document.Find(target.ObjectId??target.Id??target.GridId)??throw new InvalidOperationException("対象レイヤーがありません。");
        var page=document.PageFor(node)??throw new InvalidOperationException("対象ページがありません。");
        var grid=target.GridId is null?document.GridFor(node):document.Find(target.GridId);
        Rect? highlight=null;
        if(target.Column is {} column && target.Row is {} row)
        {
            if(grid is not {Kind:ObjectKind.Grid} || document.PageFor(grid)?.Id!=page.Id || document.GridFor(node)?.Id!=grid.Id)
                throw new InvalidOperationException("対象のグリッドが不正です。");
            var geometry=GridGeometry.For(grid);Rect local;
            if(target.Vertical is {} vertical)
            {
                var edge=new GridEdge(column-1,row-1,vertical){Diagonal=target.Diagonal};
                if(!SceneDocument.BorderEdgeInside(node,grid,edge)) throw new InvalidOperationException("対象の辺が範囲外です。");
                double offset=node.ConnectCellCenters ? .5 : 0;
                local=new Rect(geometry.At(edge.Start.X+offset,edge.Start.Y+offset),geometry.At(edge.End.X+offset,edge.End.Y+offset));local.Inflate(3,3);
            }
            else
            {
                if(column<1 || row<1 || column>grid.Columns || row>grid.Rows) throw new InvalidOperationException("対象のマスが範囲外です。");
                local=geometry.Cell(column-1,row-1);
            }
            highlight=new System.Windows.Media.MatrixTransform(document.World(node.IsGridContent?node:grid)).TransformBounds(local);
        }
        SwitchPage(page.Id);selectedId=node.Id;layerSelection.Clear();layerSelection.Add(node.Id);RefreshAll();
        if(highlight is null && Surface.Renderer!.Bounds.TryGetValue(node.Id,out var bounds)) highlight=bounds;
        if(highlight is {} rect && !rect.IsEmpty)
        {
            Surface.MacroHighlight=rect;var center=new Point(rect.X+rect.Width/2,rect.Y+rect.Height/2);
            Surface.EnsureZoomSpace(center,new Size(Viewport.ViewportWidth/Zoom.Value,Viewport.ViewportHeight/Zoom.Value));Viewport.UpdateLayout();
            Viewport.ScrollToHorizontalOffset((center.X+Surface.OriginX)*Zoom.Value-Viewport.ViewportWidth/2);
            Viewport.ScrollToVerticalOffset((center.Y+Surface.OriginY)*Zoom.Value-Viewport.ViewportHeight/2);Surface.InvalidateVisual();
        }
        Activate();Status.Text="マクロの検証対象を表示しました。";
    }
}
