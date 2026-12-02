using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Media;

namespace GridSketch;

public sealed record TextFormat
{
    public bool Bold {get;set;}
    public bool Italic {get;set;}
    public bool Underline {get;set;}
    public bool Strike {get;set;}
    public string Baseline {get;set;} = "normal";
    public string? Color {get;set;}
    public string? Background {get;set;}
    public double? Size {get;set;}
}
public sealed class TextFormatSpan
{
    public int Start {get;set;}
    public int Length {get;set;}
    public TextFormat Format {get;set;} = new();
}
public static class TextFormatting
{
    public static TextFormat[] Expand(SceneObject node)=>Expand(node.Text,node.TextFormats);
    private static TextFormat[] Expand(string text,List<TextFormatSpan> spans)
    {
        var result=Enumerable.Range(0,new StringInfo(text).LengthInTextElements).Select(_=>new TextFormat()).ToArray();
        foreach(var span in spans) for(int i=Math.Max(0,span.Start);i<Math.Min(result.Length,(long)span.Start+span.Length);i++)result[i]=span.Format with {};
        return result;
    }
    public static void Store(SceneObject node,IEnumerable<TextFormat> formats)
    {
        var spans=new List<TextFormatSpan>();int index=0;
        foreach(var format in formats)
        {
            if(format!=new TextFormat())
            {
                if(spans.LastOrDefault() is {} last && last.Start+last.Length==index && last.Format==format)last.Length++;
                else spans.Add(new(){Start=index,Length=1,Format=format with {}});
            }
            index++;
        }
        node.TextFormats=spans;
    }
    public static void TextChanged(SceneObject node,string oldText,string newText)
    {
        if(node.TextFormats.Count==0)return;
        var old=TextFrameComposer.Elements(oldText);var next=TextFrameComposer.Elements(newText);var formats=Expand(oldText,node.TextFormats);
        int prefix=0,suffix=0;
        while(prefix<Math.Min(old.Count,next.Count) && old[prefix]==next[prefix])prefix++;
        while(suffix<Math.Min(old.Count,next.Count)-prefix && old[^(suffix+1)]==next[^(suffix+1)])suffix++;
        var inherited=formats.Length==0?new():formats[Math.Clamp(prefix-1,0,formats.Length-1)];
        Store(node,formats.Take(prefix).Concat(Enumerable.Repeat(inherited,next.Count-prefix-suffix)).Concat(formats.Skip(old.Count-suffix)));
    }
    public static TextFormat[] ReplacementFormats(SceneObject node,int start,int end,string input,TextFormat inserted)
    {
        var offsets=StringInfo.ParseCombiningCharacters(node.Text);var formats=Expand(node);
        int from=start<offsets.Length?offsets[start]:node.Text.Length,to=end<offsets.Length?offsets[end]:node.Text.Length;
        var byCharacter=new List<TextFormat>();
        for(int i=0;i<offsets.Length;i++)byCharacter.AddRange(Enumerable.Repeat(formats[i],(i+1<offsets.Length?offsets[i+1]:node.Text.Length)-offsets[i]));
        var result=node.Text[..from]+input+node.Text[to..];
        var next=byCharacter.Take(from).Concat(Enumerable.Repeat(inserted,input.Length)).Concat(byCharacter.Skip(to)).ToArray();
        return StringInfo.ParseCombiningCharacters(result).Select(i=>next[i] with {}).ToArray();
    }
    public static void Validate(SceneObject node)
    {
        if(node.TextFormats is null || node.TextFormats.Count>10000)throw new InvalidDataException("文字修飾の範囲が不正です。");
        int count=new StringInfo(node.Text).LengthInTextElements,end=0;
        foreach(var span in node.TextFormats)
        {
            if(span is null || span.Format is null || span.Start<end || span.Length<=0 || (long)span.Start+span.Length>count)throw new InvalidDataException("文字修飾の範囲が不正です。");
            end=span.Start+span.Length;var f=span.Format;
            if(f.Baseline is not ("normal" or "super" or "sub") || f.Size is {} size && (!double.IsFinite(size)||size<1||size>512))throw new InvalidDataException("文字修飾のサイズ・位置が不正です。");
            if(f.Color is not null)_=(Color)ColorConverter.ConvertFromString(f.Color);
            if(f.Background is not null)_=(Color)ColorConverter.ConvertFromString(f.Background);
        }
    }
}

