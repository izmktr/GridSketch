using System.Globalization;
using System.IO;
using System.Text.Json;
using System.Windows;
using System.Windows.Media;

namespace GridSketch;

public sealed class TextFrameSettings
{
    public bool Vertical { get; set; }
    public int Characters { get; set; } = 20;
    public int Lines { get; set; } = 10;
    public int Sections { get; set; } = 1;
    public double SectionGap { get; set; } = 24;
    public bool FixedCharacterAdvance { get; set; }
    public bool FixedLineAdvance { get; set; }
    public double CharacterPercent { get; set; } = 100;
    public double LinePercent { get; set; } = 150;
    public double CharacterPixels { get; set; } = 28;
    public double LinePixels { get; set; } = 42;
    public double Left { get; set; } = 12;
    public double Top { get; set; } = 12;
    public double Right { get; set; } = 12;
    public double Bottom { get; set; } = 12;
    public bool Kinsoku { get; set; } = true;
    public double CharacterAdvance(double fontSize) => FixedCharacterAdvance ? CharacterPixels : fontSize * CharacterPercent / 100;
    public double LineAdvance(double fontSize) => FixedLineAdvance ? LinePixels : fontSize * LinePercent / 100;
    public void Validate()
    {
        if(Characters is < 1 or > 200 || Lines is < 1 or > 200 || Sections is < 1 or > 16 || (long)Characters*Lines*Sections>40000)
            throw new InvalidDataException("文字フレームは1～200文字・1～200行・1～16段、合計40000マス以下にしてください。");
        if(new[]{Left,Top,Right,Bottom,SectionGap}.Any(v=>!double.IsFinite(v)||v<0||v>4096)
            || new[]{CharacterPercent,LinePercent}.Any(v=>!double.IsFinite(v)||v<10||v>1000)
            || new[]{CharacterPixels,LinePixels}.Any(v=>!double.IsFinite(v)||v<1||v>4096))
            throw new InvalidDataException("送りは10～1000%または1～4096px、余白と段間隔は0～4096pxで指定してください。");
    }
}

public sealed class TextCompositionRules
{
    public string Rotate { get; set; } = "ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz0123456789()[]{}<>ー―—…：；＝";
    public string Upright { get; set; } = "";
    public string NoLineStart { get; set; } = "、。，．・：；？！ー）〕］｝〉》」』】〙〗〟’”｠»ぁぃぅぇぉっゃゅょゎァィゥェォッャュョヮヵヶ々〻";
    public string NoLineEnd { get; set; } = "（〔［｛〈《「『【〘〖〝‘“｟«";
    public double MaximumCompressionPercent { get; set; } = 10;
    public TextCompositionRules Copy() => (TextCompositionRules)MemberwiseClone();
    public void Validate()
    {
        if(new[]{Rotate,Upright,NoLineStart,NoLineEnd}.Any(s=>s is null || s.Length>4096 || s.Any(char.IsControl))
            || !double.IsFinite(MaximumCompressionPercent) || MaximumCompressionPercent<0 || MaximumCompressionPercent>10)
            throw new InvalidDataException("組版の文字セットは4096文字以内、最大詰め率は0～10%で指定してください。");
    }
}

public static class TextRuleDefaults
{
    private static string DefaultPath => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"GridSketch","text-composition.json");
    public static TextCompositionRules Load(string? path = null)
    {
        try {var rules=JsonSerializer.Deserialize<TextCompositionRules>(File.ReadAllText(path??DefaultPath))!;rules.Validate();return rules;}
        catch(Exception e) when(e is IOException or UnauthorizedAccessException or JsonException or InvalidDataException or NullReferenceException) {return new();}
    }
    public static void Save(TextCompositionRules rules,string? path = null)
    {
        rules.Validate();path??=DefaultPath;Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        string temporary=path+"."+Guid.NewGuid().ToString("N")+".tmp";
        try {File.WriteAllText(temporary,JsonSerializer.Serialize(rules,SceneDocument.JsonOptions));File.Move(temporary,path,true);}
        finally {if(File.Exists(temporary)) File.Delete(temporary);}
    }
}

