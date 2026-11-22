using System.Reflection;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using GridSketch;

internal static class GridResizeChecks
{
    public static void Run(MainWindow window)
    {
        const BindingFlags flags=BindingFlags.Instance|BindingFlags.NonPublic;
        object? Call(string name,params object[] args)=>typeof(MainWindow).GetMethod(name,flags)!.Invoke(window,args);
        SceneDocument Current()=>(SceneDocument)typeof(MainWindow).GetField("document",flags)!.GetValue(window)!;
        void Check(bool ok,string message) {if(!ok) throw new Exception(message);}
        var doc=new SceneDocument();var grid=SceneDocument.CreateGrid("基本の方眼紙",3,3,40);doc.Canvas.Children.Add(grid);
        Call("AddProjectTab",doc,null!);typeof(MainWindow).GetField("selectedId",flags)!.SetValue(window,grid.Id);Call("RefreshAll");
        var surface=(SceneSurface)window.FindName("Surface");
        var move=(MouseEventHandler)typeof(MainWindow).GetMethod("SurfaceMove",flags)!.CreateDelegate(typeof(MouseEventHandler),window);
        surface.MouseMove-=move; // These method-level gestures do not press the physical mouse button.

        void Mode(string name)=>Call("ModeChanged",window.FindName(name),new RoutedEventArgs());
        Point At(double x,double y)
        {
            var p=Current().World(Current().Find(grid.Id)!).Transform(new Point(x,y));
            return new(surface.OriginX+p.X,surface.OriginY+p.Y);
        }
        Mode("AutoModeButton");Check(surface.ResizableGrid is null && surface.ShowSelectionBounds,"Auto grid mode must remain move");
        Mode("CellModeButton");Check(surface.ResizableGrid?.Id==grid.Id,"Edit mode exposes grid handles");
        surface.HoveredGridResize=new(false,0);window.UpdateLayout();
        var preview=new DrawingVisual();using(var dc=preview.RenderOpen())
        {
            dc.DrawRectangle(new VisualBrush(surface) { ViewboxUnits=BrushMappingMode.Absolute,Viewbox=new Rect(surface.OriginX-30,surface.OriginY-30,180,180),Stretch=Stretch.Fill },null,new Rect(0,0,360,360));
        }
        var bitmap=new System.Windows.Media.Imaging.RenderTargetBitmap(360,360,96,96,PixelFormats.Pbgra32);bitmap.Render(preview);
        var png=new System.Windows.Media.Imaging.PngBitmapEncoder();png.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(bitmap));
        using(var file=System.IO.File.Create(System.IO.Path.Combine(System.IO.Path.GetTempPath(),"grid-resize-headers.png"))) png.Save(file);
        surface.HoveredGridResize=null;
        Check(surface.GridResizeAt(At(40,-10))==new GridResizeHandle(false,0),"Column header hit");
        Check(surface.GridResizeAt(At(-10,80))==new GridResizeHandle(true,1),"Row header hit");
        Check(surface.GridResizeAt(At(40,20)) is null,"Canvas borders do not resize");
        var before=Current().Snapshot();
        Check((bool)Call("StartGridResize",At(40,-10),false)!,"Start column drag");
        Call("MoveGridResize",At(70,-10));Call("FinishGridResize",false);
        Check(Current().Find(grid.Id)!.ColumnWidths[0]==70,"Column drag changes width");
        Call("Undo");Check(Current().Snapshot()==before,"Drag undo restores all content");Call("Redo");
        Check(Current().Find(grid.Id)!.ColumnWidths[0]==70,"Drag redo");
        before=Current().Snapshot();
        Call("StartGridResize",At(-10,80),false);Call("MoveGridResize",At(-10,100));
        Call("HandleEditorShortcut",Key.Escape,ModifierKeys.None,false);
        Check(Current().Snapshot()==before,"Escape cancels row drag");
        Call("StartGridResize",At(70,-10),true);
        Check(!Current().Find(grid.Id)!.ColumnWidths.ContainsKey(0),"Double click restores base width");
        before=Current().Snapshot();Call("StartGridResize",At(40,-10),false);Call("MoveGridResize",At(40,-10));Call("FinishGridResize",false);
        Check(Current().Snapshot()==before,"Click without movement makes no override");
        Call("StartGridResize",At(-10,80),false);Call("MoveGridResize",At(-10,5000));Call("FinishGridResize",false);
        Check(Current().Find(grid.Id)!.RowHeights[1]==2048,"Drag maximum clamps to 2048");Call("Undo");
        var currentGrid=Current().Find(grid.Id)!;currentGrid.Angle=30;Call("RefreshAll");
        Check(surface.GridResizeAt(At(80,-10))==new GridResizeHandle(false,1),"Rotated grid header hit");
        var old=surface.LayoutTransform;surface.LayoutTransform=new ScaleTransform(2,2);
        Check(surface.GridResizeAt(At(80,-10))==new GridResizeHandle(false,1) && surface.GridResizeAt(At(80,-15)) is null,"Header thickness is constant on screen");surface.LayoutTransform=old;
        currentGrid.Locked=true;Call("RefreshAll");Check(surface.ResizableGrid is null,"Locked grid cannot resize");currentGrid.Locked=false;
        Mode("MoveModeButton");Check(surface.ResizableGrid is null,"Move mode hides headers");
        Mode("AutoModeButton");
        surface.MouseMove+=move;
        Console.WriteLine("PASS: Grid header drag, edit/auto modes, hit tests, cancel, reset, undo/redo, limits, rotation, zoom and lock");
    }
}
