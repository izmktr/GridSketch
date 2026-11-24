using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace GridSketch;

public sealed class ScenePage
{
    public string Name { get; set; } = "ページ";
    public bool UseCommonPaper { get; set; }
    public SceneObject Canvas { get; set; } = new() { Kind=ObjectKind.Canvas, Name="キャンバス", Width=800, Height=600 };
    [JsonIgnore] public string Id => Canvas.Id;
}

public sealed partial class SceneDocument
{
    public List<ScenePage> Pages { get; set; } = [new()];
    private string? activePageId;
    public string ActivePageId { get => Pages.Any(p=>p.Id==activePageId)?activePageId!:Pages[0].Id; set=>activePageId=value; }
    public SceneObject? CommonPaper { get; set; }
    [JsonIgnore] public ScenePage ActivePage => Pages.First(p=>p.Id==ActivePageId);
    [JsonIgnore] public SceneObject Canvas { get=>ActivePage.Canvas; set { if(Pages.Count==0) Pages.Add(new()); ActivePage.Canvas=value; activePageId=value.Id; } }
    // Read the former single-canvas format, but never write a duplicate canvas.
    [JsonPropertyName("Canvas"), JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)]
    public SceneObject? LegacyCanvas { get=>null; set {if(value is not null) Canvas=value;} }
    public static string ContentState(string snapshot) => System.Text.RegularExpressions.Regex.Replace(snapshot, @"(?m)^  ""ActivePageId"":.*\r?\n", "");
    public bool MatchesContent(string snapshot) => ContentState(Snapshot())==ContentState(snapshot);
    public ScenePage? PageFor(SceneObject node) => Pages.FirstOrDefault(p=>Walk(p.Canvas).Contains(node));
    public IEnumerable<SceneObject> CurrentObjects() => Walk(Canvas);
    internal void NormalizePages()
    {
        if(Pages is null || Pages.Count is <1 or >1000 || Pages.Any(p=>p is null || p.Canvas is null || string.IsNullOrWhiteSpace(p.Name) || p.Name.Length>200))
            throw new InvalidDataException("ページは1～1000件、名前は1～200文字で指定してください。");
        if(CommonPaper is not null) foreach(var page in Pages.Where(p=>p.UseCommonPaper)) CopyPaper(CommonPaper,page.Canvas);
    }
    public static void CopyPaper(SceneObject source,SceneObject target)
    {
        target.AutoSize=source.AutoSize;target.Width=source.Width;target.Height=source.Height;
        target.CanvasUnit=source.CanvasUnit;target.Dpi=source.Dpi;target.Background=source.Background;
        target.Padding=source.Padding;target.X=source.X;target.Y=source.Y;
    }
    public void EnsureCommonPaper()
    {
        if(CommonPaper is not null) return;
        CommonPaper=new(){Kind=ObjectKind.Canvas};CopyPaper(Canvas,CommonPaper);ActivePage.UseCommonPaper=true;
    }
    public void UpdateCommonPaper(SceneObject paper)
    {
        // Resizing the paper is not a scale operation on its contents. Preserve
        // canvas-relative layouts, including those passed through organizing groups.
        var placements=All().Where(n=>ObjectLayoutActive(n) && n.PartOwnerId is null && PageFor(n)?.UseCommonPaper==true)
            .Where(n=> {var p=Parent(n);while(p is {IsOrganizer:true}) p=Parent(p);return p?.Kind==ObjectKind.Canvas;})
            .ToDictionary(n=>n,EffectiveLocalMatrix);
        CommonPaper=paper;NormalizePages();
        foreach(var (node,matrix) in placements)
        {
            if(matrix==EffectiveLocalMatrix(node)) continue;
            var linear=matrix;linear.OffsetX=linear.OffsetY=0;linear.Rotate(-node.Angle);
            node.PreservedTransform=new(){M11=linear.M11,M12=linear.M12,M21=linear.M21,M22=linear.M22};
            node.LayoutSizing="固定";node.LayoutRegion="親の外側";node.LayoutAnchor="左上";node.X=node.Y=0;
            var origin=EffectiveLocalMatrix(node);node.X=matrix.OffsetX-origin.OffsetX;node.Y=matrix.OffsetY-origin.OffsetY;
        }
    }
    public ScenePage AddPage(bool duplicate=false)
    {
        EnsureCommonPaper();var source=ActivePage;
        var page=new ScenePage {Name=duplicate?(source.Name.Length>180?source.Name[..180]:source.Name)+" のコピー":"ページ",UseCommonPaper=duplicate?source.UseCommonPaper:true};
        if(duplicate)
        {
            page.Canvas=LibraryPart.Clone(source.Canvas);

        }
        else CopyPaper(CommonPaper!,page.Canvas);
        Pages.Insert(Pages.IndexOf(source)+1,page);ActivePageId=page.Id;
        if(duplicate)
        {
            ResolveParts();
            var map=Walk(source.Canvas).Zip(Walk(page.Canvas)).ToDictionary(pair=>pair.First.Id,pair=>pair.Second.Id);
            foreach(var preset in VisibilityPresets) foreach(var id in preset.HiddenIds.ToArray()) if(map.TryGetValue(id,out var copy)) preset.HiddenIds.Add(copy);
        }
        return page;
    }
    public void DeletePage(string id)
    {
        if(Pages.Count==1) throw new InvalidOperationException("最後の1ページは削除できません。");
        int index=Pages.FindIndex(p=>p.Id==id);if(index<0) return;
        Pages.RemoveAt(index);if(activePageId==id) activePageId=Pages[Math.Min(index,Pages.Count-1)].Id;
        ValidateVisibilityPresets();
    }
    public void MovePage(string id,int index)
    {
        var page=Pages.First(p=>p.Id==id);Pages.Remove(page);Pages.Insert(Math.Clamp(index,0,Pages.Count),page);
    }
    public SceneDocument ForPage(string id)
    {
        var page=Pages.FirstOrDefault(p=>p.Id==id)??throw new InvalidOperationException("ページが見つかりません。");
        // Export only needs this page's objects; avoid cloning an entire booklet
        // once for every page, especially when images are embedded.
        var view=new SceneDocument {Pages=[page],ActivePageId=id,CommonPaper=CommonPaper,
            Parts=Parts,PdfExport=PdfExport,TextRules=TextRules,VisibilityPresets=VisibilityPresets};
        return Restore(view.Snapshot());
    }
    public IReadOnlyList<string> PageRange(string range)
    {
        var numbers=new HashSet<int>();
        foreach(var token in range.Split(',',StringSplitOptions.TrimEntries))
        {
            var ends=token.Split('-',StringSplitOptions.TrimEntries);
            if(ends.Length is <1 or >2 || !int.TryParse(ends[0],out int first) || !int.TryParse(ends[^1],out int last) || first<1 || last<first || last>Pages.Count)
                throw new InvalidOperationException("ページ範囲を「1-3,5」の形式で指定してください。");
            for(int i=first;i<=last;i++) numbers.Add(i);
        }
        return Pages.Where((p,i)=>numbers.Contains(i+1)).Select(p=>p.Id).ToList();
    }
}