public sealed class TextFrameMetrics
{
    public SceneObject Node { get; }
    public double Advance { get; }
    public double LineAdvance { get; }
    public double Along { get; }
    public double Across { get; }
    public Size Size { get; }
    public Rect Bounds => new(Size);
    public TextFrameMetrics(SceneObject node)
    {
        Node=node;var f=node.TextFrame;
        Advance=f.CharacterAdvance(node.FontSize);LineAdvance=f.LineAdvance(node.FontSize);
        Along=node.FontSize+(f.Characters-1)*Advance;Across=node.FontSize+(f.Lines-1)*LineAdvance;
        double combined=Along*f.Sections+f.SectionGap*(f.Sections-1);
        Size=f.Vertical?new(Across+f.Left+f.Right,combined+f.Top+f.Bottom):new(combined+f.Left+f.Right,Across+f.Top+f.Bottom);
    }
    public Rect Section(int section)
    {
        var f=Node.TextFrame;double offset=section*(Along+f.SectionGap);
        return f.Vertical?new(f.Left,f.Top+offset,Across,Along):new(f.Left+offset,f.Top,Along,Across);
    }
    public Point Center(int section,int line,int character,double? advance=null)
    {
        var f=Node.TextFrame;var box=Section(section);double along=Node.FontSize/2+character*(advance??Advance);
        return f.Vertical?new(box.Right-Node.FontSize/2-line*LineAdvance,box.Top+along):new(box.Left+along,box.Top+Node.FontSize/2+line*LineAdvance);
    }
    public (int Characters,int Lines) Counts(Size size)
    {
        var f=Node.TextFrame;
        double width=Math.Max(0,size.Width-f.Left-f.Right),height=Math.Max(0,size.Height-f.Top-f.Bottom);
        double along=((f.Vertical?height:width)-f.SectionGap*(f.Sections-1))/f.Sections;
        double across=f.Vertical?width:height;
        int c=Math.Clamp((int)Math.Round((along-Node.FontSize)/Advance,MidpointRounding.AwayFromZero)+1,1,200);
        int r=Math.Clamp((int)Math.Round((across-Node.FontSize)/LineAdvance,MidpointRounding.AwayFromZero)+1,1,200);
        return (c,r);
    }
}

public readonly record struct FrameGlyph(string Text,int SourceIndex,Point Center,int Section,int Line);
public readonly record struct FrameCaret(int Index,Point Position,int Section,int Line);
public sealed record TextFrameLayout(List<FrameGlyph> Glyphs,int HiddenCharacters,List<(int Section,int Line)> Violations, List<FrameCaret> Carets);

