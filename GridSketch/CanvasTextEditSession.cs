using System.Globalization;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;

namespace GridSketch;

public readonly record struct TextEditCaret(int Index,Point Position,int Line);
public readonly record struct TextEditCell(int Index,Rect Bounds);

// Indices are grapheme indices, never UTF-16 offsets. The hidden tail is never selected.
public sealed class CanvasTextEditSession
{
    private readonly SceneDocument document;
    public string NodeId { get; }
    public SceneObject Node => document.Find(NodeId)!;
    public int Caret { get; private set; }
    public int Anchor { get; private set; }
    public int VisibleEnd { get; private set; }
    public List<TextEditCaret> Carets { get; private set; } = [];
    public List<TextEditCell> Cells { get; private set; } = [];
    public bool Vertical => Node.Kind==ObjectKind.TextFrame && Node.TextFrame.Vertical;
    public int SelectionStart => Math.Min(Caret,Anchor);
    public int SelectionEnd => Math.Max(Caret,Anchor);
    private int? caretLine;
    public TextFormat? PendingFormat {get;set;}
    public TextFormat InsertionFormat => PendingFormat ?? TextFormatting.Expand(Node).ElementAtOrDefault(SelectionEnd>SelectionStart?SelectionStart:Math.Max(0,SelectionStart-1)) ?? new();
    public TextEditCaret Current
    {
        get {var matches=Carets.Where(c=>c.Index==Caret).ToList();return matches.LastOrDefault(c=>caretLine is null || c.Line==caretLine,matches[^1]);}
    }
    public Rect HitBounds { get; private set; }
    private double? preferredAlong;
    public CanvasTextEditSession(SceneDocument document,SceneObject node)
    {
        if(node.Kind is not (ObjectKind.Text or ObjectKind.TextFrame)) throw new ArgumentException("文字オブジェクトを選択してください。");
        this.document=document;NodeId=node.Id;Rebuild();
    }
    public void Rebuild()
    {
        var node=Node;Carets=[];Cells=[];
        if(node.Kind==ObjectKind.TextFrame)
        {
            var layout=TextFrameComposer.Compose(node,document.TextRules);
            Carets=layout.Carets.Select(c=>new TextEditCaret(c.Index,c.Position,c.Section*node.TextFrame.Lines+c.Line)).ToList();
            foreach(var g in layout.Glyphs) Cells.Add(new(g.SourceIndex,new Rect(g.Center.X-node.FontSize/2,g.Center.Y-node.FontSize/2,node.FontSize,node.FontSize)));
            HitBounds=new TextFrameMetrics(node).Bounds;
        }
        else if(node.TextFormats.Count>0)
        {
            var layout=new StyledTextLayout(node);Carets=layout.Carets;Cells=layout.Cells;HitBounds=layout.Bounds;
        }
        else
        {
            var text=string.Concat(TextFrameComposer.Elements(node.Text));
            var formatted=new FormattedText(text,CultureInfo.CurrentCulture,FlowDirection.LeftToRight,new Typeface(node.Font),node.FontSize,Brushes.Black,1);
            double lineHeight=new FormattedText("国",CultureInfo.CurrentCulture,FlowDirection.LeftToRight,new Typeface(node.Font),node.FontSize,Brushes.Black,1).Height;
            var elements=TextFrameComposer.Elements(text);int offset=0,line=0;double x=0;
            Carets.Add(new(0,new(0,lineHeight/2),0));
            for(int i=0;i<elements.Count;i++)
            {
                var element=elements[i];
                if(element=="\n")
                {
                    Cells.Add(new(i,new Rect(x,line*lineHeight,Math.Max(4,node.FontSize*.25),lineHeight)));
                    x=0;line++;Carets.Add(new(i+1,new(0,line*lineHeight+lineHeight/2),line));offset+=element.Length;continue;
                }
                var bounds=formatted.BuildHighlightGeometry(new Point(),offset,element.Length)?.Bounds ?? Rect.Empty;
                if(bounds.IsEmpty) bounds=new Rect(x,line*lineHeight,node.FontSize*.5,lineHeight);
                Cells.Add(new(i,bounds));
                Carets[^1]=new(i,new(bounds.Left,bounds.Top+bounds.Height/2),line);
                x=bounds.Right;Carets.Add(new(i+1,new(x,bounds.Top+bounds.Height/2),line));offset+=element.Length;
            }
            HitBounds=new Rect(0,0,Math.Max(node.FontSize,formatted.WidthIncludingTrailingWhitespace),Math.Max(lineHeight,formatted.Height));
        }
        if(Carets.Count==0) Carets.Add(new(0,new Point(),0));
        VisibleEnd=Carets.Max(c=>c.Index);Caret=Clamp(Caret);Anchor=Clamp(Anchor);
    }
    private int Clamp(int index) => Carets.MinBy(c=>Math.Abs(c.Index-Math.Clamp(index,0,VisibleEnd))).Index;
    public void Select(int index,bool extend=false)
    {
        PendingFormat=null;Caret=Clamp(index);if(!extend) Anchor=Caret;preferredAlong=null;caretLine=null;
    }
    public void SelectAll() {PendingFormat=null;Anchor=0;Caret=VisibleEnd;preferredAlong=null;}
    private static List<string> SourceElements(string text)
    {
        var result=new List<string>();var iterator=StringInfo.GetTextElementEnumerator(text);
        while(iterator.MoveNext()) result.Add(iterator.GetTextElement());return result;
    }
    public string SelectedText => string.Concat(SourceElements(Node.Text).Skip(SelectionStart).Take(SelectionEnd-SelectionStart));
    private TextEditCaret HitCaret(Point point)
    {
        // Pick the visual line first, then the nearest insertion position within it.
        var line=Carets.GroupBy(c=>c.Line).MinBy(g=>
        {
            var rect=Rect.Empty;foreach(var c in g) rect.Union(c.Position);
            rect.Inflate(Vertical?Node.FontSize/2:0,Vertical?0:Node.FontSize/2);
            double dx=Math.Max(0,Math.Max(rect.Left-point.X,point.X-rect.Right));double dy=Math.Max(0,Math.Max(rect.Top-point.Y,point.Y-rect.Bottom));return dx*dx+dy*dy;
        })!;
        return line.MinBy(c=>(c.Position-point).LengthSquared);
    }
    public int Hit(Point point)=>HitCaret(point).Index;
    public void SelectAt(Point point,bool extend=false) {var hit=HitCaret(point);Select(hit.Index,extend);caretLine=hit.Line;}
    public void Replace(string input)
    {
        if(!document.Editable(Node)) throw new InvalidOperationException("ロックされています。");
        var elements=SourceElements(Node.Text);var inserted=SourceElements(input);int start=SelectionStart;
        var result=string.Concat(elements.Take(start).Concat(inserted).Concat(elements.Skip(SelectionEnd)));
        if(result.Length>10000) throw new InvalidOperationException("文章は10000文字以内で入力してください。");
        var formats=TextFormatting.Expand(Node);var insertedFormat=InsertionFormat;
        var updated=TextFormatting.ReplacementFormats(Node,start,SelectionEnd,input,insertedFormat);
        Node.Text=result;TextFormatting.Store(Node,updated);caretLine=null;Caret=Anchor=start+inserted.Count;Rebuild();Anchor=Caret;preferredAlong=null;
    }
    public void FormatSelection(Func<TextFormat,TextFormat> transform)
    {
        if(!document.Editable(Node))throw new InvalidOperationException("ロックされています。");
        if(SelectionStart==SelectionEnd){PendingFormat=transform(InsertionFormat with {});return;}
        var formats=TextFormatting.Expand(Node);
        for(int i=SelectionStart;i<SelectionEnd;i++)formats[i]=transform(formats[i] with {});
        TextFormatting.Store(Node,formats);Rebuild();
    }
    public void Delete(bool backwards)
    {
        if(Caret==Anchor)
        {
            if(backwards && Caret>0) Anchor=Clamp(Caret-1);
            else if(!backwards && Caret<VisibleEnd) Anchor=Clamp(Caret+1);
            else return;
        }
        Replace("");
    }
    public void Move(Key key,bool extend,bool control=false)
    {
        PendingFormat=null;
        if(key is Key.Home or Key.End)
        {
            var range=control?Carets:Carets.Where(c=>c.Line==Current.Line);
            int line=Current.Line;Select(key==Key.Home?range.Min(c=>c.Index):range.Max(c=>c.Index),extend);if(!control) caretLine=line;return;
        }
        int step=Vertical ? key==Key.Up?-1:key==Key.Down?1:0 : key==Key.Left?-1:key==Key.Right?1:0;
        if(step!=0)
        {
            if(!extend && Caret!=Anchor) Select(step<0?SelectionStart:SelectionEnd);
            else Select(Caret+step,extend);
            return;
        }
        int lineStep=Vertical ? key==Key.Right?-1:key==Key.Left?1:0 : key==Key.Up?-1:key==Key.Down?1:0;
        if(lineStep==0) return;
        var lines=Carets.Select(c=>c.Line).Distinct().OrderBy(x=>x).ToList();int target=lines.IndexOf(Current.Line)+lineStep;
        if(target<0 || target>=lines.Count) return;
        preferredAlong??=Vertical?Current.Position.Y:Current.Position.X;
        Caret=Carets.Where(c=>c.Line==lines[target]).MinBy(c=>Math.Abs((Vertical?c.Position.Y:c.Position.X)-preferredAlong.Value)).Index;
        caretLine=lines[target];if(!extend) Anchor=Caret;
    }
}
