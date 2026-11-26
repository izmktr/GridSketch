using System.IO;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using GridSketch;

internal static class ExtraLayerStyleChecks
{
    public static void Run(MainWindow window,string directory)
    {
        void Check(bool ok,string message){if(!ok) throw new Exception(message);Console.WriteLine("PASS: "+message);}
        var doc=new SceneDocument();doc.Canvas.AutoSize=false;doc.Canvas.Width=240;doc.Canvas.Height=180;doc.Canvas.Background="#00000000";
        var shape=new SceneObject {Kind=ObjectKind.Shape,X=40,Y=40,Width=40,Height=40,Thickness=0,FillColor="#800000FF"};
        doc.Canvas.Children.Add(shape);
        Color Pixel(int x,int y)
        {
            var bitmap=new SceneRenderer(doc).Export();var pixel=new byte[4];bitmap.CopyPixels(new Int32Rect(x,y,1,1),pixel,4,0);
            return Color.FromArgb(pixel[3],pixel[2],pixel[1],pixel[0]);
        }
        shape.Style.Effects.Add(new(){Kind="カラーオーバーレイ",Color="#FF0000"});
        Check(Pixel(55,55) is {A:128,R:128,B:0} && Pixel(35,55).A==0,"Overlay replaces color while preserving source alpha and empty space");
        shape.Style.Effects[0].Color="#8000FF00";
        var mixed=Pixel(55,55);Check(mixed.A==128 && mixed.G is >=63 and <=65 && mixed.B is >=63 and <=65,"Overlay color opacity blends source color without increasing alpha");
        shape.Style.Effects.Clear();shape.FillColor="#0000FF";
        var shadow=new LayerEffect {Kind="ドロップシャドウ",Color="#FF0000",Blur=0,OffsetX=20,OffsetY=10};shape.Style.Effects.Add(shadow);
        Check(Pixel(90,60) is {A:255,R:255} && Pixel(55,55).B==255 && Pixel(35,55).A==0,"Hard shadow honors offsets and remains behind artwork");
        shadow.Blur=12;Check(Pixel(102,65).A is >0 and <255,"Shadow blur creates a fading edge outside the source");
        shadow.OffsetX=-20;Check(Pixel(22,55).A>0,"Shadow supports negative offsets");
        shadow.Enabled=false;Check(Pixel(22,55).A==0,"Disabled shadow has no output");shadow.Enabled=true;
        shape.Style.Effects.Clear();shape.Style.Effects.Add(new(){Kind="光彩（外側）",Color="#00FF00",Blur=12});
        Check(Pixel(37,60).G>0 && Pixel(60,60) is {B:255,G:0},"Outer glow extends outside without recoloring opaque interiors");
        doc.Canvas.AutoSize=true;var expanded=new SceneRenderer(doc).OutputBounds;shape.Style.Effects.Clear();var plain=new SceneRenderer(doc).OutputBounds;
        Check(expanded.Width>plain.Width && expanded.Height>plain.Height,"Soft effects extend auto canvas bounds");doc.Canvas.AutoSize=false;
        shape.Style.Effects.AddRange([shadow,new(){Kind="光彩（外側）",Color="#00FF00",Blur=8},new(){Kind="カラーオーバーレイ",Color="#FFFF00"},new(){Width=2,Color="#FFFFFF"}]);
        var group=new SceneObject {Kind=ObjectKind.Group,OrganizeOnly=true,Children=[shape],Style=new(){Effects=[new(){Kind="カラーオーバーレイ",Color="#8000FFFF"}]}};
        doc.Canvas.Children.Clear();doc.Canvas.Children.Add(group);
        var text=new SceneObject {Kind=ObjectKind.Text,Text="影 Glow",X=100,Y=50,FontSize=24,Color="#0000FF",Style=new(){Effects=[new(){Kind="ドロップシャドウ",Blur=5},new(){Kind="カラーオーバーレイ",Color="#FF0000"}]}};
        doc.Canvas.Children.Add(text);
        var file=Path.Combine(directory,"extra-layer-styles.gridsketch");doc.Save(file);
        var loaded=SceneDocument.Load(file).Find(shape.Id)!.Style.Effects;
        Check(loaded.Count==4 && loaded[0].OffsetX==-20 && loaded[0].Blur==12 && loaded[1].Kind=="光彩（外側）","New effect kinds and settings survive save/load");
        bool invalid=false;loaded[0].Blur=double.NaN;try{new LayerStyle{Effects=loaded}.Validate();}catch(InvalidDataException){invalid=true;}
        Check(invalid,"Non-finite soft effect settings are rejected");
        PdfExporter.Save(doc,Path.Combine(directory,"extra-layer-styles.pdf"));
        var encoder=new PngBitmapEncoder();encoder.Frames.Add(BitmapFrame.Create(new SceneRenderer(doc).Export()));
        using(var output=File.Create(Path.Combine(directory,"extra-layer-styles.png"))) encoder.Save(output);
        const BindingFlags flags=BindingFlags.Instance|BindingFlags.NonPublic;
        object? Call(string name,params object[] args)=>typeof(MainWindow).GetMethod(name,flags)!.Invoke(window,args);
        SceneDocument Current()=>(SceneDocument)typeof(MainWindow).GetField("document",flags)!.GetValue(window)!;
        Call("AddProjectTab",doc,null!);typeof(MainWindow).GetField("selectedId",flags)!.SetValue(window,shape.Id);Call("RefreshAll");
        foreach(var kind in LayerEffect.Kinds.Skip(1))
        {
            int count=Current().Find(shape.Id)!.Style.Effects.Count;
            var menu=(MenuItem)Call("StyleAddMenu")!;menu.Items.OfType<MenuItem>().Single(m=>Equals(m.Header,kind)).RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
            Check(Current().Find(shape.Id)!.Style.Effects.Last().Kind==kind,"Menu adds "+kind);
            Call("Undo");Check(Current().Find(shape.Id)!.Style.Effects.Count==count,"Undo removes "+kind);
        }
        var properties=(StackPanel)window.FindName("Properties");string id=Current().Find(shape.Id)!.Style.Effects[0].Id;
        PropertyChecks.Find<TextBox>(properties,"効果 "+id+" のぼかし").Text="16";Call("CommitPropertyEdit");
        Check(Current().Find(shape.Id)!.Style.Effects[0].Blur==16,"Blur property commits immediately");
        var input=PropertyChecks.Find<TextBox>(properties,"効果 "+id+" のぼかし");input.Text="999";Call("CommitPropertyEdit");
        Check(Current().Find(shape.Id)!.Style.Effects[0].Blur==16 && input.Text=="16","Invalid blur restores value and binding");
    }
}
