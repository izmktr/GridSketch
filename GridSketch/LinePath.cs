using System.Windows;
using System.Windows.Media;

namespace GridSketch;

public sealed class LineVertex
{
    public double X { get; set; }
    public double Y { get; set; }
    public double InX { get; set; }
    public double InY { get; set; }
    public double OutX { get; set; }
    public double OutY { get; set; }
    public LineVertex Copy() => (LineVertex)MemberwiseClone();
    [System.Text.Json.Serialization.JsonIgnore] public Point Point => new(X, Y);
}

public static class LinePath
{
    public static readonly string[] Kinds = ["折れ線", "角丸折れ線", "なめらかな曲線", "ベジェ曲線", "B-スプライン"];
    public static string Kind(SceneObject n) => n.PathKind == "直線" ? "折れ線" : n.PathKind == "曲線" ? "ベジェ曲線" : n.PathKind;
    public static List<LineVertex> Vertices(SceneObject n)
    {
        var v = n.LineVertices?.Select(p => p.Copy()).ToList() ?? [new()];
        if (n.LineVertices is null)
        {
            if (n.PathKind == "折れ線") v.Add(new() { X = n.ControlX, Y = n.ControlY });
            v.Add(new());
            if (n.PathKind == "曲線")
            {
                v[0].OutX = n.ControlX * 2 / 3; v[0].OutY = n.ControlY * 2 / 3;
                v[^1].InX = (n.ControlX - n.EndX) * 2 / 3; v[^1].InY = (n.ControlY - n.EndY) * 2 / 3;
            }
        }
        v[0].X = v[0].Y = 0; v[^1].X = n.EndX; v[^1].Y = n.EndY;
        return v;
    }
    public static void Ensure(SceneObject n)
    {
        if (n.LineVertices is not null) return;
        n.LineVertices = Vertices(n); n.PathKind = Kind(n);
    }
    public static void SetKind(SceneObject n, string kind)
    {
        var old = Kind(n); Ensure(n);
        if (kind == "ベジェ曲線" && old != kind)
        {
            var segments = Segments(n);
            var vertices = new List<LineVertex> { new() };
            foreach (var s in segments)
            {
                vertices[^1].OutX = s.C1.X - s.Start.X; vertices[^1].OutY = s.C1.Y - s.Start.Y;
                vertices.Add(new() { X = s.End.X, Y = s.End.Y, InX = s.C2.X - s.End.X, InY = s.C2.Y - s.End.Y });
            }
            n.LineVertices = vertices;
        }
        n.PathKind = kind;
    }
    public readonly record struct Segment(Point Start, Point C1, Point C2, Point End, int Before)
    {
        public Point At(double t)
        {
            var a = Mix(Start, C1, t); var b = Mix(C1, C2, t); var c = Mix(C2, End, t);
            return Mix(Mix(a, b, t), Mix(b, c, t), t);
        }
    }
    public static Point Mix(Point a, Point b, double t) => a + (b - a) * t;
    private static Segment Straight(Point a, Point b, int i) => new(a, Mix(a,b,1d/3), Mix(a,b,2d/3), b, i);
    public static List<Segment> Segments(SceneObject n)
    {
        var v = Vertices(n); var p = v.Select(x => x.Point).ToArray(); var result = new List<Segment>();
        var kind = Kind(n);
        if (kind == "B-スプライン")
        {
            int degree = Math.Min(3, p.Length - 1), spans = p.Length - degree;
            double[] knots = Enumerable.Range(0, p.Length + degree + 1).Select(i => i <= degree ? 0d : i >= p.Length ? (double)spans : i - degree).ToArray();
            Point Eval(double u, int span)
            {
                var d = Enumerable.Range(0, degree + 1).Select(j => p[span - degree + j]).ToArray();
                for (int r = 1; r <= degree; r++) for (int j = degree; j >= r; j--)
                {
                    int i = span - degree + j; double width = knots[i + degree - r + 1] - knots[i];
                    d[j] = Mix(d[j-1], d[j], width == 0 ? 0 : (u - knots[i]) / width);
                }
                return d[degree];
            }
            for (int k = degree; k < p.Length; k++)
            {
                double a = knots[k], b = knots[k+1]; if (a == b) continue;
                var s = Eval(a,k); var e = Eval(b,k); var q = Eval(a+(b-a)/3,k); var r = Eval(a+2*(b-a)/3,k);
                var u = (Vector)q * 27 - (Vector)s * 8 - (Vector)e;
                var w = (Vector)r * 27 - (Vector)s - (Vector)e * 8;
                result.Add(new(s, (Point)((u*2-w)/18), (Point)((w*2-u)/18), e, Math.Min(k-degree, p.Length-2)));
            }
        }
        else if (kind == "角丸折れ線")
        {
            var current = p[0];
            for (int i=1;i<p.Length-1;i++)
            {
                var a = p[i-1]-p[i]; var b = p[i+1]-p[i];
                double d = Math.Min(n.CornerRadius, Math.Min(a.Length,b.Length)/2);
                if (a.Length < 1e-9 || b.Length < 1e-9) { result.Add(Straight(current,p[i],i-1)); current=p[i]; continue; }
                a.Normalize(); b.Normalize(); var entry=p[i]+a*d; var exit=p[i]+b*d;
                result.Add(Straight(current,entry,i-1));
                result.Add(new(entry,Mix(entry,p[i],2d/3),Mix(exit,p[i],2d/3),exit,i-1)); current=exit;
            }
            result.Add(Straight(current,p[^1],p.Length-2));
        }
        else for (int i=0;i<p.Length-1;i++)
        {
            if (kind == "ベジェ曲線") result.Add(new(p[i],p[i]+new Vector(v[i].OutX,v[i].OutY),p[i+1]+new Vector(v[i+1].InX,v[i+1].InY),p[i+1],i));
            else if (kind == "なめらかな曲線") result.Add(new(p[i],p[i]+(p[i+1]-p[Math.Max(0,i-1)])/6,p[i+1]-(p[Math.Min(p.Length-1,i+2)]-p[i])/6,p[i+1],i));
            else result.Add(Straight(p[i],p[i+1],i));
        }
        return result;
    }
    public static StreamGeometry Geometry(SceneObject n)
    {
        var g = new StreamGeometry(); using(var c=g.Open())
        { c.BeginFigure(new(),false,false); foreach(var s in Segments(n)) c.BezierTo(s.C1,s.C2,s.End,true,false); }
        return g;
    }
    public static (Vector Start, Vector End) Directions(SceneObject n)
    {
        var s=Segments(n); Vector a=default,b=default;
        foreach(var p in s.SelectMany(x=>new[]{x.C1,x.C2,x.End})) if((a=s[0].Start-p).Length>1e-9) break;
        foreach(var p in s.AsEnumerable().Reverse().SelectMany(x=>new[]{x.C2,x.C1,x.Start})) if((b=s[^1].End-p).Length>1e-9) break;
        return (a,b);
    }
    public static (int Segment, double T, double Distance) Nearest(SceneObject n, Point point, Matrix? transform = null)
    {
        Point World(Point p) => transform?.Transform(p) ?? p;
        var segments=Segments(n); int best=0; double tBest=.5, distance=double.MaxValue;
        for(int i=0;i<segments.Count;i++) for(int j=0;j<48;j++)
        {
            var a=World(segments[i].At(j/48d)); var b=World(segments[i].At((j+1)/48d)); var d=b-a;
            double t=d.LengthSquared<1e-18?0:Math.Clamp(Vector.Multiply(point-a,d)/d.LengthSquared,0,1);
            double dist=(Mix(a,b,t)-point).Length;
            if(dist<distance) { distance=dist; best=i; tBest=(j+t)/48; }
        }
        double left=Math.Max(0,tBest-1d/48), right=Math.Min(1,tBest+1d/48);
        for(int iteration=0;iteration<28;iteration++)
        {
            double a=left+(right-left)/3, b=right-(right-left)/3;
            if((World(segments[best].At(a))-point).LengthSquared < (World(segments[best].At(b))-point).LengthSquared) right=b;
            else left=a;
        }
        tBest=(left+right)/2; distance=(World(segments[best].At(tBest))-point).Length;
        return(best,tBest,distance);
    }
    public static void Insert(SceneObject n, int segment, double t)
    {
        Ensure(n); var s=Segments(n)[segment]; t=Math.Clamp(t,.001,.999);
        var vertices=n.LineVertices!; int i=s.Before;
        if(n.PathKind=="ベジェ曲線")
        {
            var a=Mix(s.Start,s.C1,t); var b=Mix(s.C1,s.C2,t); var c=Mix(s.C2,s.End,t);
            var d=Mix(a,b,t); var e=Mix(b,c,t); var p=Mix(d,e,t);
            vertices[i].OutX=a.X-s.Start.X; vertices[i].OutY=a.Y-s.Start.Y;
            vertices[i+1].InX=c.X-s.End.X; vertices[i+1].InY=c.Y-s.End.Y;
            vertices.Insert(i+1,new(){X=p.X,Y=p.Y,InX=d.X-p.X,InY=d.Y-p.Y,OutX=e.X-p.X,OutY=e.Y-p.Y});
        }
        else { var p=s.At(t); vertices.Insert(i+1,new(){X=p.X,Y=p.Y}); }
    }
    public static LineHandle Anchor(int i, int count) => i==0?LineHandle.Start:i==count-1?LineHandle.End:(LineHandle)(100+i);
    public static LineHandle Tangent(int i, bool outgoing) => (LineHandle)(10000+i*2+(outgoing?1:0));
    public static int Index(LineHandle h, int count) => h==LineHandle.Start?0:h==LineHandle.End?count-1:(int)h>=10000?((int)h-10000)/2:(int)h-100;
    public static bool IsTangent(LineHandle h) => (int)h>=10000;
    public static Point HandlePoint(SceneObject n, LineHandle h)
    {
        var v=Vertices(n); int i=Index(h,v.Count); var p=v[i];
        return !IsTangent(h)?p.Point:p.Point+((int)h%2==1?new Vector(p.OutX,p.OutY):new Vector(p.InX,p.InY));
    }
    public static void Transform(SceneObject n, Matrix matrix)
    {
        if(n.LineVertices is null) return;
        foreach(var v in n.LineVertices)
        {
            var p=matrix.Transform(new Vector(v.X,v.Y)); var a=matrix.Transform(new Vector(v.InX,v.InY)); var b=matrix.Transform(new Vector(v.OutX,v.OutY));
            v.X=p.X; v.Y=p.Y; v.InX=a.X; v.InY=a.Y; v.OutX=b.X; v.OutY=b.Y;
        }
    }
}
