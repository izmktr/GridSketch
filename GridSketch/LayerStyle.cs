using System.IO;
using System.Text.Json.Serialization;
using System.Windows.Media;

namespace GridSketch;

public sealed class LayerEffect
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public string Kind { get; set; } = "縁取り";
    public bool Enabled { get; set; } = true;
    public string Color { get; set; } = "#FFFFFF";
    public double Width { get; set; } = 2;
    public double Blur { get; set; } = 8;
    public double OffsetX { get; set; } = 4;
    public double OffsetY { get; set; } = 4;
    public static readonly string[] Kinds = ["縁取り", "ドロップシャドウ", "光彩（外側）", "カラーオーバーレイ"];
    public static LayerEffect Create(string kind)=>new() {Kind=kind,Color=kind switch {"ドロップシャドウ"=>"#80000000","光彩（外側）"=>"#FFFFFF","カラーオーバーレイ"=>"#FF0000",_=>"#FFFFFF"}};

}

public sealed class LayerStyle : IJsonOnDeserialized
{
    public List<LayerEffect> Effects { get; set; } = [];
    private bool? legacyEnabled;
    private string legacyColor="#FFFFFF";
    private double legacyWidth=2;
    private LayerEffect? First => Effects.FirstOrDefault(e=>e.Kind=="縁取り");
    // Compatibility accessors also support old published part properties.
    [JsonIgnore] public bool OutlineEnabled
    {
        get=>First?.Enabled??false;
        set {if(First is {} effect) effect.Enabled=value;else if(value) Effects.Add(new(){Id="legacy-outline",Color=legacyColor,Width=legacyWidth});}
    }
    [JsonIgnore] public string OutlineColor {get=>First?.Color??legacyColor;set {legacyColor=value;if(First is {} effect) effect.Color=value;else if(value!="#FFFFFF") Effects.Add(new(){Id="legacy-outline",Enabled=false,Color=value,Width=legacyWidth});} }
    [JsonIgnore] public double OutlineWidth {get=>First?.Width??legacyWidth;set {legacyWidth=value;if(First is {} effect) effect.Width=value;else if(value!=2) Effects.Add(new(){Id="legacy-outline",Enabled=false,Color=legacyColor,Width=value});} }
    [JsonPropertyName("OutlineEnabled"),JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)]
    public bool? LegacyEnabled {get=>null;set {legacyEnabled=value;if(value==true) OutlineEnabled=true;} }
    void IJsonOnDeserialized.OnDeserialized()
    {
        if(Effects is {Count:0} && legacyEnabled==false && (legacyColor!="#FFFFFF" || legacyWidth!=2)) Effects.Add(new(){Id="legacy-outline",Enabled=false,Color=legacyColor,Width=legacyWidth});
    }
    [JsonPropertyName("OutlineColor"),JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)]
    public string? LegacyColor {get=>null;set {if(value is not null) OutlineColor=value;} }
    [JsonPropertyName("OutlineWidth"),JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)]
    public double? LegacyWidth {get=>null;set {if(value is {} width) OutlineWidth=width;} }
    public void Validate()
    {
        if(Effects is null || Effects.Count>32 || Effects.Any(e=>e is null || string.IsNullOrWhiteSpace(e.Id) || e.Id.Length>128) || Effects.Select(e=>e.Id).Distinct().Count()!=Effects.Count)
            throw new InvalidDataException("レイヤースタイルは32件以内で、効果のIDを重複させないでください。");
        foreach(var effect in Effects)
        {
            if(!LayerEffect.Kinds.Contains(effect.Kind) || !double.IsFinite(effect.Width) || effect.Width<0 || effect.Width>64)
                throw new InvalidDataException("縁取りの太さは0～64pxで指定してください。");
            if(!double.IsFinite(effect.Blur) || effect.Blur<0 || effect.Blur>128 ||
               !double.IsFinite(effect.OffsetX) || Math.Abs(effect.OffsetX)>2048 ||
               !double.IsFinite(effect.OffsetY) || Math.Abs(effect.OffsetY)>2048)
                throw new InvalidDataException("ぼかし・広がりは0～128px、影の位置は−2048～2048pxで指定してください。");
            _=(Color)ColorConverter.ConvertFromString(effect.Color);
        }
    }
    public void RestoreFrom(LayerStyle source)
    {
        // Keep controls bound to existing effects after an invalid numeric edit.
        Effects=source.Effects.Select(saved=>
        {
            var effect=Effects.FirstOrDefault(e=>e.Id==saved.Id)??new LayerEffect {Id=saved.Id};
            effect.Kind=saved.Kind;effect.Enabled=saved.Enabled;effect.Color=saved.Color;effect.Width=saved.Width;effect.Blur=saved.Blur;effect.OffsetX=saved.OffsetX;effect.OffsetY=saved.OffsetY;return effect;
        }).ToList();
    }
}
