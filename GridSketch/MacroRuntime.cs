using System.Diagnostics;
using System.IO;
using System.Text;
using System.Text.Json;
using Jint;

namespace GridSketch;

public sealed class MacroRequest
{
    public string Code {get;set;} = "";
    public string FileName {get;set;} = "macro.js";
    public JsonElement Data {get;set;}
}
public sealed class MacroTarget
{
    public string? Id {get;set;}
    public string? ObjectId {get;set;}
    public string? GridId {get;set;}
    public int? Column {get;set;}
    public int? Row {get;set;}
    public bool? Vertical {get;set;}
    public int Diagonal {get;set;}
}
public sealed class MacroMessage
{
    public string Kind {get;set;} = "log";
    public string Message {get;set;} = "";
    public List<MacroTarget> Targets {get;set;} = [];
    public override string ToString()=> $"[{Kind switch {"log"=>"ログ","info"=>"情報","warning"=>"警告","error"=>"検証エラー","failed"=>"実行エラー","done"=>"完了","cancelled"=>"停止","progress"=>"進捗",_=>Kind}}] {Message}";
}

public static class MacroRuntime
{
    public static void Run(MacroRequest request,Action<MacroMessage> output,CancellationToken cancellation=default)
    {
        int emitted=0,errors=0,warnings=0;long outputSize=0;
        var clock=Stopwatch.StartNew();
        try
        {
            MacroDefinition.Parse(request.Code,request.FileName);
            using var engine=new Engine(options=>
            {
                options.Strict().LimitRecursion(128).MaxStatements(2_000_000).LimitMemory(128*1024*1024)
                    .TimeoutInterval(TimeSpan.FromSeconds(15)).CancellationToken(cancellation);
                options.Constraints.RegexTimeout=TimeSpan.FromMilliseconds(250);
                options.Interop.AllowGetType=false;
            });
            void Emit(string json)
            {
                cancellation.ThrowIfCancellationRequested();
                if(++emitted>2000 || (outputSize+=json.Length)>4*1024*1024) throw new InvalidOperationException("ログ・結果の上限を超えました（2000件／4MB）。");
                var message=JsonSerializer.Deserialize<MacroMessage>(json,MacroDefinition.Json)??throw new InvalidDataException("結果が不正です。");
                if(message.Kind=="error") errors++;if(message.Kind=="warning") warnings++;
                output(message);
            }
            using var stream=typeof(MacroRuntime).Assembly.GetManifestResourceStream("GridSketch.MacroApi.js")!;
            using var reader=new StreamReader(stream);
            var factory=engine.Evaluate(reader.ReadToEnd(),"GridSketch API");
            var gs=engine.Invoke(factory,request.Data.GetRawText(),new Action<string>(Emit));
            // The host delegate exists only inside the API closure. No application objects,
            // CLR access, module loader, file/network APIs or UI references are exposed.
            engine.Execute(request.Code,request.FileName,new ScriptParsingOptions {AllowReturnOutsideFunction=false,RegexTimeout=TimeSpan.FromMilliseconds(250)});
            var program=engine.Evaluate("(function(gs) {\nif (typeof main !== 'function') throw new Error('main(gs) 関数がありません。');"+
                "\nconst result = main(gs); if(result && typeof result.then === 'function') throw new Error('非同期のmainは未対応です。');\n})",request.FileName);
            engine.Invoke(program,gs);
            cancellation.ThrowIfCancellationRequested();
            output(new(){Kind="done",Message=$"実行完了：検証エラー {errors}件、警告 {warnings}件（{clock.Elapsed.TotalSeconds:F2}秒）。出力した検証結果を確認してください。"});
        }
        catch(Exception ex)
        {
            string message=ex.Message.Length>4000?ex.Message[..4000]:ex.Message;
            output(new(){Kind=cancellation.IsCancellationRequested?"cancelled":"failed",Message=cancellation.IsCancellationRequested?"実行を停止しました。":message});
        }
    }
    public static void Worker()
    {
        Console.InputEncoding=Encoding.UTF8;Console.OutputEncoding=new UTF8Encoding(false);
        try
        {
            var text=new StringBuilder();var buffer=new char[8192];int length;
            while((length=Console.In.Read(buffer,0,buffer.Length))>0)
            {if(text.Length+length>32*1024*1024) throw new InvalidDataException("入力データが32MBを超えています。");text.Append(buffer,0,length);}
            var request=JsonSerializer.Deserialize<MacroRequest>(text.ToString(),MacroDefinition.Json)??throw new InvalidDataException("入力データがありません。");
            Run(request,message=>{Console.WriteLine(JsonSerializer.Serialize(message,MacroDefinition.Json));Console.Out.Flush();});
        }
        catch(Exception ex) {Console.WriteLine(JsonSerializer.Serialize(new MacroMessage {Kind="failed",Message=ex.Message},MacroDefinition.Json));}
    }
}

