using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace GridSketch;

public sealed class MacroInput
{
    public string Key { get; set; } = "";
    public string Label { get; set; } = "";
    public string Type { get; set; } = "object";
    public bool Required { get; set; } = true;
    public string? Grid { get; set; }
    public JsonElement? Default { get; set; }
    public string[] Choices { get; set; } = [];
    public int Min { get; set; } = -1000000;
    public int Max { get; set; } = 1000000;
    public bool IsObject => Type is "object" or "grid" or "textLayer" or "cellSwitch" or "edgeSwitch" or "fill" or "border";
    public bool Accepts(SceneObject node)=>Type switch
    {
        "object"=>true,"grid"=>node.Kind==ObjectKind.Grid,"textLayer"=>node.Kind==ObjectKind.GridText,
        "cellSwitch"=>node.Kind==ObjectKind.CellSelection,"edgeSwitch"=>node.Kind==ObjectKind.EdgeSelection,
        "fill"=>node.Kind==ObjectKind.Fill,"border"=>node.Kind==ObjectKind.Border,_=>false
    };
}

public sealed class MacroDefinition
{
    public string Id { get; set; } = "";
    public string Name { get; set; } = "";
    public string Description { get; set; } = "";
    public int ApiVersion { get; set; } = 1;
    public List<MacroInput> Inputs { get; set; } = [];
    public static readonly JsonSerializerOptions Json = new() {PropertyNamingPolicy=JsonNamingPolicy.CamelCase,PropertyNameCaseInsensitive=true};
    public static MacroDefinition Parse(string code,string fileName)
    {
        if(code.Length>256*1024) throw new InvalidDataException("マクロは256KB以内にしてください。");
        var match=Regex.Match(code,@"\A\s*/\*\s*@gridsketch\s+(.*?)\*/",RegexOptions.Singleline,TimeSpan.FromSeconds(1));
        var definition=match.Success?JsonSerializer.Deserialize<MacroDefinition>(match.Groups[1].Value,Json)??throw new InvalidDataException("マクロ定義が空です。"):new();
        if(string.IsNullOrWhiteSpace(definition.Id)) definition.Id="script-"+Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(code)));
        if(string.IsNullOrWhiteSpace(definition.Name)) definition.Name=Path.GetFileNameWithoutExtension(fileName);
        if(definition.ApiVersion!=1 || definition.Id.Length>128 || definition.Name.Length>200 || definition.Description is null || definition.Description.Length>4000 || definition.Inputs is null || definition.Inputs.Count>32)
            throw new InvalidDataException("未対応のAPIバージョン、またはマクロ定義が不正です。");
        var keys=new HashSet<string>(StringComparer.Ordinal);
        foreach(var input in definition.Inputs)
        {
            if(input is null || input.Key is null || !Regex.IsMatch(input.Key,@"^[A-Za-z][A-Za-z0-9_]{0,63}$") || !keys.Add(input.Key) || input.Label is null || input.Label.Length>200 ||
               !new[]{"object","grid","textLayer","cellSwitch","edgeSwitch","fill","border","integer","boolean","string","choice"}.Contains(input.Type) ||
               input.Choices is null || input.Choices.Length>100 || input.Choices.Any(c=>c is null || c.Length>200) || input.Min>input.Max)
                throw new InvalidDataException("マクロの入力定義が不正です。");
            if(input.Type=="choice" && input.Choices.Length==0) throw new InvalidDataException("選択肢がありません。");
        }
        foreach(var input in definition.Inputs.Where(i=>i.Grid is not null))
            if(!input.IsObject || !definition.Inputs.Any(i=>i.Key==input.Grid && i.Type=="grid")) throw new InvalidDataException("所属グリッドの入力定義がありません。");
        return definition;
    }
    public Dictionary<string,JsonElement> ValidateInputs(SceneDocument document,IReadOnlyDictionary<string,JsonElement> values)
    {
        var result=new Dictionary<string,JsonElement>();
        foreach(var input in Inputs)
        {
            var value=values.TryGetValue(input.Key,out var assigned)?assigned:input.Default??JsonSerializer.SerializeToElement<object?>(null);
            string label=string.IsNullOrEmpty(input.Label)?input.Key:input.Label;
            if(value.ValueKind is JsonValueKind.Null or JsonValueKind.Undefined)
            {if(input.Required) throw new InvalidDataException(label+"を指定してください。");result[input.Key]=JsonSerializer.SerializeToElement<object?>(null);continue;}
            bool valid=input.IsObject?value.ValueKind==JsonValueKind.String && document.Find(value.GetString()) is {} node && input.Accepts(node):input.Type switch
            {
                "integer"=>value.TryGetInt32Safe(out var number) && number>=input.Min && number<=input.Max,
                "boolean"=>value.ValueKind is JsonValueKind.True or JsonValueKind.False,
                "string"=>value.ValueKind==JsonValueKind.String && value.GetString()!.Length<=4000,
                "choice"=>value.ValueKind==JsonValueKind.String && input.Choices.Contains(value.GetString()),_=>false
            };
            if(!valid) throw new InvalidDataException(label+"の値または対象レイヤーが不正です。割り当てを確認してください。");
            result[input.Key]=value.Clone();
        }
        foreach(var input in Inputs.Where(i=>i.Grid is not null))
            if(result[input.Key].ValueKind==JsonValueKind.String && (result[input.Grid!].ValueKind!=JsonValueKind.String || document.GridFor(document.Find(result[input.Key].GetString())!)?.Id!=result[input.Grid!].GetString()))
                throw new InvalidDataException((input.Label.Length>0?input.Label:input.Key)+"の所属グリッドが一致しません。");
        return result;
    }
}

internal static class MacroJsonExtensions
{
    public static bool TryGetInt32Safe(this JsonElement value,out int number) {number=0;return value.ValueKind==JsonValueKind.Number && value.TryGetInt32(out number);}
}

public sealed partial class SceneDocument
{
    // IDs and primitive values only. Script code and local file paths are not embedded.
    public Dictionary<string,Dictionary<string,JsonElement>> MacroInputs {get;set;} = [];
    private void ValidateMacroInputs()
    {
        if(MacroInputs is null || MacroInputs.Count>128 || MacroInputs.Any(p=>p.Key.Length>128 || p.Value is null || p.Value.Count>32 || p.Value.Any(v=>v.Key.Length>64 || v.Value.GetRawText().Length>16000 || v.Value.ValueKind is JsonValueKind.Array or JsonValueKind.Object)))
            throw new InvalidDataException("マクロの入力設定が不正です。");
    }
}
