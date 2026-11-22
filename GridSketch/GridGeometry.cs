using System.Runtime.CompilerServices;
using System.Windows;

namespace GridSketch;

// Boundary coordinates are zero-based; public grid coordinates put cell centers at 1,2,... .
public sealed class GridAxis
{
    public double[] Sizes { get; }
    private readonly double[] boundaries;
    public double Length => boundaries[^1];
    public GridAxis(IEnumerable<double> sizes)
    {
        Sizes=sizes.ToArray(); boundaries=new double[Sizes.Length+1];
        for(int i=0;i<Sizes.Length;i++) boundaries[i+1]=boundaries[i]+Sizes[i];
    }
    public double Size(int index) => Sizes[Math.Clamp(index,0,Sizes.Length-1)];
    public double Pixel(double boundary)
    {
        if(boundary<0) return boundary*Sizes[0];
        if(boundary>=Sizes.Length) return Length+(boundary-Sizes.Length)*Sizes[^1];
        int i=(int)Math.Floor(boundary); return boundaries[i]+(boundary-i)*Sizes[i];
    }
    public double CenterCoordinate(double pixel)
    {
        if(pixel<Pixel(.5)) return (pixel-Pixel(.5))/Sizes[0];
        if(pixel>=Pixel(Sizes.Length-.5)) return Sizes.Length-1+(pixel-Pixel(Sizes.Length-.5))/Sizes[^1];
        int i=Math.Clamp((int)Math.Floor(Coordinate(pixel)),0,Sizes.Length-2);
        if(pixel<Pixel(i+.5)) i--;
        return i+(pixel-Pixel(i+.5))/(Pixel(i+1.5)-Pixel(i+.5));
    }
    public double Coordinate(double pixel)
    {
        if(pixel<0) return pixel/Sizes[0];
        if(pixel>=Length) return Sizes.Length+(pixel-Length)/Sizes[^1];
        int i=Array.BinarySearch(boundaries,pixel);
        if(i>=0) return i;
        i=~i-1; return i+(pixel-boundaries[i])/Sizes[i];
    }
}

public sealed class GridGeometry
{
    private static readonly ConditionalWeakTable<SceneObject,Cache> cache=new();
    private sealed class Cache
    {
        public int Columns,Rows;
        public double Width,Height;
        public Dictionary<int,double> Cols=[],Heights=[];
        public GridGeometry? Geometry;
    }
    public GridAxis Horizontal { get; }
    public GridAxis Vertical { get; }
    public GridGeometry(GridAxis horizontal,GridAxis vertical) { Horizontal=horizontal; Vertical=vertical; }
    public static GridGeometry For(SceneObject g)
    {
        var c=cache.GetOrCreateValue(g);
        bool Same(Dictionary<int,double> a,Dictionary<int,double> b)=>a.Count==b.Count&&a.All(p=>b.TryGetValue(p.Key,out var v)&&v==p.Value);
        if(c.Geometry is null || c.Columns!=g.Columns || c.Rows!=g.Rows || c.Width!=g.CellSize || c.Height!=g.CellHeight || !Same(c.Cols,g.ColumnWidths) || !Same(c.Heights,g.RowHeights))
        {
            c.Columns=g.Columns;c.Rows=g.Rows;c.Width=g.CellSize;c.Height=g.CellHeight;
            c.Cols=new(g.ColumnWidths);c.Heights=new(g.RowHeights);
            c.Geometry=new(new(Enumerable.Range(0,g.Columns).Select(i=>g.ColumnWidths.GetValueOrDefault(i,g.CellSize))),new(Enumerable.Range(0,g.Rows).Select(i=>g.RowHeights.GetValueOrDefault(i,g.CellHeight))));
        }
        return c.Geometry;
    }
    public double Width=>Horizontal.Length;
    public double Height=>Vertical.Length;
    public Point At(double x,double y)=>new(Horizontal.Pixel(x),Vertical.Pixel(y));
    public Point Normalize(Point point)=>new(Horizontal.Coordinate(point.X),Vertical.Coordinate(point.Y));
    public Point FromGrid(Point p)=>At(p.X-.5,p.Y-.5);
    public Point ToGrid(Point p)=>Normalize(p)+new Vector(.5,.5);
    public Rect Cell(int column,int row)=>new(At(column,row),new Size(Horizontal.Size(column),Vertical.Size(row)));
    public Rect Range(int column,int row,int columns,int rows)=>new(At(column,row),At(column+columns,row+rows));
}

