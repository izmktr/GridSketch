using System.IO;
using System.Reflection;
using System.Windows.Controls;
using GridSketch;

internal static class GridSizeLimitChecks
{
    public static void Run(MainWindow window, string directory)
    {
        const BindingFlags flags=BindingFlags.NonPublic|BindingFlags.Instance;
        void Set(string name,object value)=>typeof(MainWindow).GetField(name,flags)!.SetValue(window,value);
        object? Call(string name,params object[] args)=>typeof(MainWindow).GetMethod(name,flags)!.Invoke(window,args);
        void Check(bool ok,string message) { if(!ok) throw new Exception(message); }
        var scene=new SceneDocument(); var grid=SceneDocument.CreateGrid("基本の方眼紙",3,1,2048);
        scene.Canvas.Children.Add(grid); scene.Validate();
        scene.ResizeGrid(grid,3,1,48,5);
        Call("AddProjectTab",scene,null!); Set("selectedId",grid.Id); Call("RefreshAll");
        var panel=(StackPanel)window.FindName("Properties");
        var box=PropertyChecks.Find<TextBox>(panel,"マスの大きさ（px）");
        var slider=PropertyChecks.Find<Slider>(panel,"マスの大きさ（px） スライダー");
        Check(slider.Maximum==Math.Log2(256),"Grid slider must retain the 256px limit");
        box.Text="2048"; LivePropertyChecks.Commit(window); window.UpdateLayout();
        Check(grid.CellSize==2048 && box.Text=="2048" && slider.Value==slider.Maximum,"Manual size must survive validation and slider synchronization");
        Call("Undo");
        var restored=(SceneDocument)typeof(MainWindow).GetField("document",flags)!.GetValue(window)!;
        Check(restored.Find(grid.Id)!.CellSize==48,"Large size edit must undo");
        Call("Redo"); restored=(SceneDocument)typeof(MainWindow).GetField("document",flags)!.GetValue(window)!;
        grid=restored.Find(grid.Id)!; Check(grid.CellSize==2048,"Large size edit must redo");
        restored.ResizeGrid(grid,3,1,2048,5,5,1024); Call("RefreshAll");
        panel=(StackPanel)window.FindName("Properties");
        PropertyChecks.Find<TextBox>(panel,"縦幅").Text="2048"; LivePropertyChecks.Commit(window);
        Check(grid.CellHeight==2048,"Independent cell height must accept 2048px");
        var path=Path.Combine(directory,"large-grid-size.gridsketch"); restored.Save(path);
        var loaded=SceneDocument.Load(path).Find(grid.Id)!;
        Check(loaded.CellSize==2048 && loaded.CellHeight==2048,"Large grid dimensions must survive saving and loading");
        grid.SeparateCellHeight=2049;
        try { restored.Validate(); throw new Exception("Oversized height accepted"); } catch(InvalidDataException) { }
        grid.SeparateCellHeight=2048; grid.CellSize=2049;
        try { restored.Validate(); throw new Exception("Oversized width accepted"); } catch(InvalidDataException) { }
        grid.CellSize=2048;
        new Document {Columns=3,Rows=1,CellSize=2048}.Validate();
        Set("savedState",restored.Snapshot());
        Console.WriteLine("PASS: Grid manual 2048px, slider 256px, independent height, validation, save/load and undo/redo");
    }
}