public static class TextFrameComposer
{
    public static List<string> Elements(string text)
    {
        var result=new List<string>();var e=StringInfo.GetTextElementEnumerator(text.Replace("\r\n","\n").Replace('\r','\n'));
        while(e.MoveNext()) result.Add(e.GetTextElement());return result;
    }
    public static TextFrameLayout Compose(SceneObject node,TextCompositionRules rules)
    {
        var f=node.TextFrame;var metrics=new TextFrameMetrics(node);var source=Elements(node.Text);
        var output=new List<FrameGlyph>();var violations=new List<(int,int)>();int index=0,slot=0;
        var carets=new Dictionary<int,FrameCaret>();var lineEnds=new List<FrameCaret>();
        Point Edge(Point center,bool after)=>f.Vertical?new(center.X,center.Y+(after?1:-1)*node.FontSize/2):new(center.X+(after?1:-1)*node.FontSize/2,center.Y);
        void StartCaret() {if(slot<f.Lines*f.Sections) carets[index]=new(index,Edge(metrics.Center(slot/f.Lines,slot%f.Lines,0),false),slot/f.Lines,slot%f.Lines);}

        bool Break(string s)=>s is "\n" or "\f";
        bool Valid(int boundary)=>boundary<=0 || boundary>=source.Count || Break(source[boundary]) || Break(source[boundary-1])
            || (!rules.NoLineStart.Contains(source[boundary],StringComparison.Ordinal)&&!rules.NoLineEnd.Contains(source[boundary-1],StringComparison.Ordinal));
        while(index<source.Count && slot<f.Lines*f.Sections)
        {
            StartCaret();
            if(source[index]=="\f") {index++;slot=(slot/f.Lines+1)*f.Lines;continue;}
            if(source[index]=="\n") {index++;slot++;continue;}
            int count=0;while(count<f.Characters && index+count<source.Count && !Break(source[index+count])) count++;
            double advance=metrics.Advance;
            bool automatic=index+count<source.Count && !Break(source[index+count]);
            if(f.Kinsoku && automatic && !Valid(index+count))
            {
                double compressed=(metrics.Along-node.FontSize)/count;
                if(Valid(index+count+1) && compressed>=advance*(1-rules.MaximumCompressionPercent/100) && compressed>0)
                {count++;advance=compressed;}
                else if(count>1 && Valid(index+count-1)) count--;
                else violations.Add((slot/f.Lines,slot%f.Lines));
            }
            for(int i=0;i<count;i++)
            {
                var center=metrics.Center(slot/f.Lines,slot%f.Lines,i,advance);
                output.Add(new(source[index+i],index+i,center,slot/f.Lines,slot%f.Lines));
                carets[index+i]=new(index+i,Edge(center,false),slot/f.Lines,slot%f.Lines);
                carets[index+i+1]=new(index+i+1,Edge(center,true),slot/f.Lines,slot%f.Lines);
                if(i==count-1) lineEnds.Add(carets[index+i+1]);
            }
            index+=count;slot++;
            if(index<source.Count && source[index]=="\n") index++;
            else if(index<source.Count && source[index]=="\f") {index++;slot=((slot-1)/f.Lines+1)*f.Lines;}
        }
        if(index==source.Count && (source.Count==0 || Break(source[^1]))) StartCaret();
        return new(output,source.Skip(index).Count(s=>!Break(s)),violations,carets.Values.Concat(lineEnds).Distinct().OrderBy(c=>c.Index).ThenBy(c=>c.Section).ThenBy(c=>c.Line).ToList());
    }
    private static readonly Dictionary<char,char> VerticalForms = new()
    {
        ['（']='︵',['）']='︶',['｛']='︷',['｝']='︸',['〔']='︹',['〕']='︺',['【']='︻',['】']='︼',
        ['《']='︽',['》']='︾',['〈']='︿',['〉']='﹀',['「']='﹁',['」']='﹂',['『']='﹃',['』']='﹄',['［']='﹇',['］']='﹈'
    };
    public static (string Text,bool Rotate,bool Punctuation) VerticalGlyph(string text,string font,TextCompositionRules rules)
    {
        if(rules.Upright.Contains(text,StringComparison.Ordinal)) return(text,false,false);
        if(rules.Rotate.Contains(text,StringComparison.Ordinal)) return(text,true,false);
        if(text.Length==1 && VerticalForms.TryGetValue(text[0],out var substitute))
        {
            if(new Typeface(font).TryGetGlyphTypeface(out var glyphs) && glyphs.CharacterToGlyphMap.ContainsKey(substitute)) return(substitute.ToString(),false,false);
            return(text,true,false);
        }
        return(text,false,text is "、" or "。" or "，" or "．");
    }
    public static DrawingGroup Drawing(SceneObject node,TextCompositionRules rules)
    {
        var result=new DrawingGroup();using var dc=result.Open();var metrics=new TextFrameMetrics(node);var layout=Compose(node,rules);
        var glyphs=new Dictionary<string,DrawingGroup>();var measurements=new Dictionary<string,Size>();
        dc.PushClip(new RectangleGeometry(metrics.Bounds));
        foreach(var glyph in layout.Glyphs)
        {
            var display=node.TextFrame.Vertical?VerticalGlyph(glyph.Text,node.Font,rules):(glyph.Text,false,false);
            if(!glyphs.TryGetValue(display.Item1,out var drawing))
            {
                glyphs[display.Item1]=drawing=SceneRenderer.StyledText(node,display.Item1,node.Font,node.FontSize);
                var text=new FormattedText(display.Item1,CultureInfo.CurrentCulture,FlowDirection.LeftToRight,new Typeface(node.Font),node.FontSize,Brushes.Black,1);
                measurements[display.Item1]=new(text.WidthIncludingTrailingWhitespace,text.Height);
            }
            var size=measurements[display.Item1];
            dc.PushClip(new RectangleGeometry(metrics.Section(glyph.Section)));
            dc.PushTransform(new TranslateTransform(glyph.Center.X,glyph.Center.Y));
            dc.PushTransform(new RotateTransform(display.Item2?90:0));
            var origin=new Point(-size.Width/2,-size.Height/2);
            if(display.Item3 && !drawing.Bounds.IsEmpty) origin=new(node.FontSize/2-drawing.Bounds.Right,-node.FontSize/2-drawing.Bounds.Top);
            dc.PushTransform(new TranslateTransform(origin.X,origin.Y));dc.DrawDrawing(drawing);dc.Pop();dc.Pop();dc.Pop();dc.Pop();
        }
        dc.Pop();return result;
    }
}
