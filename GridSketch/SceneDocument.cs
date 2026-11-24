using System.Globalization;
using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Windows;
using System.Windows.Media;

namespace GridSketch;

[JsonConverter(typeof(JsonStringEnumConverter))]
public enum ObjectKind { Canvas, Group, Grid, Border, GridText, Fill, Image, Text, Line, Shape, CellFrame, CellSelection, EdgeSelection, TextFrame }

public sealed class Glyph
{
    public bool InCellText { get; set; }
    public int Column { get; set; }
    public int Row { get; set; }
    public string Text { get; set; } = "";
    public string? Font { get; set; }
    public double? Size { get; set; }
}

public readonly record struct CellPosition(int Column, int Row);

public sealed class LayerStyle
{
    public bool OutlineEnabled { get; set; }
    public string OutlineColor { get; set; } = "#FFFFFF";
    public double OutlineWidth { get; set; } = 2;
}

public sealed class SceneObject
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public ObjectKind Kind { get; set; }
    public string Name { get; set; } = "オブジェクト";
    public bool Visible { get; set; } = true;
    public bool Locked { get; set; }
    public bool LayerExpanded { get; set; } = true;
    public bool OrganizeOnly { get; set; }
    public bool HasLayoutFrame { get; set; }
    public bool LayoutHasInner { get; set; }
    public double LayoutInsetX { get; set; }
    public double LayoutInsetY { get; set; }
    public bool UseParentLayout { get; set; }
    public string LayoutRegion { get; set; } = "親の外側";
    public string LayoutSizing { get; set; } = "固定";
    public string LayoutAnchor { get; set; } = "左上";
    public PreservedTransform? PreservedTransform { get; set; }
    public LayerStyle Style { get; set; } = new();
    public double X { get; set; }
    public double Y { get; set; }
    public double? GridColumn { get; set; }
    public double? GridRow { get; set; }
    public double PlacementOffsetX { get; set; }
    public double PlacementOffsetY { get; set; }
    public double Angle { get; set; }
    [JsonIgnore] public List<SceneObject> Children { get; set; } = [];
    [JsonPropertyName("Children")] public List<SceneObject> StoredChildren { get => IsPart ? [] : Children; set => Children = value; }
    public PartReference? Part { get; set; }
    [JsonIgnore] public bool IsPart => Part is not null;
    [JsonIgnore] public string? PartOwnerId { get; set; }
    [JsonIgnore] public string? PartSourcePath { get; set; }
    public double Width { get; set; } = 160;
    public double Height { get; set; } = 80;
    public bool AutoSize { get; set; } = true;
    public double Dpi { get; set; } = 96;
    public string CanvasUnit { get; set; } = "px";
    [JsonIgnore] public double CanvasPixelWidth => CanvasUnit == "mm" ? Math.Max(1, Math.Round(Width * Dpi / 25.4)) : Math.Ceiling(Width);
    [JsonIgnore] public double CanvasPixelHeight => CanvasUnit == "mm" ? Math.Max(1, Math.Round(Height * Dpi / 25.4)) : Math.Ceiling(Height);
    public double Padding { get; set; } = 8;
    public string Background { get; set; } = "#FFFFFF";
    public int Columns { get; set; } = 16;
    public int Rows { get; set; } = 12;
    public Dictionary<int, double> ColumnWidths { get; set; } = [];
    public Dictionary<int, double> RowHeights { get; set; } = [];
    public double CellSize { get; set; } = 48;
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public double? SeparateCellHeight { get; set; }
    [JsonIgnore] public double CellHeight => SeparateCellHeight ?? CellSize;
    public double Margin { get; set; } = 5;
    private double? marginY;
    public double MarginY { get => marginY ?? Margin; set => marginY = value; }
    public bool UseCellMargin { get; set; }
    public bool FrameAllCells { get; set; }
    public HashSet<GridEdge> RegionLinks { get; set; } = [];
    public string RegionOuterStyle { get; set; } = "実線";
    public string RegionInnerStyle { get; set; } = "なし";
    public double RegionInset { get; set; }
    public double RegionInnerThickness { get; set; } = 1;
    private string? regionInnerColor;
    public string RegionInnerColor { get => regionInnerColor ?? Color; set => regionInnerColor = value; }
    public List<CellState> States { get; set; } = [];
    public bool UseCellLayout { get; set; }
    public bool UseObjectLayout { get; set; }
    public string TemplateRegion { get; set; } = "余白の内側";
    public string TemplateSizing { get; set; } = "収める";
    public string TemplateAnchor { get; set; } = "中央";
    public List<CellStatePlacement> StateCells { get; set; } = [];
    public HashSet<CellPosition> FrameCells { get; set; } = [];
    public string Color { get; set; } = "#162A40";
    public double Thickness { get; set; } = 2;
    public string LineStyle { get; set; } = "実線";
    public bool SquareCaps { get; set; } = true;
    public string? BorderEndCap { get; set; }
    [JsonIgnore] public string EffectiveBorderEndCap => BorderEndCap ?? (SquareCaps ? "四角" : "中央まで");
    public bool ConnectCellCenters { get; set; }
    public string CenterDirections { get; set; } = "縦横";
    public bool JoinSegments { get; set; } = true;
    public string Pattern { get; set; } = "個別";
    public HashSet<GridEdge> Edges { get; set; } = [];
    public List<Glyph> Glyphs { get; set; } = [];
    public HashSet<CellPosition> FilledCells { get; set; } = [];
    public string Font { get; set; } = "Yu Gothic";
    public double FontSize { get; set; } = 28;
    public string Text { get; set; } = "テキスト";
    public TextFrameSettings TextFrame { get; set; } = new();
    public string Alignment { get; set; } = "中央";
    public byte[]? ImageData { get; set; }
    public bool KeepImageAspectRatio { get; set; } = true;
    public bool SnapToCell { get; set; }
    public int Column { get; set; }
    public int Row { get; set; }
    public string Shape { get; set; } = "四角";
    public string FillColor { get; set; } = "#FFFFFF";
    public string PathKind { get; set; } = "直線";
    public List<LineVertex>? LineVertices { get; set; }
    public double CornerRadius { get; set; } = 12;
    public bool PointLine { get; set; }
    public double LineCellWidth { get; set; }
    public double[]? LineColumnWidths { get; set; }
    public double[]? LineRowHeights { get; set; }
    public double LineCellHeight { get; set; }
    public double EndX { get; set; } = 120;
    public double EndY { get; set; } = 60;
    public double ControlX { get; set; } = 60;
    public double ControlY { get; set; } = -40;
    public string StartArrow { get; set; } = "なし";
    public string EndArrow { get; set; } = "三角";
    public double ArrowSize { get; set; } = 14;

    [JsonIgnore] public bool IsStateSelector => Kind is ObjectKind.CellSelection or ObjectKind.EdgeSelection;
    public List<EdgeStatePlacement> StateEdges { get; set; } = [];
    public string EdgeFilter { get; set; } = "すべて";
    public string VerticalRotation { get; set; } = "右90°";
    [JsonIgnore] public bool IsContainer => Kind is ObjectKind.Canvas or ObjectKind.Group or ObjectKind.Grid or ObjectKind.CellSelection or ObjectKind.EdgeSelection;
    [JsonIgnore] public bool IsGridContent => Kind is ObjectKind.Border or ObjectKind.GridText or ObjectKind.Fill or ObjectKind.CellFrame or ObjectKind.CellSelection or ObjectKind.EdgeSelection || Kind == ObjectKind.Image && SnapToCell;
    [JsonIgnore] public bool IsOrganizer => Kind == ObjectKind.Group && OrganizeOnly;
    [JsonIgnore] public bool IsFrame => Kind == ObjectKind.Group && !OrganizeOnly;
    [JsonIgnore] public string DisplayKindName => IsPart ? "パーツ" : IsFrame ? "フレーム" : Kind == ObjectKind.Border && ConnectCellCenters ? "中心罫線" : KindName(Kind);
    [JsonIgnore] public string Label => $"{(Visible ? "" : "非表示 · ")}{(Locked ? "🔒 " : "")}{Name}  [{DisplayKindName}]";
    public static string KindName(ObjectKind kind) => kind switch
    {
        ObjectKind.Canvas => "キャンバス", ObjectKind.Group => "グループ", ObjectKind.Grid => "グリッド",
        ObjectKind.Border => "罫線", ObjectKind.CellFrame => "領域枠", ObjectKind.GridText => "グリッド文字", ObjectKind.Fill => "セル塗り",
        ObjectKind.EdgeSelection => "辺切り替え", ObjectKind.CellSelection => "マス切り替え", ObjectKind.Image => "画像", ObjectKind.Text => "フリーテキスト", ObjectKind.TextFrame => "文字フレーム", ObjectKind.Line => "ライン", _ => "図形"
    };
}

