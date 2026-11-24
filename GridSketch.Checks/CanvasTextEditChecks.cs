using System.Reflection;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using GridSketch;

internal static class CanvasTextEditChecks
{
    public static void Run(MainWindow window,string directory)
    {
        void Check(bool ok,string message) {if(!ok) throw new Exception(message);}
        var doc=new SceneDocument();var free=new SceneObject {Kind=ObjectKind.Text,Text="A👩‍💻か\u3099\nBC",FontSize=24};doc.Canvas.Children.Add(free);
        var edit=new CanvasTextEditSession(doc,free);edit.Select(1);edit.Select(2,true);
        Check(edit.SelectedText=="👩‍💻","Free text selection uses grapheme boundaries");edit.Delete(false);
        Check(free.Text=="Aか\u3099\nBC","Delete removes whole emoji");edit.Select(2);edit.Delete(true);Check(free.Text=="A\nBC","Backspace removes whole combining grapheme");
        edit.Select(0);edit.Move(Key.Down,false);Check(edit.Current.Line==1,"Free text follows visual rows");edit.SelectAll();Check(edit.SelectedText==free.Text,"Free text select all includes complete text");
        var node=new SceneObject {Kind=ObjectKind.TextFrame,Text="ABCDEF",FontSize=20,TextFrame=new(){Characters=2,Lines=2,Kinsoku=false}};doc.Canvas.Children.Add(node);
        edit=new(doc,node);Check(edit.VisibleEnd==4,"Only displayed frame prefix is editable");edit.SelectAll();Check(edit.SelectedText=="ABCD","Select all excludes hidden tail");edit.Replace("");
        Check(node.Text=="EF" && edit.VisibleEnd==2,"Deleting visible text reveals preserved tail");edit.SelectAll();edit.Replace("ABCDEF");edit.Select(edit.VisibleEnd);edit.Delete(false);
        Check(node.Text=="ABCDEF","Delete at visible end never deletes hidden text");edit.Replace("XY");Check(node.Text=="ABCDXYEF" && edit.Caret==4,"Insertion preserves overflow and clamps caret");
        edit.Select(0);edit.Move(Key.End,false);Check(edit.Caret==2 && edit.Current.Line==0,"End reaches trailing boundary of a wrapped line");
        edit.Move(Key.Down,false);Check(edit.Current.Line==1,"Arrow across frame rows");
        node.TextFrame.Vertical=true;edit.Rebuild();edit.Select(0);edit.Move(Key.Down,false);Check(edit.Caret==1,"Vertical down advances along text");edit.Move(Key.Left,false);Check(edit.Current.Line==1,"Vertical left moves to the next column");
        node.TextFrame.Sections=2;node.Text="ABCD\fEFGH秘密";edit.Rebuild();edit.SelectAll();Check(!edit.SelectedText.Contains("秘密"),"Selection across sections excludes hidden text");
        node.Text="\n\n秘密";node.TextFrame.Sections=1;edit.Rebuild();edit.SelectAll();Check(!edit.SelectedText.Contains("秘密"),"Empty displayed rows cannot expose hidden text through selection");
        node.Text="ABCD隠し\r\n本文";edit.Rebuild();edit.SelectAll();edit.Replace("X");Check(node.Text=="X隠し\r\n本文","Replacement preserves original hidden CRLF bytes");
        node.Text="";edit.Rebuild();edit.Replace("か\u3099👩‍💻");Check(edit.Caret==2 && edit.VisibleEnd==2,"Empty frame supports IME-size graphemes");
        const BindingFlags flags=BindingFlags.Instance|BindingFlags.NonPublic;
        object? Call(string name,params object[] args)=>typeof(MainWindow).GetMethod(name,flags)!.Invoke(window,args);
        SceneDocument Current()=>(SceneDocument)typeof(MainWindow).GetField("document",flags)!.GetValue(window)!;
        CanvasTextEditSession? Active()=>(CanvasTextEditSession?)typeof(MainWindow).GetField("canvasText",flags)!.GetValue(window);
        int UndoCount()=>((Stack<string>)typeof(MainWindow).GetField("undo",flags)!.GetValue(window)!).Count;
        void Select(SceneObject n) {typeof(MainWindow).GetField("selectedId",flags)!.SetValue(window,n.Id);Call("RefreshAll");}
        void Pump() {var frame=new DispatcherFrame();window.Dispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle,new Action(()=>frame.Continue=false));Dispatcher.PushFrame(frame);}
        Call("AddProjectTab",doc,null!);Select(free);Call("ModeChanged",window.FindName("AutoModeButton"),new RoutedEventArgs());
        var surface=(SceneSurface)window.FindName("Surface");var input=(TextBox)window.FindName("CanvasTextInput");
        Point At(SceneObject n,Point local) {var p=Current().World(n).Transform(local);return new(surface.OriginX+p.X,surface.OriginY+p.Y);}
        string before=Current().Snapshot();int undo=UndoCount();
        Check((bool)Call("StartCanvasTextEdit",free,At(free,new Point()))!,"Enter direct editing");
        Active()!.SelectAll();input.Text="a";Pump();input.Text="b";Pump();
        Check(free.Text=="ab" && Active() is not null && input.IsKeyboardFocused && UndoCount()==undo,"Consecutive input preserves mode/focus without intermediate undo");
        var composition=new TextComposition(InputManager.Current,input,"漢字");
        input.RaiseEvent(new TextCompositionEventArgs(Keyboard.PrimaryDevice,composition){RoutedEvent=TextCompositionManager.PreviewTextInputStartEvent});
        input.Text="かん";Pump();Check(free.Text=="ab","IME preedit must not mutate the document");
        input.RaiseEvent(new TextCompositionEventArgs(Keyboard.PrimaryDevice,composition){RoutedEvent=TextCompositionManager.PreviewTextInputEvent});input.Text="漢字";Pump();
        Check(free.Text=="ab漢字" && Active() is not null,"IME commit is applied once without leaving edit mode");
        Active()!.Select(0);Active()!.Move(Key.Right,false);Active()!.SelectAll();
        Call("EndCanvasTextEdit");Check(UndoCount()==undo+1 && surface.TextEdit is null,"One complete input mode is one undo");
        Call("Undo");Check(Current().Snapshot()==before,"Undo restores the entire session");Call("Redo");Check(Current().Find(free.Id)!.Text=="ab漢字","Redo restores complete input session");
        var frameNode=Current().Find(node.Id)!;frameNode.X=150;frameNode.Text="あいうえおかきくけこ";frameNode.TextFrame.Characters=2;frameNode.TextFrame.Lines=2;frameNode.TextFrame.Vertical=true;Select(frameNode);
        Check((bool)Call("StartCanvasTextEdit",frameNode,At(frameNode,new Point(20,20)))!,"Start vertical frame editing");
        Active()!.SelectAll();Check(Active()!.SelectedText=="あいうえ","Live frame select all excludes overflow");
        // Render a selected vertical frame; overlay must be separate from export.
        var exported=surface.Renderer!.Export();byte[] Pixels(BitmapSource b){var bytes=new byte[b.PixelWidth*b.PixelHeight*4];b.CopyPixels(bytes,b.PixelWidth*4,0);return bytes;}
        Call("UpdateCanvasTextCaret");window.UpdateLayout();var screenshot=new RenderTargetBitmap((int)window.ActualWidth,(int)window.ActualHeight,96,96,PixelFormats.Pbgra32);screenshot.Render(window);
        var encoder=new PngBitmapEncoder();encoder.Frames.Add(BitmapFrame.Create(screenshot));using(var file=File.Create(Path.Combine(directory,"canvas-text-edit.png"))) encoder.Save(file);
        Check(Pixels(exported).SequenceEqual(Pixels(surface.Renderer.Export())),"Selection and caret never enter exports");
        input.Text="終";Pump();Check(Current().Find(node.Id)!.Text=="終おかきくけこ","Frame replacement preserves hidden suffix");
        Active()!.Select(0);input.Text="先";Call("EndCanvasTextEdit");Pump();Check(Current().Find(node.Id)!.Text.StartsWith("先終"),"Leaving mode flushes queued input exactly once");
        frameNode=Current().Find(node.Id)!;Select(frameNode);before=Current().Snapshot();undo=UndoCount();
        Call("StartCanvasTextEdit",frameNode,At(frameNode,new Point(20,20)));Call("EndCanvasTextEdit");Check(Current().Snapshot()==before && UndoCount()==undo,"No-op editing creates no undo entry");
        surface.GuideMode="非表示";Check(!(bool)Call("StartCanvasTextEdit",frameNode,At(frameNode,new Point()))!,"Completed preview cannot start editing");surface.GuideMode="自動";
        frameNode.Locked=true;Check(!(bool)Call("StartCanvasTextEdit",frameNode,At(frameNode,new Point()))!,"Locked text cannot be edited");frameNode.Locked=false;
        Select(frameNode);Call("StartCanvasTextEdit",frameNode,At(frameNode,new Point(20,20)));input.Text="続";Pump();
        Call("AddProjectTab",new SceneDocument(),null!);Check(Active() is null && surface.TextEdit is null,"Tab switch closes the previous edit session");
        Console.WriteLine("PASS: Canvas text graphemes, visible-only frame edits, vertical/section navigation, overflow retention, IME/focus, session undo/redo, exports, locks and tab lifecycle");
    }
}