public sealed class StyledTextLayout
{
    public DrawingGroup Drawing {get;} = new();
    public List<TextEditCaret> Carets {get;}=[];
    public List<TextEditCell> Cells {get;}=[];
    public Rect Bounds {get;private set;}
    private sealed record Run(int Start,List<string> Elements,TextFormat Style,FormattedText Text,double Shift);
    public StyledTextLayout(SceneObject node)
    {
        var elements=TextFrameComposer.Elements(node.Text);var formats=TextFormatting.Expand(node);double y=0,maxWidth=0;int at=0,line=0;
        using var dc=Drawing.Open();
        do
        {
            var runs=new List<Run>();int lineStart=at;
            while(at<elements.Count && elements[at]!="\n")
            {
                int start=at;var f=formats[at];var segment=new List<string>();
                do {segment.Add(elements[at++]);}while(at<elements.Count && elements[at]!="\n" && formats[at]==f);
                double size=f.Size??node.FontSize,shift=f.Baseline=="super"?-size*.35:f.Baseline=="sub"?size*.2:0;
                var text=new FormattedText(string.Concat(segment),CultureInfo.CurrentCulture,FlowDirection.LeftToRight,
                    new Typeface(new FontFamily(node.Font),f.Italic?FontStyles.Italic:FontStyles.Normal,f.Bold?FontWeights.Bold:FontWeights.Normal,FontStretches.Normal),size*(f.Baseline=="normal"?1:.7),Brushes.Black,1);
                var decorations=new TextDecorationCollection();if(f.Underline)decorations.Add(TextDecorations.Underline[0]);if(f.Strike)decorations.Add(TextDecorations.Strikethrough[0]);text.SetTextDecorations(decorations);
                runs.Add(new(start,segment,f,text,shift));
            }
            var basis=new FormattedText("国",CultureInfo.CurrentCulture,FlowDirection.LeftToRight,new Typeface(node.Font),node.FontSize,Brushes.Black,1);
            double ascent=Math.Max(basis.Baseline,runs.Select(r=>r.Text.Baseline-r.Shift).DefaultIfEmpty(0).Max());
            double descent=Math.Max(basis.Height-basis.Baseline,runs.Select(r=>r.Text.Height-r.Text.Baseline+r.Shift).DefaultIfEmpty(0).Max());
            double height=ascent+descent,x=0;Carets.Add(new(lineStart,new(0,y+height/2),line));
            foreach(var run in runs)
            {
                var origin=new Point(x,y+ascent-run.Text.Baseline+run.Shift);
                if(run.Style.Background is {} background)dc.DrawRectangle(SceneRenderer.Brush(background),null,new Rect(x,y,run.Text.WidthIncludingTrailingWhitespace,height));
                dc.DrawGeometry(SceneRenderer.Brush(run.Style.Color??node.Color),null,run.Text.BuildGeometry(origin));
                int offset=0;
                for(int i=0;i<run.Elements.Count;i++)
                {
                    var box=run.Text.BuildHighlightGeometry(origin,offset,run.Elements[i].Length)?.Bounds??Rect.Empty;
                    if(box.IsEmpty)box=new Rect(x,y,run.Text.WidthIncludingTrailingWhitespace/run.Elements.Count,height);
                    Cells.Add(new(run.Start+i,box));Carets[^1]=new(run.Start+i,new(box.Left,y+height/2),line);
                    Carets.Add(new(run.Start+i+1,new(box.Right,y+height/2),line));offset+=run.Elements[i].Length;
                }
                x+=run.Text.WidthIncludingTrailingWhitespace;
            }
            maxWidth=Math.Max(maxWidth,x);
            if(at<elements.Count){Cells.Add(new(at,new Rect(x,y,Math.Max(4,node.FontSize*.25),height)));at++;}
            else {y+=height;break;}
            y+=height;line++;
        }while(true);
        Bounds=new Rect(0,0,Math.Max(node.FontSize,maxWidth),y);
    }
}
