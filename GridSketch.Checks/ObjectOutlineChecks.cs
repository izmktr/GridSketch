using System.IO;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using GridSketch;

internal static class ObjectOutlineChecks
{
    public static void Run(MainWindow window,string directory)
    {
        void Check(bool ok,string message){if(!ok) throw new Exception(message);Console.WriteLine("PASS: "+message);}
        LayerStyle Style(double width=3)=>new(){Effects=[new(){Color="#FF0000",Width=width}]};
        SceneDocument Scene(params SceneObject[] nodes)
        {var d=new SceneDocument();d.Canvas.AutoSize=false;d.Canvas.Width=240;d.Canvas.Height=180;d.Canvas.Background="#00000000";d.Canvas.Children.AddRange(nodes);return d;}
        Color Pixel(SceneDocument scene,int x,int y)
        {var bitmap=new SceneRenderer(scene).Export();var pixel=new byte[4];bitmap.CopyPixels(new Int32Rect(x,y,1,1),pixel,4,0);return Color.FromArgb(pixel[3],pixel[2],pixel[1],pixel[0]);}
        var shape=new SceneObject {Kind=ObjectKind.Shape,X=30,Y=30,Width=50,Height=40,Thickness=0,FillColor="#800000FF",Style=Style()};var doc=Scene(shape);
        Check(Pixel(doc,28,45).R>240 && Pixel(doc,45,45) is {A:128,R:0},"Shape outline extends outward without tinting translucent interiors");
        shape.FillColor="#00000000";Check(Pixel(doc,28,45).A==0,"Fully transparent fill without a stroke has no outline");shape.FillColor="#800000FF";
        shape.Style.Effects.Add(new(){Color="#00FF00",Width=6});Check(Pixel(doc,25,45).G>240 && Pixel(doc,28,45).R>240,"Non-text objects support stacked outlines");
        var group=new SceneObject {Kind=ObjectKind.Group,OrganizeOnly=true,Style=Style(4),Children=[
            new(){Kind=ObjectKind.Shape,X=30,Y=30,Width=40,Height=40,Thickness=0,FillColor="#800000FF"},
            new(){Kind=ObjectKind.Shape,X=50,Y=50,Width=40,Height=40,Thickness=0,FillColor="#800000FF"}]};
        doc=Scene(group);Check(Pixel(doc,51,60).R==0 && Pixel(doc,85,48).R>240 && Pixel(doc,150,100).A==0,"Group outlines use the union without internal seams or frame rectangles");
        var pixels=new byte[24*24*4];for(int y=4;y<20;y++) for(int x=4;x<20;x++) if(x<8 || x>=16 || y<8 || y>=16){int i=(y*24+x)*4;pixels[i+1]=255;pixels[i+3]=128;}
        var source=BitmapSource.Create(24,24,96,96,PixelFormats.Bgra32,null,pixels,96);var encoder=new PngBitmapEncoder();encoder.Frames.Add(BitmapFrame.Create(source));using var memory=new MemoryStream();encoder.Save(memory);
        var image=new SceneObject {Kind=ObjectKind.Image,X=50,Y=50,Width=24,Height=24,ImageData=memory.ToArray(),Style=Style(2)};doc=Scene(image);
        Check(Pixel(doc,53,60).R>240 && Pixel(doc,50,50).A==0 && Pixel(doc,61,61).A==0 && Pixel(doc,59,61).R>240,"Image outlines follow alpha islands and holes, not transparent padding");
        Check(Pixel(doc,55,55) is {A:128,R:0},"Image outline does not alter translucent source pixels");
        doc.Canvas.AutoSize=true;var styled=new SceneRenderer(doc).OutputBounds;image.Style.Effects.Clear();var plain=new SceneRenderer(doc).OutputBounds;
        // Move the ink to the image edge to verify overhang affects auto bounds.
        var opaque=BitmapSource.Create(2,2,96,96,PixelFormats.Bgra32,null,Enumerable.Repeat(new byte[]{0,0,255,255},4).SelectMany(p=>p).ToArray(),8);
        encoder=new PngBitmapEncoder();encoder.Frames.Add(BitmapFrame.Create(opaque));using var opaqueStream=new MemoryStream();encoder.Save(opaqueStream);image.ImageData=opaqueStream.ToArray();
        plain=new SceneRenderer(doc).OutputBounds;image.Style=Style(5);styled=new SceneRenderer(doc).OutputBounds;
        Check(styled.Width>=plain.Width+9 && styled.Height>=plain.Height+9,"Image effect overhang expands auto canvas bounds");
        var grid=SceneDocument.CreateGrid("空のグリッド",2,2,40);grid.X=30;grid.Y=30;
        var border=new SceneObject {Kind=ObjectKind.Border,Pattern="すべて",Color="#0000FF",Thickness=4,Style=Style(3)};grid.Children.Add(border);doc=Scene(grid);
        Check(Pixel(doc,26,50).R>240 && Pixel(doc,30,50).B>240 && Pixel(doc,50,50).A==0,"Borders outline the stroked lines without filling cells");
        border.Visible=false;grid.Children.Add(new(){Kind=ObjectKind.Fill,Color="#0000FF",FilledCells=[new(0,0)],Style=Style(3)});
        Check(Pixel(doc,28,45).R>240 && Pixel(doc,45,45).B>240,"Cell fills support independent outer outlines");
        var line=new SceneObject {Kind=ObjectKind.Line,X=30,Y=110,EndX=100,EndY=0,Color="#0000FF",Thickness=4,EndArrow="三角",ArrowSize=15,Style=Style(3)};doc=Scene(line);
        Check(Pixel(doc,65,106).R>240 && Pixel(doc,65,110).B>240,"Line shaft and arrow geometry receive outlines");
        var selector=new SceneObject {Kind=ObjectKind.CellSelection,UseObjectLayout=true};grid.Children.Clear();grid.Children.Add(selector);
        var template=new SceneObject {Kind=ObjectKind.Shape,Width=40,Height=40,Thickness=0,FillColor="#0000FF",Style=Style(3)};selector.Children.Add(template);SceneDocument.AssignNewState(selector,template);
        selector.StateCells.Add(new(){Column=0,Row=0,StateId=selector.States[0].Id});doc=Scene(grid);
        Check(Pixel(doc,28,40).A==0,"Template outlines preserve selector cell clipping");
        doc=Scene(shape,group,image,line);shape.X=120;shape.Y=30;image.X=180;image.Y=100;image.Angle=25;
        PdfExporter.Save(doc,Path.Combine(directory,"object-outlines.pdf"));
        var bitmap=new SceneRenderer(doc).Export();encoder=new PngBitmapEncoder();encoder.Frames.Add(BitmapFrame.Create(bitmap));using(var file=File.Create(Path.Combine(directory,"object-outlines.png"))) encoder.Save(file);
        var saved=Path.Combine(directory,"object-outlines.gridsketch");doc.Save(saved);Check(SceneDocument.Load(saved).Find(image.Id)!.Style.Effects.Count==1,"Non-text styles persist with embedded images");
        const BindingFlags flags=BindingFlags.Instance|BindingFlags.NonPublic;
        object? Call(string name,params object[] args)=>typeof(MainWindow).GetMethod(name,flags)!.Invoke(window,args);
        SceneDocument Current()=>(SceneDocument)typeof(MainWindow).GetField("document",flags)!.GetValue(window)!;
        Call("AddProjectTab",doc,null!);
        foreach(var node in new[]{shape,group,image,line})
        {
            typeof(MainWindow).GetField("selectedId",flags)!.SetValue(window,node.Id);Call("RefreshAll");
            var menu=(MenuItem)Call("StyleAddMenu")!;Check(menu.IsEnabled,node.Kind+" style menu is enabled");int count=Current().Find(node.Id)!.Style.Effects.Count;
            ((MenuItem)menu.Items[0]).RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));Check(Current().Find(node.Id)!.Style.Effects.Count==count+1,"Menu adds non-text outline");
            Call("Undo");Check(Current().Find(node.Id)!.Style.Effects.Count==count,"Undo restores non-text styles");
        }
        typeof(MainWindow).GetField("selectedId",flags)!.SetValue(window,Current().Canvas.Id);Call("RefreshAll");Check(!((MenuItem)Call("StyleAddMenu")!).IsEnabled,"Canvas remains outside object effects");
    }
}
