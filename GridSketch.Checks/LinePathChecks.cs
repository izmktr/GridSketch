using System.IO;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using GridSketch;

internal static class LinePathChecks
{
    public static void Run(MainWindow window, string directory)
    {
        void Check(bool ok,string message) { if(!ok) throw new Exception(message); }
        bool Near(Point a,Point b) => (a-b).Length<1e-6;
        var legacy=new SceneObject { Kind=ObjectKind.Line, PathKind="曲線", EndX=160,EndY=20,ControlX=60,ControlY=-100 };
        var original=LinePath.Segments(legacy).Single();
        for(int i=0;i<=20;i++)
        {
            double t=i/20d; var expected=(Point)((Vector)new Point(legacy.ControlX,legacy.ControlY)*(2*t*(1-t))+(Vector)new Point(legacy.EndX,legacy.EndY)*(t*t));
            Check(Near(original.At(t),expected),"Quadratic compatibility changed shape");
        }
        var stretched=new Matrix(3,.4,.7,.25,100,-30); var target=stretched.Transform(original.At(.37));
        var nearest=LinePath.Nearest(legacy,target,stretched);
        Check(nearest.Distance<.001 && Math.Abs(nearest.T-.37)<.0001,"Insertion must use screen-space distance under transformed parents");
        LinePath.Ensure(legacy); LinePath.Insert(legacy,0,.4);
        var split=LinePath.Segments(legacy);
        for(int i=0;i<=20;i++) { double t=i/20d; Check(Near(original.At(t),t<=.4?split[0].At(t/.4):split[1].At((t-.4)/.6)),"Bezier split must preserve shape"); }
        var doc=new SceneDocument(); var grid=SceneDocument.CreateGrid("空のグリッド",12,12,40); doc.Canvas.Children.Add(grid);
        var line=new SceneObject { Kind=ObjectKind.Line,PointLine=true,EndX=200,EndY=100,PathKind="折れ線",LineVertices=[new(),new(){X=40,Y=-60},new(){X=100,Y=80},new(){X=160,Y=-20},new()] };
        grid.Children.Add(line); SceneDocument.InitializeGridCoordinates(line); doc.AdoptGridCoordinates(line);
        foreach(var kind in LinePath.Kinds)
        {
            LinePath.SetKind(line,kind); doc.Validate(); var segments=LinePath.Segments(line);
            Check(Near(segments[0].Start,new()) && Near(segments[^1].End,new(line.EndX,line.EndY)),kind+" must interpolate endpoints");
            Check(segments.SelectMany(s=>new[]{s.Start,s.C1,s.C2,s.End}).All(p=>double.IsFinite(p.X)&&double.IsFinite(p.Y)),kind+" generated invalid points");
            var bitmap=new SceneRenderer(doc).Export(); Check(bitmap.PixelWidth>0,kind+" PNG rendering failed");
            PdfExporter.Save(doc,Path.Combine(directory,"line-"+Array.IndexOf(LinePath.Kinds,kind)+".pdf"));
        }
        for(int count=2;count<=7;count++)
        {
            line.LineVertices=Enumerable.Range(0,count).Select(i=>new LineVertex { X=i*20,Y=i%2*50 }).ToList(); line.PathKind="B-スプライン";
            var s=LinePath.Segments(line); Check(Near(s[0].Start,new())&&Near(s[^1].End,new(line.EndX,line.EndY)),"Clamped spline must work with few points");
            for(int i=1;i<s.Count;i++)
            {
                Check(Near(s[i-1].End,s[i].Start),"Spline spans must join");
                Check(((s[i-1].End-s[i-1].C2)-(s[i].C1-s[i].Start)).Length<1e-6,"Spline span tangents must be continuous");
            }
            var before=s.SelectMany(x=>Enumerable.Range(0,11).Select(i=>x.At(i/10d))).ToArray();
            LinePath.SetKind(line,"ベジェ曲線"); var after=LinePath.Segments(line).SelectMany(x=>Enumerable.Range(0,11).Select(i=>x.At(i/10d))).ToArray();
            Check(before.Zip(after).All(x=>Near(x.First,x.Second)),"Spline to Bezier conversion must preserve shape");
        }
        LinePath.SetKind(line,"なめらかな曲線");
        var smooth=LinePath.Segments(line); var vertices=LinePath.Vertices(line);
        Check(smooth.Select(s=>s.Start).Append(smooth[^1].End).Zip(vertices).All(x=>Near(x.First,x.Second.Point)),"Smooth curve must pass through every anchor");
        var middle=LinePath.Anchor(1,vertices.Count); var p1=doc.LinePoint(line,middle); var endpoint=doc.LinePoint(line,LineHandle.End);
        doc.SetLinePoint(line,LineHandle.Start,new(2,2));
        Check(Near(doc.LinePoint(line,middle),p1)&&Near(doc.LinePoint(line,LineHandle.End),endpoint),"Moving start must preserve intermediate points");
        doc.ResizeGrid(grid,12,12,60,5,5,30);
        Check(Near(doc.LinePoint(line,middle),p1),"Grid resize must preserve middle cell coordinates");
        new LineHandleDrag(doc,line,middle).Move(new(30,15),1);
        Check(Near(doc.LinePoint(line,middle),new Point(Math.Round((p1.X+.5)*2,MidpointRounding.AwayFromZero)/2, Math.Round((p1.Y+.5)*2,MidpointRounding.AwayFromZero)/2)),"Middle drag must snap in rectangular cells");
        LinePath.SetKind(line,"ベジェ曲線");
        var tangent=LinePath.Tangent(1,true); var tangentBefore=doc.LinePoint(line,tangent);
        var anchorBefore=doc.LinePoint(line,middle);
        doc.EditGridStructure(grid,false,0,1,false);
        Check(Near(doc.LinePoint(line,middle),anchorBefore+new Vector(1,0)) && Near(doc.LinePoint(line,tangent),tangentBefore+new Vector(1,0)),"Column insertion must map middle points and tangent handles");
        doc.EditGridStructure(grid,false,0,1,true);
        Check(Near(doc.LinePoint(line,tangent),tangentBefore),"Column deletion must restore tangent coordinates");
        var path=Path.Combine(directory,"multi-line.gridsketch"); doc.Save(path); Check(SceneDocument.Load(path).Snapshot()==doc.Snapshot(),"All vertices/handles must round-trip");
        var clone=doc.DuplicateInto([line],grid).Single(); clone.LineVertices![1].X+=10;
        Check(clone.LineVertices[1].X!=line.LineVertices![1].X,"Duplicate vertices must be independent"); grid.Children.Remove(clone);
        const BindingFlags flags=BindingFlags.Instance|BindingFlags.NonPublic;
        void Set(string key,object value)=>typeof(MainWindow).GetField(key,flags)!.SetValue(window,value);
        object? Call(string key,params object[] args)=>typeof(MainWindow).GetMethod(key,flags)!.Invoke(window,args);
        Set("document",doc);Set("selectedId",line.Id); Call("ModeChanged",window.FindName("MoveModeButton"),new RoutedEventArgs()); Call("RefreshAll");
        var surface=(SceneSurface)window.FindName("Surface");
        var hit=LinePath.Segments(line)[0].At(.5); var world=doc.World(line).Transform(hit); var beforeInsert=doc.Snapshot(); int countBefore=line.LineVertices!.Count;
        Check((bool)Call("InsertLinePoint",new Point(world.X+surface.OriginX,world.Y+surface.OriginY))!,"Double-click insertion must hit the selected curve");
        Check(line.LineVertices.Count==countBefore+1,"Insertion must add one vertex"); Call("Undo");
        var restored=(SceneDocument)typeof(MainWindow).GetField("document",flags)!.GetValue(window)!;
        Check(restored.Snapshot()==beforeInsert,"Point insertion must undo atomically");
        line=restored.Find(line.Id)!;
        IEnumerable<DependencyObject> Walk(DependencyObject root)
        {
            yield return root;
            foreach(var child in LogicalTreeHelper.GetChildren(root).OfType<DependencyObject>()) foreach(var descendant in Walk(child)) yield return descendant;
        }
        var delete=Walk((DependencyObject)window.FindName("Properties")).OfType<Button>().Single(b=>Equals(b.Content,"点 1 を削除"));
        delete.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Check(line.LineVertices!.Count==countBefore-1,"Property deletion must remove one intermediate point");
        Call("Undo"); restored=(SceneDocument)typeof(MainWindow).GetField("document",flags)!.GetValue(window)!;
        Check(restored.Snapshot()==beforeInsert,"Point deletion must undo atomically");
        line=restored.Find(line.Id)!; line.Locked=true;
        Check(!(bool)Call("InsertLinePoint",new Point(world.X+surface.OriginX,world.Y+surface.OriginY))!,"Locked lines cannot add points");
        line.Locked=false;
        Call("RefreshAll"); ((Slider)window.FindName("Zoom")).Value=1; Call("CenterClick",window,new RoutedEventArgs()); window.UpdateLayout();
        var preview=new RenderTargetBitmap((int)window.ActualWidth,(int)window.ActualHeight,96,96,PixelFormats.Pbgra32);preview.Render(window);
        var png=new PngBitmapEncoder();png.Frames.Add(BitmapFrame.Create(preview));using(var file=File.Create(Path.Combine(directory,"multi-line-ui.png"))) png.Save(file);
        var gallery=new DrawingVisual();
        using(var dc=gallery.RenderOpen())
        {
            dc.DrawRectangle(Brushes.White,null,new Rect(0,0,720,800));
            for(int i=0;i<LinePath.Kinds.Length;i++)
            {
                var sample=new SceneObject { Kind=ObjectKind.Line,PathKind="折れ線",EndX=460,EndY=0,LineVertices=[new(),new(){X=120,Y=-60},new(){X=280,Y=40},new(){X=360,Y=-45},new()] };
                LinePath.SetKind(sample,LinePath.Kinds[i]);
                dc.DrawText(new FormattedText(LinePath.Kinds[i],System.Globalization.CultureInfo.CurrentCulture,FlowDirection.LeftToRight,new Typeface("Yu Gothic UI"),18,Brushes.Black,1),new Point(20,10+i*160));
                dc.PushTransform(new TranslateTransform(120,95+i*160));
                dc.DrawGeometry(null,new Pen(Brushes.RoyalBlue,3),LinePath.Geometry(sample));
                foreach(var point in LinePath.Vertices(sample)) dc.DrawEllipse(Brushes.White,new Pen(Brushes.DarkOrange,2),point.Point,4,4);
                dc.Pop();
            }
        }
        var galleryBitmap=new RenderTargetBitmap(720,800,96,96,PixelFormats.Pbgra32);galleryBitmap.Render(gallery);
        var galleryPng=new PngBitmapEncoder();galleryPng.Frames.Add(BitmapFrame.Create(galleryBitmap));using(var file=File.Create(Path.Combine(directory,"line-path-gallery.png"))) galleryPng.Save(file);
        Console.WriteLine("PASS: Five line paths, legacy quadratic, exact cubic splitting, spline conversion, point coordinates, snapping, persistence, copy isolation, insertion undo, locks and PNG/PDF");
    }
}
