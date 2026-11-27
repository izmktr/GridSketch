using System.IO;
using System.Reflection;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using GridSketch;

internal static class MacroChecks
{
    public static void Run(MainWindow main,string directory)
    {
        void Check(bool ok,string message){if(!ok)throw new Exception(message);Console.WriteLine("PASS: "+message);}
        var document=new SceneDocument();var grid=SceneDocument.CreateGrid("盤面",3,2,40);document.Canvas.Children.Add(grid);
        var text=new SceneObject {Kind=ObjectKind.GridText,Name="答え",Visible=false,Glyphs=[new(){Column=0,Row=0,Text="12",InCellText=true},new(){Column=1,Row=0,Text="12",InCellText=true}]};grid.Children.Add(text);
        var selector=new SceneObject {Kind=ObjectKind.CellSelection,Name="切り替え",States=[new(){Id="state-a",Name="グー"}],StateCells=[new(){Column=2,Row=1,StateId="state-a"}]};grid.Children.Add(selector);
        var center=new SceneObject {Kind=ObjectKind.Border,ConnectCellCenters=true,Pattern="個別",Edges=[new(0,0,false)]};grid.Children.Add(center);
        var second=document.AddPage();document.ActivePageId=document.Pages[0].Id;
        MacroRequest Request(string code,Dictionary<string,JsonElement>? values=null)
        {
            var definition=MacroDefinition.Parse(code,"test.js");var inputs=definition.ValidateInputs(document,values??[]);
            return new(){Code=code,FileName="test.js",Data=MacroSnapshot.Create(document,"試験",[text.Id,selector.Id],grid.Id,new(0,0),new(1,0),definition,inputs)};
        }
        List<MacroMessage> Run(string code,Dictionary<string,JsonElement>? values=null)
        {var result=new List<MacroMessage>();MacroRuntime.Run(Request(code,values),result.Add);return result;}
        const string assertions="""
            function main(gs) {
                function assert(ok, name) { if (!ok) throw new Error(name); }
                const selected = gs.selection.layers();
                assert(selected.length === 2, 'multiple layers');
                const text = selected[0], grid = gs.objects.gridOf(text);
                assert(!text.effectiveVisible, 'hidden included');
                assert(gs.text.get(text, 1, 1) === '12', 'multi-character cell');
                assert(gs.text.get(text, 3, 2) === '', 'empty cell');
                assert(gs.cells.all(grid).length === 6 && gs.selection.cells().length === 2, 'cells');
                assert(gs.states.cells(selected[1], 'state-a')[0].column === 3, 'stable state id');
                assert(gs.edges.all(gs.objects.find({kind:'centerBorder'})[0])[0].b.column === 2, 'center link');
                assert(gs.pages.all().length === 2 && gs.pages.current().id === text.pageId, 'pages');
                assert(gs.objects.parent(text).id === grid.id, 'parent');
                assert(gs.objects.find({under:grid}).some(o => o.id === text.id), 'descendants');
                let frozen = false;try { text.name = 'changed'; } catch(e) { frozen = true; }
                assert(frozen && Object.isFrozen(text.glyphs), 'immutable snapshot');
                assert(typeof System === 'undefined' && typeof importNamespace === 'undefined' && typeof require === 'undefined' && typeof process === 'undefined', 'no host APIs');
                assert(typeof gs.log.GetType === 'undefined' && typeof __emit === 'undefined', 'no CLR delegate');
                let invalid = false;try {gs.text.get(text, 0, 1);}catch(e){invalid=true;}assert(invalid,'invalid coordinate');
                gs.log('日本語のログ');
                gs.report.error('重複', {targets:[{...gs.cells.at(grid, 2, 1),objectId:text.id}]});
            }
            """;
        string before=document.Snapshot();var results=Run(assertions);
        Check(results.Last().Kind=="done", "Macro snapshot, frozen data, pages, multi-selection, cells, states, links and restricted host access: "+results.Last().Message);
        Check(results.Any(m=>m.Kind=="error" && m.Targets[0].Column==2) && document.Snapshot()==before,"Structured targets and read-only execution preserve project");
        Check(Run("return; function main(gs){}").Last().Kind=="failed","Top-level return cannot bypass the entry point");
        Check(Run("function other(){}").Last().Kind=="failed","Missing main is an execution error");
        Check(Run("function main( {").Last().Kind=="failed","Syntax errors do not report completion");
        Check(Run("function main(gs){throw new Error('失敗');}").Last().Kind=="failed","Runtime exceptions are separate from validation errors");
        Check(Run("async function main(gs){}").Last().Kind=="failed","Async entry points are rejected");
        Check(Run("function main(gs){for(let i=0;i<2100;i++)gs.log(i);}").Last().Kind=="failed","Log flooding is bounded");
        string sample=File.ReadAllText(Path.Combine(AppContext.BaseDirectory,"Macros","check-grid-text.js"));
        var values=new Dictionary<string,JsonElement>{{"answer",JsonSerializer.SerializeToElement(text.Id)},{"checkEmpty",JsonSerializer.SerializeToElement(true)}};
        results=Run(sample,values);Check(results.Count(m=>m.Kind=="error")==1 && results.Count(m=>m.Kind=="warning")==4 && results.Last().Kind=="done","Bundled sample detects actual duplicates and empty cells");
        bool rejected=false;try{Request(sample);}catch(InvalidDataException){rejected=true;}Check(rejected,"Missing required assignment is rejected before running");
        rejected=false;try{Request(sample,new(){{"answer",JsonSerializer.SerializeToElement(grid.Id)}});}catch(InvalidDataException){rejected=true;}Check(rejected,"Wrong input layer type is rejected");
        document.MacroInputs["sample"]=values;var saved=Path.Combine(directory,"macro-inputs.gridsketch");document.Save(saved);
        Check(SceneDocument.Load(saved).MacroInputs["sample"]["answer"].GetString()==text.Id,"Macro input assignments persist in project");
        var workerMessages=new List<MacroMessage>();
        Task.Run(()=>MacroProcess.RunAsync(Request(assertions),workerMessages.Add,CancellationToken.None)).GetAwaiter().GetResult();
        Check(workerMessages.Last().Kind=="done" && workerMessages.Any(m=>m.Message=="日本語のログ"),"Hidden worker transports Japanese logs and structured results");
        using(var cancel=new CancellationTokenSource())
        {
            cancel.CancelAfter(150);workerMessages.Clear();
            Task.Run(()=>MacroProcess.RunAsync(Request("function main(gs){while(true){}}"),workerMessages.Add,cancel.Token)).GetAwaiter().GetResult();
            Check(workerMessages.Last().Kind=="cancelled","Cancellation stops a worker even without checkpoints");
        }
        workerMessages.Clear();Task.Run(()=>MacroProcess.RunAsync(Request("function main(gs){while(true){}}"),workerMessages.Add,CancellationToken.None,TimeSpan.FromMilliseconds(100))).GetAwaiter().GetResult();
        Check(workerMessages.Last().Kind=="failed" && !workerMessages.Any(m=>m.Kind=="done"),"Hard execution deadline never produces a successful result");
        const BindingFlags flags=BindingFlags.Instance|BindingFlags.NonPublic;
        object? Call(string name,params object[] args)=>typeof(MainWindow).GetMethod(name,flags)!.Invoke(main,args);
        Call("AddProjectTab",document,null!);
        Call("NavigateMacroTarget",new MacroTarget {ObjectId=text.Id,GridId=grid.Id,Column=2,Row=1});
        var surface=(SceneSurface)main.FindName("Surface");Check(surface.MacroHighlight.HasValue && surface.Selected?.Id==text.Id,"Result navigation selects and highlights hidden target without changing visibility");
        Check(!text.Visible,"Result navigation does not reveal hidden answers");
        Call("NavigateMacroTarget",new MacroTarget {Id=second.Canvas.Id});
        Check(document.ActivePageId==second.Id,"Result navigation switches pages");document.ActivePageId=document.Pages[0].Id;
        var context=new MacroContext(document,"テスト",[text.Id],grid.Id,new(0,0),null);
        var window=new MacroWindow(()=>context,(id,inputs)=>document.MacroInputs[id]=inputs,_=>{}){Owner=main};window.Show();
        var source=Path.Combine(directory,"macro-ui.js");File.WriteAllText(source,"function main(gs){gs.log('UI 実行');gs.report.info('対象',{targets:gs.selection.layers()});}");window.LoadFile(source);
        void Pump(Task task)
        {
            var frame=new DispatcherFrame();var timer=new DispatcherTimer {Interval=TimeSpan.FromMilliseconds(20)};
            timer.Tick+=(_,_)=>{if(task.IsCompleted)frame.Continue=false;};timer.Start();Dispatcher.PushFrame(frame);timer.Stop();task.GetAwaiter().GetResult();
        }
        Pump(window.RunAsync());
        var uiMessages=(System.Collections.ObjectModel.ObservableCollection<MacroMessage>)typeof(MacroWindow).GetField("messages",flags)!.GetValue(window)!;
        Check(uiMessages.Last().Kind=="done" && uiMessages.Any(m=>m.Message=="UI 実行"),"Macro window executes and displays live output");
        var sampleDefinition=MacroDefinition.Parse(sample,"sample.js");document.MacroInputs[sampleDefinition.Id]=values;
        window.LoadFile(Path.Combine(AppContext.BaseDirectory,"Macros","check-grid-text.js"));Pump(window.RunAsync());
        Check(uiMessages.Last().Kind=="done" && uiMessages.Count(m=>m.Kind=="warning")==4,"Input panel restores project assignments and executes bundled sample");
        text.Glyphs.Add(new(){Column=2,Row=0,Text="3"});typeof(MacroWindow).GetMethod("CheckStale",flags)!.Invoke(window,null);
        Check(((TextBlock)typeof(MacroWindow).GetField("stale",flags)!.GetValue(window)!).Visibility==Visibility.Visible,"Editing the project marks results as stale");
        window.UpdateLayout();var image=new RenderTargetBitmap((int)window.ActualWidth,(int)window.ActualHeight,96,96,PixelFormats.Pbgra32);image.Render(window);
        var png=new PngBitmapEncoder();png.Frames.Add(BitmapFrame.Create(image));using(var output=File.Create(Path.Combine(directory,"macro-window.png")))png.Save(output);
        window.Close();
    }
}
