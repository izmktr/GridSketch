using System.IO;
using System.Reflection;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using GridSketch;

internal static class PageChecks
{
    public static void Run(MainWindow window,string directory)
    {
        void Check(bool ok,string label) {if(!ok) throw new Exception(label);Console.WriteLine("PASS: "+label);}
        var doc=new SceneDocument();doc.Canvas.AutoSize=false;doc.Canvas.Width=300;doc.Canvas.Height=400;doc.Canvas.Dpi=96;
        var layoutDoc=new SceneDocument();layoutDoc.Canvas.AutoSize=false;layoutDoc.EnsureCommonPaper();
        var fitted=new SceneObject {Kind=ObjectKind.Shape,UseParentLayout=true,LayoutSizing="収める",LayoutAnchor="中央",Angle=25};layoutDoc.Canvas.Children.Add(fitted);
        var oldPlacement=layoutDoc.World(fitted);var paper=new SceneObject {Kind=ObjectKind.Canvas,AutoSize=false,Width=200,Height=300};layoutDoc.UpdateCommonPaper(paper);
        var newPlacement=layoutDoc.World(fitted);
        Check(Math.Abs(oldPlacement.M11-newPlacement.M11)<1e-8 && Math.Abs(oldPlacement.M12-newPlacement.M12)<1e-8 && Math.Abs(oldPlacement.OffsetX-newPlacement.OffsetX)<1e-8 && Math.Abs(oldPlacement.OffsetY-newPlacement.OffsetY)<1e-8,"Common paper resize preserves fitted/anchored visual placement");
        var partDoc=new SceneDocument();var definition=LibraryPart.FromGroup(new SceneObject {Kind=ObjectKind.Group,Children=[new(){Kind=ObjectKind.Text,Text="部品"}]},"共有部品");partDoc.Parts.Add(definition);
        var instance=partDoc.InsertPart(definition,partDoc.Canvas);partDoc.VisibilityPresets.Add(new(){Name="非表示",HiddenIds=[instance.Children[0].Id]});
        var partPage=partDoc.AddPage(true);partDoc.Validate();
        Check(partPage.Canvas.Children[0].Children.Count==1 && partDoc.VisibilityPresets[0].HiddenIds.Contains(partPage.Canvas.Children[0].Children[0].Id),"Page duplication resolves shared parts and remaps child visibility");
        var first=doc.ActivePage;first.Name="問題";
        var answer=new SceneObject {Kind=ObjectKind.Text,Text="答え",X=30,Y=40,Visible=false};
        var shape=new SceneObject {Kind=ObjectKind.Shape,FillColor="#FF0000",Width=90,Height=90,X=20,Y=20};
        first.Canvas.Children.Add(answer);first.Canvas.Children.Add(shape);doc.EnableParentLayouts();
        doc.VisibilityPresets.Add(doc.CaptureVisibility("問題"));
        var second=doc.AddPage(true);second.Name="解答";
        Check(doc.Pages.Count==2 && doc.All().Select(n=>n.Id).Distinct().Count()==doc.All().Count(),"Pages duplicate with unique object IDs");
        Check(doc.VisibilityPresets[0].HiddenIds.Contains(second.Canvas.Children[0].Id),"Page duplication retains visibility preset membership");
        var third=doc.AddPage();third.Name="裏表紙";
        Check(third.Canvas.Children.Count==0 && third.Canvas.Width==300 && third.UseCommonPaper,"Blank pages inherit common paper");
        second.UseCommonPaper=false;second.Canvas.Width=500;
        doc.CommonPaper!.Width=350;doc.Validate();
        Check(first.Canvas.Width==350 && third.Canvas.Width==350 && second.Canvas.Width==500 && shape.Width==90 && shape.X==20,"Common size updates leave individual paper and object geometry unchanged");
        var before=doc.Snapshot();doc.ActivePageId=first.Id;
        Check(doc.MatchesContent(before),"Page navigation does not change document content");
        doc.ApplyVisibility(doc.VisibilityPresets[0]);Check(!answer.Visible && !second.Canvas.Children[0].Visible,"Visibility presets apply across pages");
        var extra=doc.AddPage();Check(doc.VisibilityPresets[0].HiddenIds.All(id=>!extra.Canvas.Children.Any(n=>n.Id==id)),"New page objects default to visible in presets");
        doc.DeletePage(extra.Id);doc.MovePage(third.Id,0);
        Check(doc.PageRange("1,2-3").SequenceEqual(doc.Pages.Select(p=>p.Id)),"Page ranges resolve in booklet order");
        doc.ActivePageId=first.Id;
        var dest=second.Canvas;var matrix=doc.World(shape);doc.ReparentMany([shape],dest);
        Check(doc.World(shape)==matrix && doc.Parent(shape)==dest,"Cross-page reparent preserves placement");
        var copied=doc.DuplicateInto([shape],first.Canvas)[0];Check(copied.X==shape.X && copied.Y==shape.Y,"Cross-page duplicate preserves relative position");
        doc.ActivePageId=second.Id;doc.DeletePage(first.Id);
        Check(!doc.VisibilityPresets[0].HiddenIds.Contains(answer.Id),"Deleting a page prunes its visibility references");
        var filename=Path.Combine(directory,"booklet.gridSketch");doc.Save(filename);var loaded=SceneDocument.Load(filename);
        Check(loaded.Pages.Count==2 && loaded.ActivePageId==second.Id && loaded.CommonPaper!.Width==350,"Multi-page project saves and reloads settings and active page");
        var legacy=new JsonObject { ["Version"]=3,["Canvas"]=JsonSerializer.SerializeToNode(new SceneObject {Kind=ObjectKind.Canvas,Width=123,AutoSize=true},SceneDocument.JsonOptions)};
        var old=SceneDocument.Restore(legacy.ToJsonString());old.Validate();Check(old.Pages.Count==1 && old.Canvas.Width==123 && old.Canvas.AutoSize,"Version 3 imports as one page without changing size mode");
        bool rejected=false;try {old.DeletePage(old.ActivePageId);}catch(InvalidOperationException){rejected=true;}
        Check(rejected,"Last page cannot be deleted");
        var pdf=Path.Combine(directory,"booklet.pdf");PdfExporter.Save(loaded,pdf);
        string raw=Encoding.ASCII.GetString(File.ReadAllBytes(pdf));
        Check(raw.Contains("/Count 2") && Regex.Matches(raw,@"/Type /Page\s").Count==2,"PDF contains ordered independent pages");
        PdfExporter.Save(loaded,Path.Combine(directory,"booklet-range.pdf"),[loaded.Pages[1].Id]);
        Check(Encoding.ASCII.GetString(File.ReadAllBytes(Path.Combine(directory,"booklet-range.pdf"))).Contains("/Count 1"),"PDF page range exports only requested pages");
        var results=BatchExporter.Export([new("booklet",loaded)],directory,"PNG");
        Check(results.Count==2 && results.All(r=>r.Error is null),"PNG exports one numbered file per page");
        loaded.PdfExport.PrintCompany=true;rejected=false;
        try {PdfExporter.Save(loaded,Path.Combine(directory,"invalid-booklet.pdf"));}catch(InvalidOperationException){rejected=true;}
        Check(rejected,"Print submission rejects mixed paper sizes");loaded.PdfExport.PrintCompany=false;

        const BindingFlags flags=BindingFlags.NonPublic|BindingFlags.Instance;
        object? Call(string name,params object[] args)=>typeof(MainWindow).GetMethod(name,flags)!.Invoke(window,args);
        SceneDocument Current()=>(SceneDocument)typeof(MainWindow).GetField("document",flags)!.GetValue(window)!;
        int UndoCount()=>((Stack<string>)typeof(MainWindow).GetField("undo",flags)!.GetValue(window)!).Count;
        Call("AddProjectTab",loaded,null!);var list=(ListBox)window.FindName("PagesList");
        string pageA=loaded.Pages[0].Id,pageB=loaded.Pages[1].Id;
        int count=UndoCount();Call("SwitchPage",pageA);
        Check(list.Items.Count==2 && UndoCount()==count && !(bool)typeof(MainWindow).GetProperty("Dirty",flags)!.GetValue(window)!,"Page UI switches without dirty flag or undo entry");
        Call("Change",(Action)(()=>Current().Canvas.Children.Add(new SceneObject {Kind=ObjectKind.Text,Text="本文",X=10,Y=10})));
        Call("SwitchPage",pageB);Call("Undo");
        Check(Current().ActivePageId==pageA && !Current().Canvas.Children.Any(n=>n.Text=="本文"),"Undo navigates to the edited page");
        Call("Redo");Check(Current().Pages.First(p=>p.Id==pageA).Canvas.Children.Any(n=>n.Text=="本文"),"Redo restores page content");
        Call("SwitchPage",pageA);var text=Current().Canvas.Children.First(n=>n.Text=="本文");
        typeof(MainWindow).GetField("selectedId",flags)!.SetValue(window,text.Id);Call("RefreshAll");
        var surface=(SceneSurface)window.FindName("Surface");var pos=Current().World(text).Transform(new Point());pos.Offset(surface.OriginX,surface.OriginY);
        Call("StartCanvasTextEdit",text,pos);var input=(TextBox)window.FindName("CanvasTextInput");input.Text="追記";count=UndoCount();Call("SwitchPage",pageB);
        Check(UndoCount()==count+1 && Current().Find(text.Id)!.Text.Contains("追記") && surface.TextEdit is null,"Page switch commits canvas text once and ends editing");
        Call("AddPage",false);Check(Current().Pages.Count==3,"Page UI adds blank page");Call("Undo");Check(Current().Pages.Count==2,"Page addition is undoable");Call("Redo");Check(Current().Pages.Count==3,"Page addition is redoable");
        var dispatcherFrame=new System.Windows.Threading.DispatcherFrame();
        window.Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.ApplicationIdle,new Action(()=>dispatcherFrame.Continue=false));
        System.Windows.Threading.Dispatcher.PushFrame(dispatcherFrame);
        var viewport=(ScrollViewer)window.FindName("Viewport");
        var paperPoint=surface.TranslatePoint(new Point(surface.OriginX,surface.OriginY),viewport);
        Check(paperPoint.X<viewport.ActualWidth && paperPoint.Y<viewport.ActualHeight && paperPoint.X+Current().Canvas.CanvasPixelWidth>0 && paperPoint.Y+Current().Canvas.CanvasPixelHeight>0,"New page remains visible after undo/redo and layout");
        window.UpdateLayout();var shot=new RenderTargetBitmap((int)window.ActualWidth,(int)window.ActualHeight,96,96,PixelFormats.Pbgra32);shot.Render(window);
        var png=new PngBitmapEncoder();png.Frames.Add(BitmapFrame.Create(shot));using(var file=File.Create(Path.Combine(directory,"booklet-editor.png"))) png.Save(file);
    }
}
