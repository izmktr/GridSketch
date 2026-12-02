using System.IO;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using GridSketch;

internal static class TextFormattingChecks
{
    public static void Run(MainWindow window,string directory)
    {
        void Check(bool ok,string label){if(!ok)throw new Exception(label);Console.WriteLine("PASS: "+label);}
        var doc=new SceneDocument();var text=new SceneObject {Kind=ObjectKind.Text,Text="AB日本\nCD",FontSize=30};doc.Canvas.Children.Add(text);
        var edit=new CanvasTextEditSession(doc,text);edit.Select(1);edit.Select(4,true);
        edit.FormatSelection(f=>f with{Bold=true,Italic=true,Underline=true,Strike=true,Color="#FF0000",Background="#FFFF00",Size=40});
        Check(text.TextFormats is [{Start:1,Length:3}] && TextFormatting.Expand(text)[0].Bold==false,"Range formatting preserves unselected characters and compacts spans");
        var layout=new StyledTextLayout(text);Check(layout.Carets.Max(c=>c.Index)==7 && layout.Cells.Count==7,"Styled layout keeps all grapheme carets across lines");
        edit.Select(2);edit.Replace("X");Check(TextFormatting.Expand(text)[2].Bold && text.Text=="ABX日本\nCD","Insertion inherits formatting and shifts following ranges");
        edit.Select(1);edit.Select(3,true);edit.Replace("q");Check(text.Text=="Aq日本\nCD" && text.TextFormats.All(s=>s.Start+s.Length<=7),"Replacement remaps style ranges");
        edit.Select(0);edit.PendingFormat=new(){Bold=true,Baseline="super"};edit.Replace("2");Check(TextFormatting.Expand(text)[0] is {Bold:true,Baseline:"super"},"Caret-only style applies to subsequent typing");
        text.Text="かB";TextFormatting.Store(text,[new(){Bold=true},new(){Color="#00FF00"}]);edit=new(doc,text);edit.Select(1);edit.Replace("\u3099");doc.Validate();
        Check(TextFormatting.Expand(text).Length==2 && TextFormatting.Expand(text)[1].Color=="#00FF00","Combining insertion keeps valid grapheme spans and following styles");
        text.Text="A👩‍💻B";TextFormatting.Store(text,[new(),new(){Underline=true},new()]);edit=new(doc,text);edit.Select(1);edit.Select(2,true);edit.Delete(false);
        Check(text.Text=="AB" && text.TextFormats.Count==0,"Deleting an emoji removes its complete style range");
        text.Text="ABC";TextFormatting.Store(text,[new(){Bold=true},new(){Italic=true},new(){Strike=true}]);text.Text="AXBC";
        Check(TextFormatting.Expand(text)[2].Italic && TextFormatting.Expand(text)[3].Strike,"Property text edits preserve unchanged suffix formatting");
        var restored=SceneDocument.Restore(doc.Snapshot());Check(restored.Find(text.Id)!.TextFormats.Count==3,"Save and restore retain format ranges");
        text.Text="Bold italic underline strike\nH2O / x2\n文字色と背景";
        var styles=TextFormatting.Expand(text);for(int i=0;i<styles.Length;i++)styles[i]=new();
        for(int i=0;i<4;i++)styles[i]=new(){Bold=true};for(int i=5;i<11;i++)styles[i]=new(){Italic=true};for(int i=12;i<21;i++)styles[i]=new(){Underline=true};for(int i=22;i<28;i++)styles[i]=new(){Strike=true};
        int h=text.Text.IndexOf('H');styles[h+1]=new(){Baseline="sub",Color="#0000FF"};styles[h+7]=new(){Baseline="super",Color="#FF0000"};
        for(int i=styles.Length-6;i<styles.Length;i++)styles[i]=new(){Color="#AA0000",Background="#FFFF99",Size=42};
        TextFormatting.Store(text,styles);doc.Validate();
        var png=new PngBitmapEncoder();png.Frames.Add(BitmapFrame.Create(new SceneRenderer(doc).Export()));using(var f=File.Create(Path.Combine(directory,"text-formatting.png")))png.Save(f);
        PdfExporter.Save(doc,Path.Combine(directory,"text-formatting.pdf"));
        var richLayout=new StyledTextLayout(text);Check(richLayout.Bounds.Height>90 && richLayout.Drawing.Children.Count>0,"Mixed sizes and baseline positions expand text layout");
        const BindingFlags flags=BindingFlags.Instance|BindingFlags.NonPublic;
        object? Call(string name,params object[] args)=>typeof(MainWindow).GetMethod(name,flags)!.Invoke(window,args);
        Call("AddProjectTab",doc,null!);typeof(MainWindow).GetField("selectedId",flags)!.SetValue(window,text.Id);Call("RefreshAll");
        var surface=(SceneSurface)window.FindName("Surface");var p=doc.World(text).Transform(new Point());Call("StartCanvasTextEdit",text,new Point(p.X+surface.OriginX,p.Y+surface.OriginY));
        var active=(CanvasTextEditSession)typeof(MainWindow).GetField("canvasText",flags)!.GetValue(window)!;active.Select(0);active.Select(4,true);
        var undo=(Stack<string>)typeof(MainWindow).GetField("undo",flags)!.GetValue(window)!;int before=undo.Count;
        Call("ToggleTextFormat","bold");Check(!TextFormatting.Expand(text)[0].Bold && active.SelectedText=="Bold" && undo.Count==before,"Formatting selected canvas text retains selection and edit undo unit");
        active.Select(0);active.Select(6,true);Call("ToggleTextFormat","bold");Check(TextFormatting.Expand(text).Take(6).All(f=>f.Bold),"Mixed bold selection toggles uniformly on");
        var size=PropertyChecks.Find<TextBox>((StackPanel)window.FindName("Properties"),"選択文字のサイズ");size.Focus();size.Text="48";
        ((ScrollViewer)window.FindName("Viewport")).Focus();
        Check(TextFormatting.Expand(text).Take(6).All(f=>f.Size==48) && typeof(MainWindow).GetField("canvasText",flags)!.GetValue(window) is null,"Formatting field commits before keyboard focus leaves text editing");
        Call("EndCanvasTextEdit");Check(undo.Count==before+1,"Text formatting commits with the text session");
        Call("Undo");var current=(SceneDocument)typeof(MainWindow).GetField("document",flags)!.GetValue(window)!;Check(!TextFormatting.Expand(current.Find(text.Id)!)[5].Bold,"Undo restores original range formatting");
    }
}
