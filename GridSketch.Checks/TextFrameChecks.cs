using System.IO;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using GridSketch;

internal static class TextFrameChecks
{
    public static void Run(MainWindow window,string directory)
    {
        void Check(bool ok,string message) {if(!ok) throw new Exception(message);}
        var doc=new SceneDocument();var node=new SceneObject {Kind=ObjectKind.TextFrame,Name="文字フレーム",FontSize=20,Text="ABCDEFGHIJKLM",TextFrame=new(){Characters=3,Lines=2,Sections=2,SectionGap=10,Left=0,Right=0,Top=0,Bottom=0}};
        doc.Canvas.Children.Add(node);doc.Validate();var f=node.TextFrame;var metric=new TextFrameMetrics(node);
        Check(metric.Size==new Size(130,50),"Text frame dimensions from counts, advances and sections");
        var layout=TextFrameComposer.Compose(node,doc.TextRules);
        Check(layout.Glyphs.Count==12 && layout.HiddenCharacters==1 && layout.Glyphs[6].Center==new Point(80,10),"Horizontal sections flow left to right, overflow retained");
        f.Vertical=true;metric=new(node);layout=TextFrameComposer.Compose(node,doc.TextRules);
        Check(metric.Size==new Size(50,130) && layout.Glyphs[0].Center==new Point(40,10) && layout.Glyphs[3].Center==new Point(10,10) && layout.Glyphs[6].Center==new Point(40,80),"Vertical columns right to left, sections top to bottom");
        f.Vertical=false;node.Text="A\n\nB\fC";layout=TextFrameComposer.Compose(node,doc.TextRules);
        Check(layout.Glyphs.Select(g=>g.Text).SequenceEqual(new[]{"A","B"}) && layout.Glyphs[1].Section==1 && layout.HiddenCharacters==1,"Explicit empty lines and section breaks");
        node.Text="ABC\fD";layout=TextFrameComposer.Compose(node,doc.TextRules);
        Check(layout.Glyphs[3].Section==1 && layout.Glyphs[3].Line==0,"Explicit section break after full line");
        f.Characters=10;f.Lines=2;f.Sections=1;node.Text=new string('あ',10)+"。次";
        layout=TextFrameComposer.Compose(node,doc.TextRules);
        Check(layout.Glyphs[10].Line==0 && layout.Glyphs[11].Line==1 && layout.Glyphs[1].Center.X-layout.Glyphs[0].Center.X==18,"Kinsoku pulls one character with at most 10 percent compression");
        f.Characters=3;node.Text="あいう。";layout=TextFrameComposer.Compose(node,doc.TextRules);
        Check(layout.Glyphs[2].Line==1 && layout.Glyphs[3].Line==1,"Short lines push one character instead of excessive compression");
        f.Characters=1;node.Text="あ。。";layout=TextFrameComposer.Compose(node,doc.TextRules);
        Check(layout.Glyphs.Count==2 && layout.Violations.Count>0,"Unsatisfied kinsoku remains bounded");
        f.Characters=2;node.Text="A\n。B";layout=TextFrameComposer.Compose(node,doc.TextRules);
        Check(layout.Glyphs[1].Line==1,"Kinsoku does not cross explicit newline");
        node.Text="か\u3099👩‍💻\n終";layout=TextFrameComposer.Compose(node,doc.TextRules);
        Check(layout.Glyphs.Count==3 && layout.Glyphs[0].Text.Length==2 && layout.Glyphs[1].Text=="👩‍💻","Grapheme clusters occupy a single cell");
        f.Characters=3;f.Lines=2;node.FontSize=40;metric=new(node);
        Check(metric.Size==new Size(120,100),"Relative advances follow font size");
        f.FixedCharacterAdvance=true;f.CharacterPixels=20;metric=new(node);Check(metric.Size.Width==80,"Fixed advance stays fixed");
        f.FixedCharacterAdvance=false;node.FontSize=20;
        Check(TextFrameComposer.VerticalGlyph("A",node.Font,doc.TextRules).Rotate,"Default Latin rotation");
        doc.TextRules.Upright="A";Check(!TextFrameComposer.VerticalGlyph("A",node.Font,doc.TextRules).Rotate,"Upright override takes priority");
        var defaults=Path.Combine(directory,"text-rules-test.json");TextRuleDefaults.Save(doc.TextRules,defaults);
        Check(TextRuleDefaults.Load(defaults).Upright=="A","Global defaults save/load independently");
        var path=Path.Combine(directory,"text-frame.gridsketch");doc.Save(path);var loaded=SceneDocument.Load(path);
        Check(loaded.TextRules.Upright=="A" && loaded.Find(node.Id)!.Text==node.Text,"Project rules and full text survive file save/load");
        node.Text="";Check(new SceneRenderer(doc).Bounds[node.Id].Width==60,"Empty text frame retains selectable bounds");
        Check(new SceneRenderer(doc).PickLayer(new Point(30,25))==node,"Empty frame can be selected with canvas picking");
        node.Text="原稿用紙のように文章を配置します。\n日本語（縦書き）ABC123。\f次の段です。";
        f.Characters=10;f.Lines=6;f.Sections=2;f.SectionGap=20;f.Left=f.Right=f.Top=f.Bottom=12;
        void Export(string name)
        {
            var renderer=new SceneRenderer(doc);var png=new PngBitmapEncoder();png.Frames.Add(BitmapFrame.Create(renderer.Export()));
            using(var file=File.Create(Path.Combine(directory,name+".png"))) png.Save(file);
            PdfExporter.Save(doc,Path.Combine(directory,name+".pdf"));
        }
        Export("text-frame-horizontal");f.Vertical=true;Export("text-frame-vertical");f.Vertical=false;
        const BindingFlags flags=BindingFlags.Instance|BindingFlags.NonPublic;
        object? Call(string name,params object[] args)=>typeof(MainWindow).GetMethod(name,flags)!.Invoke(window,args);
        SceneDocument Current()=>(SceneDocument)typeof(MainWindow).GetField("document",flags)!.GetValue(window)!;
        Call("AddProjectTab",doc,null!);typeof(MainWindow).GetField("selectedId",flags)!.SetValue(window,node.Id);Call("RefreshAll");
        Call("ModeChanged",window.FindName("AutoModeButton"),new RoutedEventArgs());
        void Screenshot(FrameworkElement view,string name)
        {
            view.UpdateLayout();var bitmap=new RenderTargetBitmap((int)Math.Ceiling(view.ActualWidth),(int)Math.Ceiling(view.ActualHeight),96,96,PixelFormats.Pbgra32);bitmap.Render(view);
            var encoder=new PngBitmapEncoder();encoder.Frames.Add(BitmapFrame.Create(bitmap));using var file=File.Create(Path.Combine(directory,name+".png"));encoder.Save(file);
        }
        Screenshot(window,"text-frame-window");
        var surface=(SceneSurface)window.FindName("Surface");
        var move=(MouseEventHandler)typeof(MainWindow).GetMethod("SurfaceMove",flags)!.CreateDelegate(typeof(MouseEventHandler),window);surface.MouseMove-=move;
        Point At(Point local) {var world=Current().World(Current().Find(node.Id)!).Transform(local);return new(surface.OriginX+world.X,surface.OriginY+world.Y);}
        var before=Current().Snapshot();metric=new(node);var right=SceneSurface.FrameHandlePoint(metric.Size,3);
        Check((bool)Call("StartTextFrameResize",At(right))!,"Start text frame handle drag");
        Call("MoveTextFrameResize",At(right+new Vector(41,0)));Call("FinishTextFrameResize",false);
        Check(Current().Find(node.Id)!.TextFrame.Characters==11 && Current().Find(node.Id)!.TextFrame.Left==12,"Multi-section drag changes character count, not margins");
        Call("Undo");Check(Current().Snapshot()==before,"Frame resize is one undo");Call("Redo");
        var current=Current().Find(node.Id)!;metric=new(current);right=SceneSurface.FrameHandlePoint(metric.Size,3);before=Current().Snapshot();
        Call("StartTextFrameResize",At(right));Call("MoveTextFrameResize",At(right+new Vector(80,0)));Call("HandleEditorShortcut",Key.Escape,ModifierKeys.None,false);
        Check(Current().Snapshot()==before,"Escape restores full text frame");
        current=Current().Find(node.Id)!;current.Angle=30;Call("RefreshAll");metric=new(current);
        var left=SceneSurface.FrameHandlePoint(metric.Size,7);var opposite=At(SceneSurface.FrameHandlePoint(metric.Size,3));
        Call("StartTextFrameResize",At(left));Call("MoveTextFrameResize",At(left-new Vector(40,0)));Call("FinishTextFrameResize",false);
        current=Current().Find(node.Id)!;var newOpposite=At(SceneSurface.FrameHandlePoint(new TextFrameMetrics(current).Size,3));
        Check((surface.ToWorld(newOpposite)-surface.ToWorld(opposite)).Length<.001,"Opposite edge remains fixed on rotated resize");
        surface.MouseMove+=move;
        // Invalid numeric input must not leave editor closures pointing at obsolete settings.
        var panel=(StackPanel)window.FindName("Properties");var box=PropertyChecks.Find<TextBox>(panel,"1行の文字数");box.Text="0";box.Text="12";LivePropertyChecks.Commit(window);
        Check(Current().Find(node.Id)!.TextFrame.Characters==12,"Property editing recovers after invalid count");
        Exception? failure=null;before=Current().Snapshot();
        window.Dispatcher.BeginInvoke(new Action(()=>
        {
            var dialog=window.OwnedWindows.Cast<Window>().Single(w=>w.Title.StartsWith("文章を編集 —"));
            try {Screenshot(dialog,"text-frame-editor");var root=(DockPanel)dialog.Content;root.Children.OfType<TextBox>().Single().Text="本文編集\n追加";root.Children.OfType<StackPanel>().Single().Children.OfType<Button>().First().RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));}
            catch(Exception e) {failure=e;dialog.Close();}
        }));
        Call("OpenTextFrameEditor",Current().Find(node.Id)!);if(failure is not null) throw failure;
        Check(Current().Find(node.Id)!.Text=="本文編集\n追加","Text editor applies full body");Call("Undo");Check(Current().Snapshot()==before,"Body editor undoes as a unit");
        before=Current().Snapshot();failure=null;
        window.Dispatcher.BeginInvoke(new Action(()=>
        {
            var dialog=window.OwnedWindows.Cast<Window>().Single(w=>w.Title=="プロジェクトの組版設定");
            try
            {
                Screenshot(dialog,"text-frame-rules");var root=(DockPanel)dialog.Content;var settings=(StackPanel)root.Children.OfType<ScrollViewer>().Single().Content;
                settings.Children.OfType<TextBox>().ElementAt(1).Text="ABC";
                root.Children.OfType<StackPanel>().Single().Children.OfType<Button>().First().RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
            }
            catch(Exception e){failure=e;dialog.Close();}
        }));
        Call("OpenTextCompositionSettings");if(failure is not null) throw failure;
        Check(Current().TextRules.Upright=="ABC","Project composition settings apply");Call("Undo");Check(Current().Snapshot()==before,"Composition settings undo");
        var menu=(MenuItem)window.FindName("AddDocumentMenu");var item=menu.Items.OfType<MenuItem>().Single(m=>Equals(m.Tag,"TextFrame"));
        typeof(MainWindow).GetField("selectedId",flags)!.SetValue(window,Current().Canvas.Id);Call("RefreshAll");
        int previousCount=Current().All().Count(n=>n.Kind==ObjectKind.TextFrame);Call("AddClick",item,new RoutedEventArgs());
        Check(Current().All().Count(n=>n.Kind==ObjectKind.TextFrame)==previousCount+1,"Add menu creates a text frame");Call("Undo");
        Console.WriteLine("PASS: Text frames, horizontal/vertical sections, relative/fixed advances, bounded kinsoku, graphemes, defaults/project persistence, PNG/PDF, picking, drag/rotation, cancel, undo and editor");
    }
}
