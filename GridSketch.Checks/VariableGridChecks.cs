using System.Windows;
using System.Reflection;
using GridSketch;

internal static class VariableGridChecks
{
    public static void Run(MainWindow window)
    {
        void Check(bool value,string message) { if(!value) throw new Exception(message); }
        var doc=new SceneDocument(); var grid=SceneDocument.CreateGrid("基本の方眼紙",3,3,40);
        doc.Canvas.Children.Add(grid);
        var line=new SceneObject { Kind=ObjectKind.Line, PointLine=true, GridColumn=1, GridRow=1, EndX=80,EndY=40,ControlX=40,ControlY=-20 };
        grid.Children.Add(line); doc.AdoptGridCoordinates(line);
        var end=doc.LinePoint(line,LineHandle.End); var control=doc.LinePoint(line,LineHandle.Control);
        doc.SetGridAxisSizes(grid,new(){{0,20},{1,100}},new(){{1,80}}); doc.Validate();
        var metric=GridGeometry.For(grid);
        Check(metric.Width==160 && metric.Height==160,"Variable grid total dimensions");
        Check(SceneDocument.CellRect(grid,new(1,1),false)==new Rect(20,40,100,80),"Actual cell rectangle");
        Check(metric.ToGrid(new(70,80))==new Point(2,2) && metric.ToGrid(new(20,40))==new Point(1.5,1.5),"Cell centers and boundaries");
        foreach(double x in new[]{-1.0,0,.5,1,1.5,2.2,3,4}) Check(Math.Abs(metric.Horizontal.Coordinate(metric.Horizontal.Pixel(x))-x)<1e-8,"Axis round trip");
        Check(doc.LinePoint(line,LineHandle.End)==end && doc.LinePoint(line,LineHandle.Control)==control,"Line points follow grid coordinates after resizing");
        var restored=SceneDocument.Restore(doc.Snapshot());
        Check(restored.Find(grid.Id)!.ColumnWidths[1]==100,"Per-axis sizes survive serialization");
        doc.EditGridStructure(grid,false,1,1,false);
        Check(grid.ColumnWidths[2]==100 && !grid.ColumnWidths.ContainsKey(1) && doc.LinePoint(line,LineHandle.End).X==end.X+1,"Insert shifts overrides and line points");
        doc.EditGridStructure(grid,false,1,1,true);
        Check(grid.ColumnWidths[1]==100 && doc.LinePoint(line,LineHandle.End)==end,"Delete restores shifted overrides and points");
        var fill=new SceneObject { Kind=ObjectKind.Fill }; grid.Children.Add(fill);
        var stroke=new GridPaintStroke(doc,fill,grid,new(10,20)); stroke.Move(new(140,20));
        Check(fill.FilledCells.SetEquals(new[]{new CellPosition(0,0),new CellPosition(1,0),new CellPosition(2,0)}),"Paint crosses unequal-width cells");
        var selector=new SceneObject {Kind=ObjectKind.CellSelection,UseObjectLayout=true};
        var shape=new SceneObject {Kind=ObjectKind.Shape,UseParentLayout=true,LayoutSizing="広げる",LayoutRegion="親の外側",Color="#FFFF0000"};
        selector.Children.Add(shape); grid.Children.Add(selector); SceneDocument.AssignNewState(selector,shape);
        SceneDocument.SetCellState(selector,new(0,0),selector.States[0].Id); SceneDocument.SetCellState(selector,new(1,1),selector.States[0].Id);
        var renderer=new SceneRenderer(doc);
        Check(renderer.ObjectTemplate(shape,new Rect(0,0,100,80)).Bounds.Width>=99,"Template receives actual target size");
        Check(renderer.Export().PixelWidth>160,"Variable grid exports");
        var surface=new SceneSurface();surface.Refresh(doc);
        Point At(double x,double y)=>new(surface.OriginX+x,surface.OriginY+y);
        Check(surface.CellAt(grid,At(20,40))==new CellPosition(1,1) && surface.CellAt(grid,At(119,119))==new CellPosition(1,1),"Hit test follows variable boundaries");
        Check(surface.EdgeAt(grid,At(120,80),1)==new GridEdge(2,1,true),"Edge hit test uses accumulated sizes");
        var path=System.IO.Path.Combine(System.IO.Path.GetTempPath(),"variable-grid");
        doc.Save(path+".gridsketch");
        Check(SceneDocument.Load(path+".gridsketch").Find(grid.Id)!.RowHeights[1]==80,"File save/load preserves row heights");
        PdfExporter.Save(doc,path+".pdf");
        var png=new System.Windows.Media.Imaging.PngBitmapEncoder();png.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(renderer.Export()));
        using(var file=System.IO.File.Create(path+".png")) png.Save(file);
        var original=doc.Snapshot();
        try {doc.SetGridAxisSizes(grid,new(){{1,2049}},new());throw new Exception("Invalid override accepted");} catch(System.IO.InvalidDataException) {}
        Check(doc.Snapshot()==original,"Invalid override leaves document unchanged");
        doc.ResizeGrid(grid,3,3,60,5);
        Check(GridGeometry.For(grid).Horizontal.Sizes.SequenceEqual(new double[]{20,100,60}),"Default size does not overwrite individual sizes");
        doc.SetGridAxisSizes(grid,new(),new());
        Check(GridGeometry.For(grid).Width==180,"Clear overrides returns to default");
        const BindingFlags flags=BindingFlags.NonPublic|BindingFlags.Instance;
        object? Call(string name,params object[] args)=>typeof(MainWindow).GetMethod(name,flags)!.Invoke(window,args);
        SceneDocument Current()=>(SceneDocument)typeof(MainWindow).GetField("document",flags)!.GetValue(window)!;
        Call("AddProjectTab",doc,null!);
        typeof(MainWindow).GetField("selectedId",flags)!.SetValue(window,grid.Id); Call("RefreshAll");
        foreach(bool cancel in new[]{true,false})
        {
            Exception? failure=null; string before=Current().Snapshot();
            window.Dispatcher.BeginInvoke(new Action(()=>
            {
                var dialog=window.OwnedWindows.Cast<Window>().Single(w=>w.Title=="行・列ごとのサイズ");
                try
                {
                    var root=(System.Windows.Controls.DockPanel)dialog.Content;
                    var tabs=root.Children.OfType<System.Windows.Controls.TabControl>().Single();
                    var panel=(System.Windows.Controls.DockPanel)((System.Windows.Controls.TabItem)tabs.Items[0]).Content;
                    var list=(System.Windows.Controls.StackPanel)panel.Children.OfType<System.Windows.Controls.ScrollViewer>().Single().Content;
                    var row=(System.Windows.Controls.Grid)list.Children[1];
                    row.Children.OfType<System.Windows.Controls.CheckBox>().Single().IsChecked=true;
                    row.Children.OfType<System.Windows.Controls.TextBox>().Single().Text="123";
                    dialog.UpdateLayout();
                    if(cancel) dialog.Close();
                    else root.Children.OfType<System.Windows.Controls.StackPanel>().Single().Children.OfType<System.Windows.Controls.Button>().Single(b=>Equals(b.Content,"OK")).RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent));
                }
                catch(Exception e) {failure=e;dialog.Close();}
            }));
            Call("OpenGridAxisSizes",Current().Find(grid.Id)!);
            if(failure is not null) throw failure;
            if(cancel) Check(Current().Snapshot()==before,"Dialog cancellation preserves sizes");
            else
            {
                Check(Current().Find(grid.Id)!.ColumnWidths[1]==123,"Dialog applies individual width");
                Call("Undo"); Check(Current().Snapshot()==before,"Axis settings undo atomically");
                Call("Redo");Check(Current().Find(grid.Id)!.ColumnWidths[1]==123,"Axis settings redo");
            }
        }
        Console.WriteLine("PASS: Variable row/column sizes, coordinates, line remapping, serialization, insertion/deletion, paint, templates and export");
    }
}
