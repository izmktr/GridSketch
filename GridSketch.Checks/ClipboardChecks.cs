using System.IO;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using GridSketch;

internal static class ClipboardChecks
{
    public static void Run(MainWindow window)
    {
        void Check(bool ok,string message){if(!ok)throw new Exception(message);Console.WriteLine("PASS: "+message);}
        const BindingFlags flags=BindingFlags.Instance|BindingFlags.NonPublic;
        object? Call(string name,params object[] args)=>typeof(MainWindow).GetMethod(name,flags)!.Invoke(window,args);
        SceneDocument Current()=>(SceneDocument)typeof(MainWindow).GetField("document",flags)!.GetValue(window)!;
        SceneObject Selected()=>Current().Find((string?)typeof(MainWindow).GetField("selectedId",flags)!.GetValue(window))!;
        int UndoCount()=>((Stack<string>)typeof(MainWindow).GetField("undo",flags)!.GetValue(window)!).Count;
        var viewport=(ScrollViewer)window.FindName("Viewport");var surface=(SceneSurface)window.FindName("Surface");
        void Select(SceneObject node){typeof(MainWindow).GetField("selectedId",flags)!.SetValue(window,node.Id);Call("RefreshAll");viewport.Focus();}
        void Paste(IDataObject data)=>Call("PasteClipboardData",data);
        var doc=new SceneDocument();Call("AddProjectTab",doc,null!);viewport.Focus();
        void CheckPropertyRouting(Panel host,string label)
        {
            var box=new TextBox {Text="beforeSELECTafter"};host.Children.Add(box);window.UpdateLayout();box.Focus();box.Select(6,6);
            bool reached=false;int count=Current().All().Count();
            // Supply the text at the control's preview stage, without changing the user's clipboard.
            box.AddHandler(CommandManager.PreviewCanExecuteEvent,new CanExecuteRoutedEventHandler((_,e)=>{if(e.Command==ApplicationCommands.Paste){e.CanExecute=true;e.Handled=true;}}));
            box.AddHandler(CommandManager.PreviewExecutedEvent,new ExecutedRoutedEventHandler((_,e)=>{if(e.Command==ApplicationCommands.Paste){reached=true;box.SelectedText="PASTED";e.Handled=true;}}));
            ApplicationCommands.Paste.Execute(null,box);
            Check(reached && box.Text=="beforePASTEDafter" && Current().All().Count()==count,label);
            if(typeof(MainWindow).GetField("canvasText",flags)!.GetValue(window) is not null)((TextBox)window.FindName("CanvasTextInput")).Focus();else viewport.Focus();
            host.Children.Remove(box);
        }
        CheckPropertyRouting((StackPanel)window.FindName("Properties"),"Paste command reaches property text editor instead of being swallowed by window");viewport.Focus();
        var text=new DataObject();text.SetText("日本語\r\n2行目");int undo=UndoCount();Paste(text);var first=Selected();
        Check(first.Kind==ObjectKind.Text && first.Text=="日本語\r\n2行目" && UndoCount()==undo+1,"Clipboard text creates a free-text object with line breaks and one undo");
        Paste(text);var second=Selected();Check(Current().Canvas.Children.IndexOf(second)==1 && UndoCount()==undo+2,"Each paste is independent and inserts below selected sibling");
        Call("Undo");Check(Current().Find(second.Id) is null && Current().Find(first.Id) is not null,"Undo removes only the latest pasted object");
        Select(Current().Canvas);
        var bitmap=BitmapSource.Create(2,1,96,96,PixelFormats.Bgra32,null,new byte[]{0,0,255,255,0,255,0,0},8);
        var mixed=new DataObject();mixed.SetImage(bitmap);mixed.SetText("image takes priority");Paste(mixed);var image=Selected();
        Check(image.Kind==ObjectKind.Image && image.Width/image.Height==2 && image.ImageData is not null,"Image takes priority outside text editing and preserves aspect ratio");
        var decoded=Document.DecodeImage(image.ImageData!);var pixels=new byte[8];new FormatConvertedBitmap(decoded,PixelFormats.Bgra32,null,0).CopyPixels(pixels,8,0);
        Check(pixels[3]==255 && pixels[7]==0,"Pasted image is embedded as PNG with alpha");
        var png=new DataObject();using var stream=new MemoryStream(image.ImageData!);stream.Position=2;png.SetData("PNG",stream);png.SetText("text");Select(Current().Canvas);Paste(png);
        Check(Selected().Kind==ObjectKind.Image && stream.Position==2,"PNG clipboard format preserves stream ownership and position");
        var group=new SceneObject {Kind=ObjectKind.Group,OrganizeOnly=true};Current().Canvas.Children.Add(group);Select(group);Paste(text);
        Check(Current().Parent(Selected())==group,"Paste respects expanded container insertion");
        group.LayerExpanded=false;Select(group);Paste(text);Check(Current().Parent(Selected())==Current().Canvas,"Paste respects collapsed container sibling insertion");
        var grid=SceneDocument.CreateGrid("空のグリッド",3,2,40);Current().Canvas.Children.Add(grid);var selector=new SceneObject {Kind=ObjectKind.CellSelection};grid.Children.Add(selector);Select(selector);Paste(mixed);
        Check(selector.States.Count==1 && selector.States[0].ObjectId==Selected().Id,"Paste into a selector registers the new template state");
        var free=Current().Find(first.Id)!;Select(free);
        var point=Current().World(free).Transform(new Point());Call("StartCanvasTextEdit",free,new Point(point.X+surface.OriginX,point.Y+surface.OriginY));
        CheckPropertyRouting((Panel)typeof(MainWindow).GetField("textFormattingPanel",flags)!.GetValue(window)!,"Formatting property paste takes priority over active canvas text session");
        ((TextBox)window.FindName("CanvasTextInput")).Focus();
        var edit=(CanvasTextEditSession)typeof(MainWindow).GetField("canvasText",flags)!.GetValue(window)!;edit.SelectAll();undo=UndoCount();int nodes=Current().All().Count();Paste(mixed);
        Check(free.Text=="image takes priority" && Current().All().Count()==nodes && UndoCount()==undo,"Text editing uses only clipboard text and preserves the edit undo session");
        var imageOnly=new DataObject();imageOnly.SetImage(bitmap);Paste(imageOnly);Check(free.Text=="image takes priority" && Current().All().Count()==nodes,"Image-only clipboard is ignored during text editing");
        var input=(TextBox)window.FindName("CanvasTextInput");var menu=(MenuItem)window.FindName("EditDocumentMenu");
        Call("CanvasTextInputLostFocus",input,new KeyboardFocusChangedEventArgs(Keyboard.PrimaryDevice,0,input,menu));
        Check(typeof(MainWindow).GetField("canvasText",flags)!.GetValue(window) is not null,"Opening Edit menu keeps canvas text editing active");
        Call("EndCanvasTextEdit");Check(UndoCount()==undo+1,"Text paste joins the existing text edit undo unit");
        var glyphs=new SceneObject {Kind=ObjectKind.GridText};grid.Children.Add(glyphs);Select(glyphs);Call("SelectTextCell",new CellPosition(0,0));
        var gridData=new DataObject();gridData.SetImage(bitmap);gridData.SetText("AB");Paste(gridData);
        Check(glyphs.Glyphs.Count==2 && glyphs.Glyphs[0].Text=="A" && Current().All().Count()==nodes+1,"Grid input pastes text into cells without adding an image");
        viewport.Focus();Select(Current().Canvas);var oversized=new DataObject();oversized.SetText(new string('x',10001));
        bool rejected=false;try{Paste(oversized);}catch(TargetInvocationException ex)when(ex.InnerException is InvalidOperationException){rejected=true;}
        Check(rejected,"Oversized free text is rejected before document mutation");
    }
}
