using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace GridSketch;

// Extract the visible shape in drawing-local coordinates. Container effects use
// the union, not a separate stroke around each child or its bounding rectangle.
internal static class DrawingOutline
{
    private static readonly ConditionalWeakTable<BitmapSource,Geometry> imageMasks=new();
    private static bool Visible(Brush? brush)=>brush is not null && brush.Opacity>0 && (brush is not SolidColorBrush solid || solid.Color.A>0);
    private static Geometry Combine(Geometry a,Geometry b,GeometryCombineMode mode)
        => Geometry.Combine(a,b,mode,null,0.02,ToleranceType.Absolute);
    private static Geometry Union(IEnumerable<Geometry> source)
    {
        var items=source.Where(g=>!g.Bounds.IsEmpty).ToList();
        if(items.Count==0) return Geometry.Empty;
        while(items.Count>1)
        {
            var next=new List<Geometry>();
            for(int i=0;i<items.Count;i+=2) next.Add(i+1<items.Count?Combine(items[i],items[i+1],GeometryCombineMode.Union):items[i]);
            items=next;
        }
        return items[0];
    }
    private static Geometry Transform(Geometry geometry,Transform transform)
    {
        var group=new GeometryGroup {FillRule=FillRule.Nonzero,Transform=transform};group.Children.Add(geometry);return group;
    }
    internal static Geometry Silhouette(Drawing drawing)
    {
        switch(drawing)
        {
            case GeometryDrawing geometry:
                var shapes=new List<Geometry>();
                if(Visible(geometry.Brush)) shapes.Add(geometry.Geometry);
                if(geometry.Pen is {Thickness:>0} pen && Visible(pen.Brush)) shapes.Add(geometry.Geometry.GetWidenedPathGeometry(pen,0.02,ToleranceType.Absolute));
                return Union(shapes);
            case ImageDrawing image when image.ImageSource is BitmapSource bitmap:
                var mask=imageMasks.GetValue(bitmap,ImageMask);
                return Transform(mask,new MatrixTransform(image.Rect.Width/bitmap.PixelWidth,0,0,image.Rect.Height/bitmap.PixelHeight,image.Rect.X,image.Rect.Y));
            case DrawingGroup group:
                if(group.Opacity<=0) return Geometry.Empty;
                var result=Union(group.Children.Select(Silhouette));
                if(group.ClipGeometry is {} clip) result=Combine(result,clip,GeometryCombineMode.Intersect);
                return group.Transform is {} transform?Transform(result,transform):result;
            default:return Geometry.Empty;
        }
    }
    private static Geometry ImageMask(BitmapSource bitmap)
    {
        // Use source alpha, including holes and disconnected islands. Merge equal
        // horizontal runs vertically so opaque photographs need just one rectangle.
        BitmapSource source=bitmap.Format==PixelFormats.Bgra32 || bitmap.Format==PixelFormats.Pbgra32
            ?bitmap:new FormatConvertedBitmap(bitmap,PixelFormats.Bgra32,null,0);
        int width=source.PixelWidth,height=source.PixelHeight;
        var row=new byte[checked(width*4)];var active=new Dictionary<(int Start,int End),Rect>();
        var geometry=new StreamGeometry {FillRule=FillRule.Nonzero};
        using(var context=geometry.Open())
        {
            void Rectangle(Rect rect)
            {
                context.BeginFigure(rect.TopLeft,true,true);context.LineTo(rect.TopRight,true,false);
                context.LineTo(rect.BottomRight,true,false);context.LineTo(rect.BottomLeft,true,false);
            }
            for(int y=0;y<height;y++)
            {
                source.CopyPixels(new Int32Rect(0,y,width,1),row,row.Length,0);
                var next=new Dictionary<(int,int),Rect>();
                for(int x=0;x<width;)
                {
                    if(row[x*4+3]==0) {x++;continue;}
                    int start=x;while(x<width && row[x*4+3]!=0) x++;
                    var key=(start,x);
                    if(active.Remove(key,out var rect)) {rect.Height++;next[key]=rect;}
                    else next[key]=new Rect(start,y,x-start,1);
                }
                foreach(var rect in active.Values) Rectangle(rect);active=next;
            }
            foreach(var rect in active.Values) Rectangle(rect);
        }
        // Simplify shared pixel edges before widening; otherwise they create seams.
        var result=Combine(geometry,Geometry.Empty,GeometryCombineMode.Union);result.Freeze();return result;
    }
    internal static DrawingGroup Apply(DrawingGroup drawing,LayerStyle style)
    {
        var effects=style.Effects.Where(e=>e.Enabled && e.Kind=="縁取り" && e.Width>0).Reverse().ToList();
        if(!style.Effects.Any(e=>e.Enabled)) return drawing;
        var silhouette=effects.Count>0?Silhouette(drawing):Geometry.Empty;
        if(drawing.Bounds.IsEmpty) return drawing;
        var result=new DrawingGroup();using(var dc=result.Open())
        {
            foreach(var effect in style.Effects.AsEnumerable().Reverse().Where(e=>e.Enabled && e.Kind is "ドロップシャドウ" or "光彩（外側）"))
                dc.DrawDrawing(DrawingEffects.SoftEffect(drawing,effect));
            foreach(var effect in effects)
            {
                var expanded=silhouette.GetWidenedPathGeometry(new Pen(Brushes.Black,effect.Width*2){LineJoin=PenLineJoin.Round},0.02,ToleranceType.Absolute);
                var outline=Combine(expanded,silhouette,GeometryCombineMode.Exclude);
                dc.DrawGeometry(SceneRenderer.Brush(effect.Color),null,outline);
            }
            Drawing colored=drawing;
            foreach(var effect in style.Effects.AsEnumerable().Reverse().Where(e=>e.Enabled && e.Kind=="カラーオーバーレイ"))
                colored=DrawingEffects.Overlay(colored,(Color)ColorConverter.ConvertFromString(effect.Color));
            dc.DrawDrawing(colored);
        }
        return result;
    }
}