public static class MacroProcess
{
    public static async Task RunAsync(MacroRequest request,Action<MacroMessage> output,CancellationToken cancellation,TimeSpan? timeout=null)
    {
        string payload=JsonSerializer.Serialize(request,MacroDefinition.Json);
        if(payload.Length>32*1024*1024) throw new InvalidDataException("マクロに渡すデータが32MBを超えています。");
        var start=new ProcessStartInfo(Path.Combine(AppContext.BaseDirectory,"GridSketch.exe"))
        {UseShellExecute=false,CreateNoWindow=true,WindowStyle=ProcessWindowStyle.Hidden,RedirectStandardInput=true,RedirectStandardOutput=true,RedirectStandardError=true,
            StandardInputEncoding=new UTF8Encoding(false),StandardOutputEncoding=Encoding.UTF8,StandardErrorEncoding=Encoding.UTF8};
        start.ArgumentList.Add("--macro-worker");
        using var process=new Process {StartInfo=start};
        using var deadline=new CancellationTokenSource(timeout??TimeSpan.FromSeconds(20));
        using var linked=CancellationTokenSource.CreateLinkedTokenSource(cancellation,deadline.Token);
        bool terminal=false;
        try
        {
            cancellation.ThrowIfCancellationRequested();process.Start();
            // Kill is also effective while the interpreter is inside a native operation.
            using var registration=linked.Token.Register(()=>{try{if(!process.HasExited) process.Kill(true);}catch(InvalidOperationException){}catch(System.ComponentModel.Win32Exception){}});
            var stderr=process.StandardError.ReadToEndAsync(linked.Token);
            await process.StandardInput.WriteAsync(payload.AsMemory(),linked.Token);process.StandardInput.Close();
            while(await process.StandardOutput.ReadLineAsync(linked.Token) is {} line)
            {
                var message=JsonSerializer.Deserialize<MacroMessage>(line,MacroDefinition.Json)??throw new InvalidDataException("実行結果が不正です。");
                terminal|=message.Kind is "done" or "failed" or "cancelled";output(message);
            }
            await process.WaitForExitAsync(linked.Token);await stderr;
            linked.Token.ThrowIfCancellationRequested();
            if(!terminal) output(new(){Kind="failed",Message="マクロ実行プロセスが終了しました。処理は完了していません。"});
        }
        catch(Exception ex) when(ex is OperationCanceledException || linked.IsCancellationRequested)
        {output(new(){Kind=cancellation.IsCancellationRequested?"cancelled":"failed",Message=cancellation.IsCancellationRequested?"実行を停止しました。":"実行時間の上限を超えたため停止しました。処理は完了していません。"});}
        catch(Exception ex)
        {output(new(){Kind="failed",Message="マクロの実行プロセスでエラーが発生しました。"+ex.Message});}
        finally
        {
            try{if(!process.HasExited) {process.Kill(true);await process.WaitForExitAsync();}}catch(InvalidOperationException){}catch(System.ComponentModel.Win32Exception){}
        }
    }
}
