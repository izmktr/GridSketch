using System.IO;
using System.Reflection;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using GridSketch;

internal static class LayerStyleChecks
{
    public static void Run(MainWindow window,string directory)
    {
        void Check(bool ok,string label) {if(!ok) throw new Exception(label);Console.WriteLine("PASS: "+label);}
        var legacy=JsonSerializer.Deserialize<LayerStyle>("{\"OutlineEnabled\":true,\"OutlineColor\":\"#FF0000\",\"OutlineWidth\":7}")!;
        Check(legacy.Effects is [{Enabled:true,Color:"#FF0000",Width:7}],"Legacy outline migrates to one enabled effect");
        var disabled=JsonSerializer.Deserialize<LayerStyle>("{\"OutlineEnabled\":false,\"OutlineColor\":\"#123456\",\"OutlineWidth\":4}")!;
        Check(disabled.Effects is [{Enabled:false,Width:4}] && JsonSerializer.Deserialize<LayerStyle>("{\"OutlineEnabled\":false,\"OutlineColor\":\"#FFFFFF\",\"OutlineWidth\":2}")!.Effects.Count==0,"Disabled custom styles survive without creating unused default effects");
        var parts=new SceneDocument();var definition=LibraryPart.FromGroup(new SceneObject {Kind=ObjectKind.Group,Children=[new(){Kind=ObjectKind.Text,Text="部品"}]},"文字部品");parts.Parts.Add(definition);
        var instance=parts.InsertPart(definition,parts.Canvas);var child=instance.Children[0].Children[0];
        parts.SetPartOverride(instance,child.PartSourcePath!,"Style.OutlineEnabled",JsonSerializer.SerializeToElement(true));
        var stable=parts.Snapshot();parts.ResolveParts();Check(parts.Snapshot()==stable,"Legacy part overrides retain stable effect IDs across resolution");
        var previous=SceneDocument.Restore(stable);child=instance.Children[0].Children[0];child.Style.Effects.Add(new(){Color="#123456",Width=8});parts.CapturePartOverrides(previous);parts.ResolveParts();
        Check(instance.Children[0].Children[0].Style.Effects.Count==2 && instance.Part!.Overrides[child.PartSourcePath!].ContainsKey("Style.Effects"),"Part instances persist added effects as list overrides");
        var doc=new SceneDocument();doc.Canvas.AutoSize=false;doc.Canvas.Width=350;doc.Canvas.Height=140;doc.Canvas.Background="#00000000";
        var text=new SceneObject {Kind=ObjectKind.Text,Text="■",FontSize=60,X=40,Y=30,Color="#800000FF",Style=legacy};doc.Canvas.Children.Add(text);
        text.Style.Effects.Add(new(){Color="#00FF00",Width=12});doc.Validate();
        var restored=SceneDocument.Restore(doc.Snapshot());
        Check(restored.Canvas.Children[0].Style.Effects.Select(e=>e.Id).SequenceEqual(text.Style.Effects.Select(e=>e.Id)),"Effect IDs and list order survive round-trip");
        byte[] Pixels(){var b=new SceneRenderer(doc).Export();var bytes=new byte[b.PixelWidth*b.PixelHeight*4];b.CopyPixels(bytes,b.PixelWidth*4,0);return bytes;}
        var image=Pixels();Check(Enumerable.Range(0,image.Length/4).Any(i=>image[i*4+2]>230 && image[i*4+1]<10) && Enumerable.Range(0,image.Length/4).Any(i=>image[i*4+1]>230 && image[i*4+2]<10),"Double outlines render both inner and outer colors");
        text.Style.Effects.Reverse();Check(!image.SequenceEqual(Pixels()),"Effect order changes front-to-back composition");
        text.Style.Effects[0].Enabled=false;Check(!Pixels().SequenceEqual(image),"Effect visibility changes output independently");text.Style.Effects.Reverse();text.Style.Effects.ForEach(e=>e.Enabled=true);
        PdfExporter.Save(doc,Path.Combine(directory,"layer-effects.pdf"));
        bool rejected=false;text.Style.Effects.Add(new(){Id=text.Style.Effects[0].Id});try{doc.Validate();}catch(InvalidDataException){rejected=true;}text.Style.Effects.RemoveAt(2);Check(rejected,"Duplicate effect IDs are rejected");
        const BindingFlags flags=BindingFlags.Instance|BindingFlags.NonPublic;
        object? Call(string name,params object[] args)=>typeof(MainWindow).GetMethod(name,flags)!.Invoke(window,args);
        SceneDocument Current()=>(SceneDocument)typeof(MainWindow).GetField("document",flags)!.GetValue(window)!;
        SceneObject Node()=>Current().Find(text.Id)!;
        int UndoCount()=>((Stack<string>)typeof(MainWindow).GetField("undo",flags)!.GetValue(window)!).Count;
        Call("AddProjectTab",doc,null!);typeof(MainWindow).GetField("selectedId",flags)!.SetValue(window,text.Id);Call("RefreshAll");
        var properties=(StackPanel)window.FindName("Properties");
        var topMenu=(MenuItem)window.FindName("LayerStylesMenu");Check(topMenu.HasItems,"Layer menu opens as a submenu from its initial state");
        topMenu.IsSubmenuOpen=true;window.UpdateLayout();Check(topMenu.Items.OfType<MenuItem>().Any(m=>Equals(m.Header,"スタイルを追加")),"Layer menu populates the add command when opened");topMenu.IsSubmenuOpen=false;
        var menu=(MenuItem)Call("StyleAddMenu")!;Check(menu.IsEnabled,"Text selection can add a style from the menu");
        int before=UndoCount();((MenuItem)menu.Items[0]).RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
        Check(Node().Style.Effects.Count==3 && UndoCount()==before+1,"Menu adds an effect as one undo operation");
        string id=Node().Style.Effects[^1].Id;PropertyChecks.Find<TextBox>(properties,"効果 "+id+" の太さ").Text="6";Call("CommitPropertyEdit");
        Check(Node().Style.Effects[^1].Width==6,"Effect numeric property applies immediately");
        var invalid=PropertyChecks.Find<TextBox>(properties,"効果 "+id+" の太さ");invalid.Text="99";Call("CommitPropertyEdit");
        Check(Node().Style.Effects[^1].Width==6 && invalid.Text=="6","Invalid effect width rolls back without losing editor bindings");
        var firstId=Node().Style.Effects[0].Id;before=UndoCount();
        PropertyChecks.Find<TextBox>(properties,"効果 "+firstId+" の太さ").Text="8";Call("CommitPropertyEdit");
        PropertyChecks.Find<TextBox>(properties,"効果 "+id+" の太さ").Text="9";Call("CommitPropertyEdit");Check(UndoCount()==before+2,"Different effects never merge numeric undo history");
        PropertyChecks.Find<Button>(properties,"効果を上へ "+id).RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));Check(Node().Style.Effects[1].Id==id,"Effect up button reorders the list");
        PropertyChecks.Find<Button>(properties,"効果を非表示 "+id).RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));Check(!Node().Style.Effects[1].Enabled,"Eye button commits immediately");
        PropertyChecks.Find<Button>(properties,"効果を削除 "+id).RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));Check(Node().Style.Effects.Count==2,"Trash button removes only its own effect");Call("Undo");Check(Node().Style.Effects.Count==3,"Deleted effect is restored by undo");
        Node().Locked=true;Call("RefreshAll");Check(!((MenuItem)Call("StyleAddMenu")!).IsEnabled,"Locked objects cannot add styles");Node().Locked=false;Call("RefreshAll");
        var tree=(TreeView)window.FindName("Layers");var header=(StackPanel)((TreeViewItem)((TreeViewItem)tree.Items[0]).Items[0]).Header;
        header.Children.OfType<Button>().Single().RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));Check(PropertyChecks.Section(properties,"レイヤースタイル").Visibility==Visibility.Visible,"Layer fx button opens the effect list");
        Call("CenterClick",window,new RoutedEventArgs());window.UpdateLayout();
        var shot=new RenderTargetBitmap((int)window.ActualWidth,(int)window.ActualHeight,96,96,PixelFormats.Pbgra32);shot.Render(window);
        var png=new PngBitmapEncoder();png.Frames.Add(BitmapFrame.Create(shot));using(var file=File.Create(Path.Combine(directory,"layer-effects-editor.png"))) png.Save(file);
    }
}