public sealed partial class SceneDocument
{
    public PdfSettings PdfExport { get; set; } = new();
    public TextCompositionRules TextRules { get; set; } = new();
    public int Version { get; set; } = 4;

    public static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = true, MaxDepth = 128 };
    public string Snapshot() => JsonSerializer.Serialize(this, JsonOptions);
    public static SceneDocument Restore(string json)
    {
        var scene = JsonSerializer.Deserialize<SceneDocument>(json, JsonOptions) ?? throw new InvalidDataException("空のプロジェクトです。");
        if(scene.Version==3) scene.Version=4;
        scene.NormalizePages(); scene.ResolveParts(); return scene;
    }
    public IEnumerable<SceneObject> All() => Pages.SelectMany(p=>Walk(p.Canvas));
    private static IEnumerable<SceneObject> Walk(SceneObject node)
    {
        yield return node;
        foreach (var child in node.Children) foreach (var descendant in Walk(child)) yield return descendant;
    }
    public SceneObject? Find(string? id) => All().FirstOrDefault(n => n.Id == id);
    public SceneObject? Parent(SceneObject node) => All().FirstOrDefault(n => n.Children.Contains(node));
    public SceneObject? GridFor(SceneObject node) => node.Kind == ObjectKind.Grid ? node : GridContainer(Parent(node));
    public bool Editable(SceneObject node) => !node.Locked && (Parent(node) is not { } p || Editable(p));
    public bool Shown(SceneObject node) => node.Visible && (Parent(node) is not { } p || Shown(p));
    public static Matrix LocalMatrix(SceneObject node) => LocalMatrix(node, true);
    private static Matrix LocalMatrix(SceneObject node, bool rotate)
    {
        var matrix = Matrix.Identity;
        if (node.Kind == ObjectKind.Line && node.PointLine) { matrix.Translate(node.X, node.Y); return matrix; }
        if (node.Kind == ObjectKind.Canvas || node.Kind == ObjectKind.Group && node.OrganizeOnly) return matrix;
        if (node.PreservedTransform is { } preserved) matrix = preserved.Matrix;
        if (rotate) RotateAroundCenter(ref matrix, node);
        matrix.Translate(node.X, node.Y);
        return matrix;
    }
    private static void RotateAroundCenter(ref Matrix matrix, SceneObject node)
    {
        if (node.Angle == 0) return;
        var rect = OwnLayoutRect(node);
        var center = matrix.Transform(new Point(rect.X + rect.Width / 2, rect.Y + rect.Height / 2));
        matrix.RotateAt(node.Angle, center.X, center.Y);
    }
    public Matrix World(SceneObject node)
    {
        var matrix = EffectiveLocalMatrix(node);
        if (Parent(node) is { } p) matrix.Append(World(p));
        return matrix;
    }

    public void Reparent(SceneObject node, SceneObject target)
    {
        if (node.PartOwnerId is not null || !PartStructureEditable(target)) throw new InvalidOperationException("パーツの構造は定義側で編集してください。");
        if (node.Kind == ObjectKind.Canvas || !target.IsContainer || node == target || Walk(node).Contains(target)) throw new InvalidOperationException("この親には移動できません。");
        if (node.Kind == ObjectKind.Line && node.PointLine)
        {
            if (ContainerOperationError(d => d.ReparentPointLine(d.Find(node.Id)!, d.Find(target.Id)!)) is { } lineError)
                throw new InvalidOperationException(lineError);
            ReparentPointLine(node, target); return;
        }
        if (UsesGridCoordinates(node) && CoordinateGrid(target) is not null)
        {
            if (!Editable(node) || !Editable(target)) throw new InvalidOperationException("ロックされています。");
            Parent(node)!.Children.Remove(node); target.Children.Insert(0, node); return;
        }
        if (RequiresGrid(node))
        {
            if (GridFor(node) != GridContainer(target)) throw new InvalidOperationException("グリッド依存の内容は所属グリッドの外へ移動できません。");
            if (!Editable(node) || !Editable(target)) throw new InvalidOperationException("ロックされています。");
            PrepareGridGroups(target);
            Parent(node)!.Children.Remove(node); target.Children.Insert(0, node); return;
        }
        if (node.IsOrganizer)
        {
            if (ContainerOperationError(d => d.ReparentOrganizer(d.Find(node.Id)!, d.Find(target.Id)!)) is { } error)
                throw new InvalidOperationException(error);
            ReparentOrganizer(node, target); return;
        }
        if (!Editable(node) || !Editable(target)) throw new InvalidOperationException("ロックされています。");
        var world = World(node); var inverse = World(target); inverse.Invert(); world.Append(inverse);
        Parent(node)!.Children.Remove(node); target.Children.Insert(0, node);
        node.GridColumn = node.GridRow = null;
        node.PlacementOffsetX = node.PlacementOffsetY = 0;
        if (target.IsStateSelector) AssignNewState(target, node);
        node.UseParentLayout = false;
        node.PreservedTransform = null;
        double sx = Math.Sqrt(world.M11 * world.M11 + world.M12 * world.M12);
        double sy = Math.Sqrt(world.M21 * world.M21 + world.M22 * world.M22);
        // Text uses its editable font size after reparenting, never an implicit scale.
        if (node.Kind != ObjectKind.Text && (Math.Abs(sx - 1) > 1e-8 || Math.Abs(sy - 1) > 1e-8 || Math.Abs(world.M11 * world.M21 + world.M12 * world.M22) > 1e-8))
        {
            node.PreservedTransform = new() { M11 = world.M11, M12 = world.M12, M21 = world.M21, M22 = world.M22 };
            node.Angle = 0; node.X = world.OffsetX; node.Y = world.OffsetY;
            AdoptGridCoordinates(node);
            EnableParentLayout(node);
            return;
        }
        node.Angle = Math.Atan2(world.M12, world.M11) * 180 / Math.PI;
        node.X = node.Y = 0;
        var rotation = LocalMatrix(node);
        node.X = world.OffsetX - rotation.OffsetX; node.Y = world.OffsetY - rotation.OffsetY;
        AdoptGridCoordinates(node);
        EnableParentLayout(node);
    }

    public static SceneObject CreateGrid(string preset, int columns = 16, int rows = 12, double cellSize = 48)
    {
        var grid = new SceneObject { Kind = ObjectKind.Grid, Name = preset, Columns = columns, Rows = rows, CellSize = cellSize };
        if (preset == "空のグリッド") return grid;
        if (preset == "独立マス")
        {
            grid.Children = [
                new() { Kind = ObjectKind.GridText, Name = "グリッド文字" },
                new() { Kind = ObjectKind.CellFrame, Name = "領域枠", Color = "#000000", Thickness = 1 },
                new() { Kind = ObjectKind.Fill, Name = "セル塗り", Color = "#FFF2A8", UseCellMargin = true }
            ];
            return grid;
        }
        grid.Children = [
            new() { Kind = ObjectKind.Border, Name = "外枠罫線", Pattern = "外枠", Thickness = 2 },
            new() { Kind = ObjectKind.Border, Name = "内枠罫線", Pattern = "内側", Thickness = 1, Color = preset == "基本の方眼紙" ? "#AAB8C5" : "#162A40" },
            new() { Kind = ObjectKind.GridText, Name = preset == "将棋盤" ? "駒の文字" : "グリッド文字" },
            new() { Kind = ObjectKind.Fill, Name = preset == "クロスワード" ? "黒マス" : "セル塗り", Color = "#000000" }
        ];
        return grid;
    }

    public static (int Columns, int Rows) BorderDimensions(SceneObject border, SceneObject grid)
        => (grid.Columns - (border.ConnectCellCenters ? 1 : 0), grid.Rows - (border.ConnectCellCenters ? 1 : 0));
    public static bool BorderEdgeInside(SceneObject border, SceneObject grid, GridEdge edge)
    {
        var (columns, rows) = BorderDimensions(border, grid);
        return (edge.Diagonal == 0 || border.ConnectCellCenters) && edge.IsInside(columns, rows);
    }
    public static IEnumerable<GridEdge> BorderEdges(SceneObject border, SceneObject grid)
    {
        var (columns, rows) = BorderDimensions(border, grid);
        if (border.Pattern == "個別") return border.Edges;
        var edges = new List<GridEdge>();
        if (border.ConnectCellCenters && border.CenterDirections != "縦横")
            for (int c = 0; c < columns; c++) for (int r = 0; r < rows; r++)
                if (border.Pattern is "すべて" or "内側")
                { edges.Add(new(c, r, false) { Diagonal = 1 }); edges.Add(new(c, r, false) { Diagonal = -1 }); }
        if (border.ConnectCellCenters && border.CenterDirections == "斜め") return edges;
        for (int c = 0; c <= columns; c++) for (int r = 0; r < rows; r++)
            if (border.Pattern == "すべて" || (c == 0 || c == columns ? border.Pattern == "外枠" : border.Pattern == "内側")) edges.Add(new(c, r, true));
        for (int r = 0; r <= rows; r++) for (int c = 0; c < columns; c++)
            if (border.Pattern == "すべて" || (r == 0 || r == rows ? border.Pattern == "外枠" : border.Pattern == "内側")) edges.Add(new(c, r, false));
        return edges;
    }

    public void ToggleEdge(SceneObject border, GridEdge edge)
    {
        var grid = GridFor(border) ?? throw new InvalidOperationException("グリッドがありません。");
        border.Edges = BorderEdges(border, grid).ToHashSet(); border.Pattern = "個別";
        if (!border.Edges.Remove(edge)) border.Edges.Add(edge);
    }

    public void ResizeGrid(SceneObject grid, int columns, int rows, double cellSize, double margin, double? verticalMargin = null, double? separateCellHeight = null)
    {
        double my = verticalMargin ?? margin, height = separateCellHeight ?? cellSize;
        if (!double.IsFinite(my) || my < 0 || my >= height / 2) throw new InvalidOperationException("上下のマス内余白はマス寸法の半分未満にしてください。");
        if (grid.Kind != ObjectKind.Grid) throw new InvalidOperationException("グリッドを選択してください。");
        if (columns is < 1 or > 200 || rows is < 1 or > 200 || !double.IsFinite(cellSize) || cellSize < 12 || cellSize > 2048 || !double.IsFinite(height) || height < 12 || height > 2048 || !double.IsFinite(margin) || margin < 0 || margin >= cellSize / 2)
            throw new InvalidOperationException("マス数は1～200、マス寸法は12～2048、左右のマス内余白はマス寸法の半分未満にしてください。");
        bool Outside(int c, int r) => c >= columns || r >= rows;
        foreach (var child in GridMembers(grid))
        {
            if (child.Kind == ObjectKind.GridText && child.Glyphs.Any(g => Outside(g.Column, g.Row)))
                throw new InvalidOperationException($"「{child.Name}」の文字が変更後の範囲外になります。文字を移動・削除してから縮小してください。");
            if (child.Kind == ObjectKind.Image && child.SnapToCell && Outside(child.Column, child.Row))
                throw new InvalidOperationException($"「{child.Name}」の画像が変更後の範囲外になります。配置マスを変更してから縮小してください。");
            if (child.Kind == ObjectKind.EdgeSelection && child.StateEdges.Any(e => !e.Edge.IsInside(columns, rows)))
                throw new InvalidOperationException($"「{child.Name}」の辺が変更後の範囲外になります。先に範囲外の辺を空にしてください。");
            if (child.IsStateSelector && child.StateCells.Any(c => Outside(c.Column, c.Row)))
                throw new InvalidOperationException($"「{child.Name}」の配置が変更後の範囲外になります。先に範囲外のマスを空にしてください。");
            if (child.Kind == ObjectKind.Fill && child.FilledCells.Any(c => Outside(c.Column, c.Row)))
                throw new InvalidOperationException($"「{child.Name}」の塗りが変更後の範囲外になります。該当する塗りを削除してから縮小してください。");
        }
        if(grid.ColumnWidths.Any(p=>p.Key<columns && p.Value<=margin*2) || grid.RowHeights.Any(p=>p.Key<rows && p.Value<=my*2))
            throw new InvalidOperationException("マス内余白は個別に指定した列幅・行高の半分未満にしてください。");
        foreach(var line in GridMembers(grid).Where(n=>n.Kind==ObjectKind.Line && n.PointLine)) AdoptGridCoordinates(line);
        var resized = new SceneObject { Kind = ObjectKind.Grid, Columns = columns, Rows = rows };
        foreach (var border in GridMembers(grid).Where(n => n.Kind == ObjectKind.Border))
        {
            if (border.Pattern != "個別") { border.Edges.Clear(); continue; }
            if (columns == grid.Columns && rows == grid.Rows) continue;
            if (border.ConnectCellCenters)
            {
                border.Edges.RemoveWhere(e => !BorderEdgeInside(border, resized, e));
                continue;
            }
            // Legacy files and one-click border tools store complete frames as explicit edges.
            // Recognize those sets by geometry, not by a user-editable layer name.
            bool rebuilt = false;
            foreach (var pattern in new[] { "外枠", "内側", "すべて" })
            {
                foreach (bool? vertical in new bool?[] { null, true, false })
                {
                    IEnumerable<GridEdge> Edges(SceneObject g) => BorderEdges(new SceneObject { Pattern = pattern }, g).Where(e => vertical is null || e.Vertical == vertical);
                    var previous = Edges(grid).ToHashSet();
                    if (previous.Count == 0 || !border.Edges.SetEquals(previous)) continue;
                    border.Edges = Edges(resized).ToHashSet(); rebuilt = true; break;
                }
                if (rebuilt) break;
            }
            if (!rebuilt)
            {
                border.Edges = border.Edges.Select(e => new GridEdge(
                    e.Vertical && e.Column == grid.Columns ? columns : e.Column,
                    !e.Vertical && e.Row == grid.Rows ? rows : e.Row, e.Vertical))
                    .Where(e => e.IsInside(columns, rows)).ToHashSet();
            }
        }
        foreach (var frame in GridMembers(grid).Where(n => n.Kind == ObjectKind.CellFrame))
        {
            frame.FrameCells.RemoveWhere(c => c.Column >= columns || c.Row >= rows);
            PruneRegionLinks(frame, resized);
        }
        grid.ColumnWidths = grid.ColumnWidths.Where(p => p.Key < columns).ToDictionary();
        grid.RowHeights = grid.RowHeights.Where(p => p.Key < rows).ToDictionary();
        grid.Columns = columns; grid.Rows = rows; grid.CellSize = cellSize; grid.SeparateCellHeight = separateCellHeight; grid.Margin = margin; grid.MarginY = verticalMargin ?? margin;
        foreach (var line in GridMembers(grid).Where(n => n.Kind == ObjectKind.Line && n.PointLine)) AdoptGridCoordinates(line);
    }

    public List<Glyph> PlanText(SceneObject text, int column, int row, string input, bool vertical)
    {
        var grid = GridFor(text) ?? throw new InvalidOperationException("グリッド文字を選択してください。");
        if (input.Length == 0 || input.Any(char.IsControl)) throw new InvalidOperationException("改行や制御文字を含まない文字列を入力してください。");
        if (column < 0 || row < 0 || column >= grid.Columns || row >= grid.Rows) throw new InvalidOperationException("入力先がグリッドの範囲外です。");
        var result = new List<Glyph>(); var elements = StringInfo.GetTextElementEnumerator(input);
        while (elements.MoveNext())
        {
            if (column >= grid.Columns || row >= grid.Rows) break;
            result.Add(new Glyph { Column = column, Row = row, Text = elements.GetTextElement() });
            if (vertical) row++; else column++;
        }
        return result;
    }

    public static Rect CellRect(SceneObject grid, CellPosition cell, bool inset)
    {
        var rect = GridGeometry.For(grid).Cell(cell.Column, cell.Row);
        if (inset) rect = new(rect.X + grid.Margin, rect.Y + grid.MarginY, rect.Width - 2 * grid.Margin, rect.Height - 2 * grid.MarginY);
        return rect;
    }
    public static IEnumerable<CellPosition> FramedCells(SceneObject frame, SceneObject grid)
        => frame.FrameAllCells ? Enumerable.Range(0, grid.Rows).SelectMany(row => Enumerable.Range(0, grid.Columns).Select(col => new CellPosition(col, row))) : frame.FrameCells;
    public void SetFrameCells(SceneObject frame, IEnumerable<CellPosition> cells, bool? enabled)
    {
        var grid = GridFor(frame) ?? throw new InvalidOperationException("グリッド内の領域枠を選択してください。");
        if (frame.FrameAllCells) { frame.FrameCells = FramedCells(frame, grid).ToHashSet(); frame.FrameAllCells = false; }
        foreach (var cell in cells)
            if (enabled ?? !frame.FrameCells.Contains(cell)) frame.FrameCells.Add(cell); else frame.FrameCells.Remove(cell);
        PruneRegionLinks(frame, grid);
    }

    public void Validate(bool validateDefinitions = true)
    {
        if (Parts is null || Parts.Count > 128 || Parts.Any(p => p is null) || Parts.Select(p => p.Id).Distinct().Count() != Parts.Count)
            throw new InvalidDataException("部品ライブラリは128件以内で、IDが重複しないようにしてください。");
        if (validateDefinitions) foreach (var part in Parts) part.Validate(Parts);
        if (PdfExport is null) throw new InvalidDataException("PDF出力設定が不正です。");
        PdfExport.Validate();
        if(TextRules is null) throw new InvalidDataException("組版設定がありません。");
        TextRules.Validate();
        if(CommonPaper is not null) { if(CommonPaper.Children.Count!=0) throw new InvalidDataException("共通の用紙設定にオブジェクトは格納できません。"); new SceneDocument {Canvas=CommonPaper}.Validate(false); }
        NormalizePages();
        if (Canvas is not null && Canvas.CanvasUnit is not ("px" or "mm")) throw new InvalidDataException("キャンバスの単位はpxまたはmmです。");
        if (Version != 4 || Canvas is null || Canvas.Kind != ObjectKind.Canvas) throw new InvalidDataException("未対応のプロジェクト形式です。");
        ValidateVisibilityPresets();
        var ids = new HashSet<string>();
        void Check(SceneObject node, SceneObject? parent, int depth)
        {
            if (node is null || depth > 24 || ids.Count > 5000 || string.IsNullOrWhiteSpace(node.Id) || !ids.Add(node.Id)) throw new InvalidDataException("階層が深すぎるか、IDが重複しています。");
            if (node.Part is { } reference && (node.Kind != ObjectKind.Group || reference.Overrides is null || !Parts.Any(p => p.Id == reference.DefinitionId)))
                throw new InvalidDataException("パーツの参照が不正です。");
            if (!Enum.IsDefined(node.Kind) || node.Children is null || node.Name is null || node.Name.Length > 200 || node.Glyphs is null || node.Edges is null || node.FilledCells is null) throw new InvalidDataException("オブジェクトが不正です。");
            if (node.FrameCells is null || node.RegionLinks is null || !double.IsFinite(node.MarginY)) throw new InvalidDataException("領域枠またはマス内余白が不正です。");
            if (node.BorderEndCap is not (null or "中央まで" or "四角" or "丸")) throw new InvalidDataException("罫線の端の形が不正です。");
            if (node.Style is null || !double.IsFinite(node.Style.OutlineWidth) || node.Style.OutlineWidth < 0 || node.Style.OutlineWidth > 64) throw new InvalidDataException("縁取りの太さは0～64pxで指定してください。");
            if (!double.IsFinite(node.LineCellWidth) || !double.IsFinite(node.LineCellHeight) || node.LineCellWidth < 0 || node.LineCellHeight < 0
                || node.LineColumnWidths is {} widths && (widths.Length is < 1 or > 200 || widths.Any(v=>!double.IsFinite(v) || v<12 || v>2048))
                || node.LineRowHeights is {} heights && (heights.Length is < 1 or > 200 || heights.Any(v=>!double.IsFinite(v) || v<12 || v>2048)))
                throw new InvalidDataException("ラインのマス寸法が不正です。");
            _ = (Color)ColorConverter.ConvertFromString(node.Style.OutlineColor);
            if (parent is not null && (node.Kind == ObjectKind.Canvas || !parent.IsContainer)) throw new InvalidDataException("不正な親子構造です。");
            if (node.IsGridContent && (GridFor(node) is null || node.Angle != 0)) throw new InvalidDataException("マスに配置する内容はグリッド内で管理し、個別に回転できません。");
            if (!double.IsFinite(node.CornerRadius) || node.CornerRadius < 0 || node.CornerRadius > 10000) throw new InvalidDataException("角丸半径が不正です。");
            if (node.LineVertices is { } vertices && (vertices.Count < 2 || vertices.Count > 1000 || vertices.Any(p => p is null || new[] { p.X, p.Y, p.InX, p.InY, p.OutX, p.OutY }.Any(v => !double.IsFinite(v) || Math.Abs(v) > 1000000)))) throw new InvalidDataException("ラインの点が不正です。");
            foreach (var value in new[] { node.X, node.Y, node.Angle, node.Width, node.Height, node.Dpi, node.Padding, node.CellSize, node.CellHeight, node.Margin, node.Thickness, node.FontSize, node.EndX, node.EndY, node.ControlX, node.ControlY, node.ArrowSize })
                if (!double.IsFinite(value) || Math.Abs(value) > 100000) throw new InvalidDataException("数値が範囲外です。");
            if (node.Width < 1 || node.Height < 1 || node.Dpi < 1 || node.Dpi > 2400 || node.Padding < 0 || node.Padding > 1000 || node.Thickness < 0 || node.Thickness > 64 || node.FontSize < 1 || node.FontSize > 512 || node.ArrowSize < 1 || node.ArrowSize > 200) throw new InvalidDataException("サイズ・DPI・線幅が範囲外です。");
            foreach (var color in new[] { node.Color, node.FillColor, node.Background }) _ = (Color)ColorConverter.ConvertFromString(color);
            if (string.IsNullOrWhiteSpace(node.Font) || node.Text is null || node.Text.Length > 10000) throw new InvalidDataException("文字設定が不正です。");
            if (node.LineStyle is not ("実線" or "破線" or "点線") || node.Pattern is not ("個別" or "外枠" or "内側" or "すべて") || node.PathKind is not ("直線" or "折れ線" or "曲線" or "角丸折れ線" or "なめらかな曲線" or "ベジェ曲線" or "B-スプライン") || node.Shape is not ("四角" or "角丸" or "楕円") || node.Alignment is not ("左上" or "上" or "右上" or "左" or "中央" or "右" or "左下" or "下" or "右下") || node.StartArrow is not ("なし" or "三角" or "開いた矢印") || node.EndArrow is not ("なし" or "三角" or "開いた矢印")) throw new InvalidDataException("種類の設定が不正です。");
            if (node.Kind == ObjectKind.Grid && (node.Columns is < 1 or > 200 || node.Rows is < 1 or > 200 || node.CellSize < 12 || node.CellSize > 2048 || node.CellHeight < 12 || node.CellHeight > 2048 || node.Margin < 0 || node.Margin >= node.CellSize / 2 || node.MarginY < 0 || node.MarginY >= node.CellHeight / 2)) throw new InvalidDataException("マス数は1～200、マス寸法は12～2048、左右・上下のマス内余白はマス寸法の半分未満にしてください。");
            if (node.Kind == ObjectKind.Grid) ValidateGridAxisSizes(node, node.ColumnWidths, node.RowHeights);
            if (node.IsGridContent && GridFor(node) is { } grid)
            {
                var extent = GridContentExtent(node, grid);
                if (!extent.IsEmpty && (extent.Left + node.X < -0.001 || extent.Top + node.Y < -0.001 ||
                    extent.Right + node.X > GridGeometry.For(grid).Width + 0.001 || extent.Bottom + node.Y > GridGeometry.For(grid).Height + 0.001))
                    throw new InvalidDataException("罫線・グリッド文字はグリッドの範囲外へ移動できません。");
                bool In(int c, int r) => c >= 0 && r >= 0 && c < grid.Columns && r < grid.Rows;
                if (node.FrameCells.Any(c => !In(c.Column, c.Row))) throw new InvalidDataException("領域枠の対象がグリッドの範囲外です。");
                if (node.Edges.Any(e => !BorderEdgeInside(node, grid, e)) || node.FilledCells.Any(c => !In(c.Column, c.Row)) || node.Glyphs.Any(g => g is null || !In(g.Column, g.Row) || g.Text is null || (g.Text.Length == 0 || !g.InCellText && new StringInfo(g.Text).LengthInTextElements != 1) || g.Text.Any(char.IsControl) || g.Size.HasValue && (!double.IsFinite(g.Size.Value) || g.Size < 1 || g.Size > 512))) throw new InvalidDataException("範囲外のマス・辺または不正な文字があります。縮小する場合は先に範囲外の内容を削除してください。");
                if (node.Glyphs.Select(g => (g.Column, g.Row)).Distinct().Count() != node.Glyphs.Count) throw new InvalidDataException("文字のマスが重複しています。");
                if (node.Kind == ObjectKind.Image && !In(node.Column, node.Row)) throw new InvalidDataException("画像の配置マスが範囲外です。");
            }
            if (node.Kind == ObjectKind.Group && node.OrganizeOnly && (node.X != 0 || node.Y != 0 || node.Angle != 0)) throw new InvalidDataException("整理用グループは移動・回転できません。");
            if (node.Kind == ObjectKind.Group && RequiresGrid(node) && !node.OrganizeOnly) throw new InvalidDataException("グリッド依存の内容を含むグループは整理用にしてください。");
            if(node.Kind==ObjectKind.TextFrame) { if(node.TextFrame is null) throw new InvalidDataException("文字フレームの設定がありません。"); node.TextFrame.Validate(); }
            ValidateObjectLayout(node);
            ValidateRegionFrame(node);
            ValidateCellSelection(node, node.IsStateSelector ? GridFor(node) : parent);
            if (node.ImageData is not null) _ = Document.DecodeImage(node.ImageData);
            foreach (var child in node.Children) Check(child, node, depth + 1);
        }
        foreach(var page in Pages) { if(page.Canvas.Kind!=ObjectKind.Canvas || page.Canvas.CanvasUnit is not ("px" or "mm")) throw new InvalidDataException("ページのキャンバス設定が不正です。"); Check(page.Canvas, null, 0); }
    }

    public void Save(string path)
    {
        EnableParentLayouts(); Validate(); var bytes = JsonSerializer.SerializeToUtf8Bytes(this, JsonOptions);
        if (bytes.Length > 100_000_000) throw new InvalidDataException("プロジェクトは100MB以下にしてください。");
        var temporary = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try { File.WriteAllBytes(temporary, bytes); File.Move(temporary, path, true); }
        finally { if (File.Exists(temporary)) File.Delete(temporary); }
    }
    public static SceneDocument Load(string path)
    {
        if (new FileInfo(path).Length > 100_000_000) throw new InvalidDataException("プロジェクトは100MB以下にしてください。");
        var json = File.ReadAllText(path); using var parsed = JsonDocument.Parse(json);
        var version = parsed.RootElement.TryGetProperty("Version", out var v) ? v.GetInt32() : 1;
        var scene = version is 1 or 2 ? Migrate(Document.Load(path)) : Restore(json);
        scene.Validate();
        foreach (var node in scene.All().ToList()) scene.AdoptGridCoordinates(node);
        scene.EnableParentLayouts();
        scene.Validate(); return scene;
    }
    public static SceneDocument Migrate(Document old)
    {
        var scene = new SceneDocument();
        var grid = new SceneObject { Kind = ObjectKind.Grid, Name = "グリッド", Columns = old.Columns, Rows = old.Rows, CellSize = old.CellSize, Margin = old.Margin };
        double padding = Math.Ceiling(Math.Max(old.Strokes.Max(s => s.Width), old.WallStroke.Width) / 2) + 1;
        grid.X = grid.Y = padding;
        scene.Canvas.AutoSize = false; scene.Canvas.X = scene.Canvas.Y = 0;
        scene.Canvas.Width = GridGeometry.For(grid).Width + padding * 2; scene.Canvas.Height = GridGeometry.For(grid).Height + padding * 2;
        scene.Canvas.Children.Add(grid);
        SceneObject Border(string name, Stroke stroke, IEnumerable<GridEdge> edges) => new() { Kind = ObjectKind.Border, Name = name, SquareCaps = false, Color = stroke.Color, Thickness = stroke.Width, LineStyle = stroke.Kind, Edges = edges.ToHashSet() };
        grid.Children.Add(Border("個別罫線", old.WallStroke, old.Walls));
        grid.Children[0].SquareCaps = true; grid.Children[0].JoinSegments = false;
        var all = BorderEdges(new SceneObject { Pattern = "すべて" }, grid).ToList();
        // Horizontal strokes were drawn after vertical strokes in the original renderer.
        foreach (int i in new[] { 1, 3, 0, 2 })
            grid.Children.Add(Border(new[] { "外枠・縦", "外枠・横", "内枠・縦", "内枠・横" }[i], old.Strokes[i], all.Where(e =>
                e.Vertical == (i % 2 == 0) && (e.Vertical ? e.Column == 0 || e.Column == grid.Columns : e.Row == 0 || e.Row == grid.Rows) == (i < 2))));
        grid.Children.Add(new SceneObject { Kind = ObjectKind.GridText, Name = "グリッド文字", Color = "#000000", Glyphs = old.Cells.Where(c => c.Text.Length > 0).Select(c => new Glyph { Column = c.Column, Row = c.Row, Text = c.Text, Font = c.Font, Size = c.FontSize }).ToList() });
        foreach (var cell in old.Cells.Where(c => c.Image is not null))
            grid.Children.Add(new SceneObject { Kind = ObjectKind.Image, Name = $"画像 {cell.Column + 1},{cell.Row + 1}", ImageData = cell.Image, SnapToCell = true, Column = cell.Column, Row = cell.Row });
        return scene;
    }
}
