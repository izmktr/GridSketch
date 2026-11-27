using System.Text.Json;

namespace GridSketch;

public static class MacroSnapshot
{
    public static JsonElement Create(SceneDocument document,string name,IEnumerable<string> selectedIds,string? selectionGridId,CellPosition? first,CellPosition? last,
        MacroDefinition definition,IReadOnlyDictionary<string,JsonElement> inputs)
    {
        var nodes=new List<object>();
        var all=document.All().ToDictionary(n=>n.Id);
        foreach(var page in document.Pages)
        {
            void Visit(SceneObject node,string? parentId,string? gridId,bool shown,bool locked)
            {
                if(node.Kind==ObjectKind.Grid) gridId=node.Id;
                bool visible=shown&&node.Visible,effectiveLocked=locked||node.Locked;
                var grid=gridId is null?null:all.GetValueOrDefault(gridId);
                object Cell(int column,int row)=>new {gridId,objectId=node.Id,column=column+1,row=row+1,key=$"{gridId}:c:{column+1}:{row+1}"};
                object Edge(GridEdge edge,string? stateId=null)=>new {gridId,objectId=node.Id,column=edge.Column+1,row=edge.Row+1,vertical=edge.Vertical,diagonal=edge.Diagonal,stateId,
                    a=new {column=(int)edge.Start.X+1,row=(int)edge.Start.Y+1},b=new {column=(int)edge.End.X+1,row=(int)edge.End.Y+1},
                    key=$"{gridId}:{(node.ConnectCellCenters?"l":"e")}:{edge.Column+1}:{edge.Row+1}:{edge.Vertical}:{edge.Diagonal}"};
                var cells=node.Kind==ObjectKind.Fill?node.FilledCells:node.Kind==ObjectKind.CellFrame?node.FrameCells:[];
                IEnumerable<CellPosition> filled=cells;
                if(node.Kind==ObjectKind.CellFrame && node.FrameAllCells && grid is not null)
                    filled=Enumerable.Range(0,grid.Rows).SelectMany(r=>Enumerable.Range(0,grid.Columns).Select(c=>new CellPosition(c,r)));
                var geometry=node.Kind==ObjectKind.Grid?GridGeometry.For(node):null;
                nodes.Add(new {node.Id,node.Name,kind=Kind(node),parentId,gridId,pageId=page.Id,node.Visible,effectiveVisible=visible,node.Locked,effectiveLocked,
                    node.X,node.Y,node.Width,node.Height,node.Angle,text=node.Kind is ObjectKind.Text or ObjectKind.TextFrame?node.Text:null,
                    columns=node.Kind==ObjectKind.Grid?node.Columns:0,rows=node.Kind==ObjectKind.Grid?node.Rows:0,cellWidthPx=node.CellSize,cellHeightPx=node.CellHeight,
                    columnWidths=geometry?.Horizontal.Sizes,rowHeights=geometry?.Vertical.Sizes,
                    glyphs=node.Glyphs.OrderBy(g=>g.Row).ThenBy(g=>g.Column).Select(g=>new {column=g.Column+1,row=g.Row+1,g.Text,gridId,objectId=node.Id,key=$"{gridId}:c:{g.Column+1}:{g.Row+1}"}).ToArray(),
                    cells=filled.OrderBy(c=>c.Row).ThenBy(c=>c.Column).Select(c=>Cell(c.Column,c.Row)).ToArray(),
                    states=node.States.Select((s,i)=>new {s.Id,s.Name,index=i+1,s.ObjectId,objectName=s.ObjectId is null?null:all.GetValueOrDefault(s.ObjectId)?.Name}).ToArray(),
                    stateCells=node.StateCells.OrderBy(c=>c.Row).ThenBy(c=>c.Column).Select(c=>new {column=c.Column+1,row=c.Row+1,c.StateId,gridId,objectId=node.Id,key=$"{gridId}:c:{c.Column+1}:{c.Row+1}"}).ToArray(),
                    edges=node.Kind==ObjectKind.Border && grid is not null?SceneDocument.BorderEdges(node,grid).OrderBy(e=>e.Row).ThenBy(e=>e.Column).ThenBy(e=>e.Vertical).Select(e=>Edge(e)).ToArray():[],
                    stateEdges=node.StateEdges.Select(e=>Edge(e.Edge,e.StateId)).ToArray()});
                foreach(var child in node.Children) Visit(child,node.Id,gridId,visible,effectiveLocked);
            }
            Visit(page.Canvas,null,null,true,false);
        }
        var selectionCells=new List<object>();
        if(selectionGridId is not null && document.Find(selectionGridId) is {Kind:ObjectKind.Grid} selectionGrid && first is {} a)
        {
            var b=last??a;
            for(int row=Math.Max(0,Math.Min(a.Row,b.Row));row<=Math.Min(selectionGrid.Rows-1,Math.Max(a.Row,b.Row));row++)
                for(int column=Math.Max(0,Math.Min(a.Column,b.Column));column<=Math.Min(selectionGrid.Columns-1,Math.Max(a.Column,b.Column));column++)
                    selectionCells.Add(new {gridId=selectionGridId,column=column+1,row=row+1,key=$"{selectionGridId}:c:{column+1}:{row+1}"});
        }
        return JsonSerializer.SerializeToElement(new {project=new {name,apiVersion=1},activePageId=document.ActivePageId,
            pages=document.Pages.Select((p,i)=>new {p.Id,p.Name,index=i+1,canvasId=p.Canvas.Id}).ToArray(),objects=nodes,
            selection=new {layerIds=selectedIds.Where(id=>document.Find(id) is not null).Distinct().ToArray(),cells=selectionCells},
            inputs, inputDefinitions=definition.Inputs},MacroDefinition.Json);
    }
    public static string Kind(SceneObject node)=>node.IsPart?"part":node.IsFrame?"frame":node.Kind switch
    {
        ObjectKind.GridText=>"gridText",ObjectKind.CellSelection=>"cellSwitch",ObjectKind.EdgeSelection=>"edgeSwitch",
        ObjectKind.CellFrame=>"regionFrame",ObjectKind.TextFrame=>"textFrame",ObjectKind.Border when node.ConnectCellCenters=>"centerBorder",
        _=>char.ToLowerInvariant(node.Kind.ToString()[0])+node.Kind.ToString()[1..]
    };
}