public sealed partial class SceneDocument
{
    private static GridGeometry PreviousLineGrid(SceneObject line,int columns,int rows) => new(
        new(line.LineColumnWidths ?? Enumerable.Repeat(line.LineCellWidth,columns).ToArray()),
        new(line.LineRowHeights ?? Enumerable.Repeat(line.LineCellHeight,rows).ToArray()));
    private static void RememberLineGrid(SceneObject line,SceneObject grid)
    {
        var g=GridGeometry.For(grid);
        line.LineCellWidth=grid.CellSize;line.LineCellHeight=grid.CellHeight;
        line.LineColumnWidths=grid.ColumnWidths.Count>0 ? g.Horizontal.Sizes.ToArray() : null;
        line.LineRowHeights=grid.RowHeights.Count>0 ? g.Vertical.Sizes.ToArray() : null;
    }
    private static void RemapLineGrid(SceneObject line,SceneObject grid)
    {
        var current=GridGeometry.For(grid);
        if(line.LineCellWidth>0 && line.LineCellHeight>0)
        {
            var old=PreviousLineGrid(line,grid.Columns,grid.Rows);
            if(!old.Horizontal.Sizes.SequenceEqual(current.Horizontal.Sizes) || !old.Vertical.Sizes.SequenceEqual(current.Vertical.Sizes))
            {
                var coordinate=new Point(line.GridColumn!.Value,line.GridRow!.Value);
                var oldStart=old.FromGrid(coordinate);var start=current.FromGrid(coordinate);
                Point Map(Point p) => current.FromGrid(old.ToGrid(oldStart+(Vector)p))-(Vector)start;
                var vertices=LinePath.Vertices(line);
                if(line.LineVertices is {} stored)
                    for(int i=0;i<stored.Count;i++)
                    {
                        var v=vertices[i];var anchor=Map(new(v.X,v.Y));
                        var incoming=Map(new(v.X+v.InX,v.Y+v.InY))-anchor;
                        var outgoing=Map(new(v.X+v.OutX,v.Y+v.OutY))-anchor;
                        stored[i].X=anchor.X;stored[i].Y=anchor.Y;
                        stored[i].InX=incoming.X;stored[i].InY=incoming.Y;stored[i].OutX=outgoing.X;stored[i].OutY=outgoing.Y;
                    }
                var end=Map(new(line.EndX,line.EndY));var control=Map(new(line.ControlX,line.ControlY));
                line.EndX=end.X;line.EndY=end.Y;line.ControlX=control.X;line.ControlY=control.Y;
            }
        }
        RememberLineGrid(line,grid);
    }
    internal Rect? TemplateRegionOverride { get; set; }
    public void SetGridAxisSizes(SceneObject grid,Dictionary<int,double> columns,Dictionary<int,double> rows)
    {
        if(Find(grid.Id)!=grid || grid.Kind!=ObjectKind.Grid || !Editable(grid)) throw new InvalidOperationException("編集可能なグリッドを選択してください。");
        ValidateGridAxisSizes(grid,columns,rows);
        // Capture the old metrics before replacing them, including legacy point lines.
        foreach(var node in GridMembers(grid)) if(node.Kind==ObjectKind.Line) AdoptGridCoordinates(node);
        grid.ColumnWidths=new(columns);grid.RowHeights=new(rows);
        foreach(var node in GridMembers(grid)) if(node.Kind==ObjectKind.Line) AdoptGridCoordinates(node);
    }
    private static void ValidateGridAxisSizes(SceneObject grid,Dictionary<int,double>? columns,Dictionary<int,double>? rows)
    {
        if(columns is null || rows is null || columns.Any(p=>p.Key<0||p.Key>=grid.Columns||!double.IsFinite(p.Value)||p.Value<12||p.Value>2048||p.Value<=grid.Margin*2)
            || rows.Any(p=>p.Key<0||p.Key>=grid.Rows||!double.IsFinite(p.Value)||p.Value<12||p.Value>2048||p.Value<=grid.MarginY*2))
            throw new System.IO.InvalidDataException("個別の列幅・行高は12～2048px、かつマス内余白の2倍より大きくしてください。");
    }
}
