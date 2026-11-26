using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace GridSketch;

internal static class DrawingEffects
{
    // Recolor the source while retaining coverage. Vector drawings remain vectors in PDF.
    internal static Drawing Overlay(Drawing source,Color color)
    {
        Color Mix(Color original)=>Color.FromArgb(original.A,
            (byte)((original.R*(255-color.A)+color.R*color.A+127)/255),
            (byte)((original.G*(255-color.A)+color.G*color.A+127)/255),
            (byte)((original.B*(255-color.A)+color.B*color.A+127)/255));
        Brush? Recolor(Brush? brush)
        {
            if(brush is SolidColorBrush solid) return new SolidColorBrush(Mix(solid.Color)){Opacity=solid.Opacity};
            return brush;
        }
        switch(source)
        {
            case DrawingGroup group:
                var result=group.Clone();result.Children.Clear();
                foreach(var child in group.Children) result.Children.Add(Overlay(child,color));
                return result;
            case GeometryDrawing geometry:
                var shape=geometry.Clone();shape.Brush=Recolor(shape.Brush);
                if(shape.Pen is {} pen) pen.Brush=Recolor(pen.Brush);
                return shape;
            case ImageDrawing image when image.ImageSource is BitmapSource bitmap:
                var converted=new FormatConvertedBitmap(bitmap,PixelFormats.Bgra32,null,0);
                int stride=checked(bitmap.PixelWidth*4);var pixels=new byte[checked(stride*bitmap.PixelHeight)];converted.CopyPixels(pixels,stride,0);
                for(int i=0;i<pixels.Length;i+=4)
                {
                    var mixed=Mix(Color.FromArgb(pixels[i+3],pixels[i+2],pixels[i+1],pixels[i]));
                    pixels[i]=mixed.B;pixels[i+1]=mixed.G;pixels[i+2]=mixed.R;
                }
                var recolored=BitmapSource.Create(bitmap.PixelWidth,bitmap.PixelHeight,96,96,PixelFormats.Bgra32,null,pixels,stride);recolored.Freeze();
                return new ImageDrawing(recolored,image.Rect);
            default:return source;
        }
    }

    internal static Drawing SoftEffect(Drawing source,LayerEffect effect)
    {
        var bounds=source.Bounds;
        if(bounds.IsEmpty || bounds.Width<=0 || bounds.Height<=0) return new DrawingGroup();
        // Soft effects alone are rasterized. Bound memory for large grids; source artwork
        // keeps its original resolution and vector geometry.
        double scale=Math.Min(2,2040/Math.Max(bounds.Width+effect.Blur*2+8,bounds.Height+effect.Blur*2+8));
        int radius=effect.Blur<=0?0:Math.Max(1,(int)Math.Round(effect.Blur*scale/3));
        double pad=(radius*3+2)/scale;bounds.Inflate(pad,pad);
        int width=Math.Max(1,(int)Math.Ceiling(bounds.Width*scale)),height=Math.Max(1,(int)Math.Ceiling(bounds.Height*scale));
        var visual=new DrawingVisual();using(var dc=visual.RenderOpen())
        {
            dc.PushTransform(new MatrixTransform(scale,0,0,scale,-bounds.X*scale,-bounds.Y*scale));dc.DrawDrawing(source);dc.Pop();
        }
        var target=new RenderTargetBitmap(width,height,96,96,PixelFormats.Pbgra32);target.Render(visual);
        var bytes=new byte[width*height*4];target.CopyPixels(bytes,width*4,0);
        var alpha=new float[width*height];for(int i=0;i<alpha.Length;i++) alpha[i]=bytes[i*4+3];
        if(radius>0) for(int pass=0;pass<3;pass++) alpha=BoxBlur(alpha,width,height,radius);
        var color=(Color)ColorConverter.ConvertFromString(effect.Color);
        for(int i=0;i<alpha.Length;i++)
        {
            double coverage=alpha[i];
            if(effect.Kind=="光彩（外側）") coverage*=1-bytes[i*4+3]/255.0;
            byte a=(byte)Math.Clamp((int)Math.Round(coverage*color.A/255),0,255);
            bytes[i*4]=(byte)((color.B*a+127)/255);bytes[i*4+1]=(byte)((color.G*a+127)/255);
            bytes[i*4+2]=(byte)((color.R*a+127)/255);bytes[i*4+3]=a;
        }
        var bitmap=BitmapSource.Create(width,height,96,96,PixelFormats.Pbgra32,null,bytes,width*4);bitmap.Freeze();
        if(effect.Kind=="ドロップシャドウ") bounds.Offset(effect.OffsetX,effect.OffsetY);
        // Match the raster's exact pixel footprint, avoiding a fractional rescale.
        bounds.Width=width/scale;bounds.Height=height/scale;
        return new ImageDrawing(bitmap,bounds);
    }

    private static float[] BoxBlur(float[] source,int width,int height,int radius)
    {
        var horizontal=new float[source.Length];var result=new float[source.Length];int count=radius*2+1;
        for(int y=0;y<height;y++)
        {
            double sum=0;int row=y*width;
            for(int x=0;x<=radius && x<width;x++) sum+=source[row+x];
            for(int x=0;x<width;x++)
            {
                horizontal[row+x]=(float)(sum/count);
                if(x-radius>=0) sum-=source[row+x-radius];
                if(x+radius+1<width) sum+=source[row+x+radius+1];
            }
        }
        for(int x=0;x<width;x++)
        {
            double sum=0;for(int y=0;y<=radius && y<height;y++) sum+=horizontal[y*width+x];
            for(int y=0;y<height;y++)
            {
                result[y*width+x]=(float)(sum/count);
                if(y-radius>=0) sum-=horizontal[(y-radius)*width+x];
                if(y+radius+1<height) sum+=horizontal[(y+radius+1)*width+x];
            }
        }
        return result;
    }
}
