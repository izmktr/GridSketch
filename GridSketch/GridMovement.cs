using System.Windows;

namespace GridSketch;

public sealed partial class SceneDocument
{
    public Rect GridContentExtent(SceneObject node, SceneObject grid)
    {
        var bounds = Rect.Empty;
        if (node.Kind == ObjectKind.GridText)
            foreach (var glyph in node.Glyphs) bounds.Union(CellRect(grid, new(glyph.Column, glyph.Row), false));
        if (node.Kind is ObjectKind.Border or ObjectKind.EdgeSelection)
            foreach (var edge in node.Kind == ObjectKind.EdgeSelection ? node.StateEdges.Select(e => e.Edge) : BorderEdges(node, grid))
            {
                double offset = node.ConnectCellCenters ? 0.5 : 0;
                var start = GridGeometry.For(grid).At(edge.Start.X+offset,edge.Start.Y+offset);
                var end = GridGeometry.For(grid).At(edge.End.X+offset,edge.End.Y+offset);
                bounds.Union(new Rect(start, end));
            }
        return bounds;
    }

    public static bool MovesCellContents(SceneObject node) => node.Kind is ObjectKind.Border or ObjectKind.GridText
        or ObjectKind.Fill or ObjectKind.CellFrame or ObjectKind.CellSelection or ObjectKind.EdgeSelection;

    public void MoveCellContents(SceneObject node, SceneObject source, SceneObject grid, Vector delta)
    {
        var metric=GridGeometry.For(grid); int dx=0,dy=0;
        var bounds = GridContentExtent(source, grid);
        IEnumerable<CellPosition> cells = source.Kind switch
        {
            ObjectKind.Fill => source.FilledCells,
            ObjectKind.CellFrame => FramedCells(source, grid),
            ObjectKind.CellSelection => source.StateCells.Select(c => new CellPosition(c.Column, c.Row)),
            _ => []
        };
        foreach (var cell in cells) bounds.Union(CellRect(grid, cell, false));
        if (!bounds.IsEmpty)
        {
            var first=metric.Normalize(bounds.TopLeft);var last=metric.Normalize(bounds.BottomRight);
            var moved=metric.Normalize(bounds.TopLeft+delta+new Vector(source.X,source.Y));
            dx=Math.Clamp((int)Math.Round(moved.X-first.X,MidpointRounding.AwayFromZero),(int)Math.Ceiling(-first.X),(int)Math.Floor(grid.Columns-last.X));
            dy=Math.Clamp((int)Math.Round(moved.Y-first.Y,MidpointRounding.AwayFromZero),(int)Math.Ceiling(-first.Y),(int)Math.Floor(grid.Rows-last.Y));
        }
        node.X = node.Y = 0;
        if (node.Kind == ObjectKind.Border)
        {
            node.Pattern = dx == 0 && dy == 0 ? source.Pattern : "個別";
            node.Edges = (node.Pattern == "個別" ? BorderEdges(source, grid) : source.Edges)
                .Select(e => e with { Column = e.Column + dx, Row = e.Row + dy }).ToHashSet();
        }
        if (node.Kind == ObjectKind.GridText)
            node.Glyphs = source.Glyphs.Select(g => new Glyph { Column = g.Column + dx, Row = g.Row + dy,
                Text = g.Text, Font = g.Font, Size = g.Size, InCellText = g.InCellText }).ToList();
        if (node.Kind == ObjectKind.Fill) node.FilledCells = source.FilledCells.Select(c => new CellPosition(c.Column + dx, c.Row + dy)).ToHashSet();
        if (node.Kind == ObjectKind.CellFrame)
        {
            node.RegionLinks = source.RegionLinks.Select(e => new GridEdge(e.Column + dx, e.Row + dy, e.Vertical)).ToHashSet();
            node.FrameAllCells = source.FrameAllCells && dx == 0 && dy == 0;
            node.FrameCells = (node.FrameAllCells ? source.FrameCells : FramedCells(source, grid))
                .Select(c => new CellPosition(c.Column + dx, c.Row + dy)).ToHashSet();
        }
        if (node.Kind == ObjectKind.EdgeSelection)
            node.StateEdges = source.StateEdges.Select(p => new EdgeStatePlacement { Edge = new GridEdge(p.Edge.Column + dx, p.Edge.Row + dy, p.Edge.Vertical), StateId = p.StateId }).ToList();
        if (node.Kind == ObjectKind.CellSelection)
            node.StateCells = source.StateCells.Select(c => new CellStatePlacement { Column = c.Column + dx, Row = c.Row + dy, StateId = c.StateId }).ToList();
    }

    public void MoveOnGrid(SceneObject node, Point origin, Vector delta, SceneObject? contentOrigin = null, double zoom = 1, bool constrainAxis = false)
    {
        bool horizontal = Math.Abs(delta.X) >= Math.Abs(delta.Y);
        if (constrainAxis) delta = horizontal ? new Vector(delta.X, 0) : new Vector(0, delta.Y);
        if (MovesCellContents(node) && GridFor(node) is { } contentGrid)
        {
            MoveCellContents(node, contentOrigin ?? Restore(Snapshot()).Find(node.Id)!, contentGrid, delta); return;
        }
        if (UsesGridCoordinates(node))
        {
            var grid = CoordinateGrid(Parent(node))!;
            var coordinate=GridGeometry.For(grid).ToGrid(GridGeometry.For(grid).FromGrid(origin)+delta);
            node.GridColumn = Math.Round(coordinate.X * 2, MidpointRounding.AwayFromZero) / 2;
            node.GridRow = Math.Round(coordinate.Y * 2, MidpointRounding.AwayFromZero) / 2;
            if (constrainAxis)
            {
                if (horizontal) node.GridRow = origin.Y;
                else node.GridColumn = origin.X;
            }
            node.X = node.Y = 0;
            return;
        }
        var parentMatrix = Parent(node) is { } parent ? World(parent) : System.Windows.Media.Matrix.Identity;
        double Step(double scale)
        {
            double magnification = zoom * scale;
            return magnification <= 1 ? 1 : Math.Pow(2, -Math.Ceiling(Math.Log2(magnification)));
        }
        double stepX = Step(new Vector(parentMatrix.M11, parentMatrix.M12).Length);
        double stepY = Step(new Vector(parentMatrix.M21, parentMatrix.M22).Length);
        // Snap the resulting coordinates, not just the drag delta: fractional starting
        // positions must also land on the current coordinate lattice.
        node.X = Math.Round((origin.X + delta.X) / stepX, MidpointRounding.AwayFromZero) * stepX;
        node.Y = Math.Round((origin.Y + delta.Y) / stepY, MidpointRounding.AwayFromZero) * stepY;
        // The locked coordinate must keep its exact starting value, even off the snap lattice.
        if (constrainAxis)
        {
            if (horizontal) node.Y = origin.Y;
            else node.X = origin.X;
        }
    }
}
