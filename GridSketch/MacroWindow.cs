using Microsoft.Win32;
using System.Collections.ObjectModel;
using System.Globalization;
using System.IO;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;

namespace GridSketch;

public sealed record MacroContext(SceneDocument Document,string Name,string[] Selection,string? GridId,CellPosition? First,CellPosition? Last);

public sealed class MacroWindow : Window
{
    private readonly Func<MacroContext?> context;
    private readonly Action<string,Dictionary<string,JsonElement>> saveInputs;
    private readonly Action<MacroTarget> navigate;
    private readonly Action prepare;
    private readonly TextBlock fileLabel=new(){Text="マクロファイルを選択してください。",TextWrapping=TextWrapping.Wrap};
    private readonly TextBlock description=new(){TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,6,0,6)};
    private readonly TextBlock status=new(){Text="待機中",TextWrapping=TextWrapping.Wrap};
    private readonly TextBlock stale=new(){Text="編集前のデータに対する結果です。再実行してください。",Foreground=System.Windows.Media.Brushes.DarkOrange,Visibility=Visibility.Collapsed,TextWrapping=TextWrapping.Wrap};
    private readonly StackPanel inputs=new();
    private readonly Button run=new(){Content="実行",IsEnabled=false};
    private readonly Button stop=new(){Content="停止",IsEnabled=false};
    private readonly Button choose=new(){Content="ファイルを選択…"};
    private readonly ObservableCollection<MacroMessage> messages=[];
    private readonly Dictionary<string,Func<JsonElement>> readers=[];
    private readonly DispatcherTimer timer=new(){Interval=TimeSpan.FromSeconds(1)};
    private CancellationTokenSource? cancellation;
    private string? filePath,source,before;
    private MacroDefinition? definition;
    private bool closed;

    public MacroWindow(Func<MacroContext?> context,Action<string,Dictionary<string,JsonElement>> saveInputs,Action<MacroTarget> navigate,Action? prepare=null)
    {
        this.context=context;this.saveInputs=saveInputs;this.navigate=navigate;this.prepare=prepare??(()=>{});
        Title="マクロ実行結果";Width=780;Height=680;MinWidth=540;MinHeight=450;WindowStartupLocation=WindowStartupLocation.CenterOwner;
        var root=new DockPanel {Margin=new Thickness(12)};Content=root;
        var top=new StackPanel();DockPanel.SetDock(top,Dock.Top);root.Children.Add(top);
        var actions=new WrapPanel();actions.Children.Add(choose);actions.Children.Add(run);actions.Children.Add(stop);
        var copy=new Button {Content="ログをコピー"};copy.Click+=(_,_)=>Guard(()=>Clipboard.SetText(string.Join(Environment.NewLine,messages)));actions.Children.Add(copy);
        var clear=new Button {Content="クリア"};clear.Click+=(_,_)=>{if(cancellation is null){messages.Clear();before=null;stale.Visibility=Visibility.Collapsed;status.Text="待機中";}};actions.Children.Add(clear);
        top.Children.Add(actions);top.Children.Add(fileLabel);top.Children.Add(description);
        var inputScroll=new ScrollViewer {Content=inputs,MaxHeight=240,VerticalScrollBarVisibility=ScrollBarVisibility.Auto};
        var inputSection=new Expander {Header="入力の割り当て",Content=inputScroll,IsExpanded=true,Margin=new Thickness(0,4,0,8)};top.Children.Add(inputSection);
        top.Children.Add(status);top.Children.Add(stale);
        top.Children.Add(new TextBlock {Text="対象付きの結果をダブルクリックすると該当箇所へ移動します。",Margin=new Thickness(0,6,0,6),Foreground=System.Windows.Media.Brushes.Gray});
        var list=new ListBox {ItemsSource=messages,HorizontalContentAlignment=HorizontalAlignment.Stretch};
        VirtualizingPanel.SetIsVirtualizing(list,true);ScrollViewer.SetHorizontalScrollBarVisibility(list,ScrollBarVisibility.Disabled);
        var template=new DataTemplate(typeof(MacroMessage));var text=new FrameworkElementFactory(typeof(TextBlock));
        text.SetBinding(TextBlock.TextProperty,new System.Windows.Data.Binding());text.SetValue(TextBlock.TextWrappingProperty,TextWrapping.Wrap);text.SetValue(FrameworkElement.MarginProperty,new Thickness(4));template.VisualTree=text;list.ItemTemplate=template;
        root.Children.Add(list);
        void Jump()
        {
            if(list.SelectedItem is not MacroMessage {Targets.Count:>0} message) return;
            Guard(()=>
            {
                CheckStale();if(stale.Visibility==Visibility.Visible) throw new InvalidOperationException("編集前の結果です。再実行してから対象へ移動してください。");
                if(message.Targets.Count==1) navigate(message.Targets[0]);
                else
                {
                    var menu=new ContextMenu();int i=0;
                    foreach(var target in message.Targets)
                    {var entry=new MenuItem {Header=$"対象 {++i}"+(target.Column is {} c?$"（{c}, {target.Row}）":"")};entry.Click+=(_,_)=>Guard(()=>navigate(target));menu.Items.Add(entry);}
                    menu.IsOpen=true;
                }
            });
        }
        list.MouseDoubleClick+=(_,_)=>Jump();list.KeyDown+=(_,e)=>{if(e.Key==Key.Enter){Jump();e.Handled=true;}};
        choose.Click+=(_,_)=>ChooseFile();run.Click+=async(_,_)=>await RunAsync();stop.Click+=(_,_)=>cancellation?.Cancel();
        timer.Tick+=(_,_)=>CheckStale();timer.Start();
        Closed+=(_,_)=>{closed=true;timer.Stop();cancellation?.Cancel();};
    }
    private void Guard(Action action){try{action();}catch(Exception ex){MessageBox.Show(this,ex.Message,"マクロ",MessageBoxButton.OK,MessageBoxImage.Warning);}}
    public void ChooseFile()
    {
        var dialog=new OpenFileDialog {Filter="JavaScript マクロ (*.js)|*.js",InitialDirectory=Path.Combine(AppContext.BaseDirectory,"Macros")};
        if(dialog.ShowDialog(this)==true) Guard(()=>LoadFile(dialog.FileName));
    }
    public void LoadFile(string path)
    {
        if(cancellation is not null) throw new InvalidOperationException("実行を停止してからファイルを選択してください。");
        if(new FileInfo(path).Length>256*1024) throw new InvalidDataException("マクロは256KB以内にしてください。");
        string code=File.ReadAllText(path);var parsed=MacroDefinition.Parse(code,Path.GetFileName(path));
        filePath=path;source=code;definition=parsed;fileLabel.Text=parsed.Name+" — "+Path.GetFileName(path);fileLabel.ToolTip=path;description.Text=parsed.Description;
        BuildInputs();messages.Clear();before=null;status.Text="待機中";run.IsEnabled=true;stale.Visibility=Visibility.Collapsed;
    }
    private void BuildInputs(Dictionary<string,JsonElement>? draft=null)
    {
        inputs.Children.Clear();readers.Clear();if(definition is null || context() is not {} current) return;
        var saved=draft??current.Document.MacroInputs.GetValueOrDefault(definition.Id)??[];
        foreach(var input in definition.Inputs)
        {
            var value=saved.GetValueOrDefault(input.Key,input.Default??JsonSerializer.SerializeToElement<object?>(null));
            var row=new Grid {Margin=new Thickness(0,2,8,2)};row.ColumnDefinitions.Add(new(){Width=new GridLength(160)});row.ColumnDefinitions.Add(new());
            row.Children.Add(new TextBlock {Text=(input.Label.Length>0?input.Label:input.Key)+(input.Required?" *":""),VerticalAlignment=VerticalAlignment.Center,TextWrapping=TextWrapping.Wrap});
            FrameworkElement editor;
            if(input.IsObject)
            {
                string? id=value.ValueKind==JsonValueKind.String?value.GetString():null;
                var panel=new DockPanel();var remove=new Button {Content="×",ToolTip="割り当てを解除",Padding=new Thickness(6,2,6,2)};DockPanel.SetDock(remove,Dock.Right);panel.Children.Add(remove);
                var button=new Button {HorizontalContentAlignment=HorizontalAlignment.Left,Padding=new Thickness(6,3,6,3)};panel.Children.Add(button);
                void Label(){var doc=context()?.Document;button.Content=id is null?"対象レイヤーを選択…":doc?.Find(id) is {} node?$"{doc.PageFor(node)?.Name} / {node.Name}":"対象が削除されています — 選び直してください";}
                Label();remove.Click+=(_,_)=>{id=null;Label();};
                button.Click+=(_,_)=>Guard(()=>{if(context() is not {} c) return;string? selected=ChooseLayer(c.Document,input,id);if(selected is not null){id=selected;Label();}});
                readers[input.Key]=()=>JsonSerializer.SerializeToElement(id);editor=panel;
            }
            else if(input.Type=="boolean")
            {var check=new CheckBox {IsChecked=value.ValueKind==JsonValueKind.True,VerticalAlignment=VerticalAlignment.Center};editor=check;readers[input.Key]=()=>JsonSerializer.SerializeToElement(check.IsChecked==true);}
            else if(input.Type=="choice")
            {var combo=new ComboBox {ItemsSource=input.Choices,SelectedItem=value.ValueKind==JsonValueKind.String?value.GetString():null};editor=combo;readers[input.Key]=()=>JsonSerializer.SerializeToElement(combo.SelectedItem as string);}
            else
            {
                var text=new TextBox {Text=value.ValueKind==JsonValueKind.String?value.GetString():value.ValueKind==JsonValueKind.Number?value.GetRawText():"",MaxLength=4000};editor=text;
                readers[input.Key]=()=>input.Type=="integer"?(string.IsNullOrWhiteSpace(text.Text)?JsonSerializer.SerializeToElement<object?>(null):JsonSerializer.SerializeToElement(int.Parse(text.Text,CultureInfo.CurrentCulture))):JsonSerializer.SerializeToElement(text.Text);
            }
            Grid.SetColumn(editor,1);row.Children.Add(editor);inputs.Children.Add(row);
        }
        if(definition.Inputs.Count==0) inputs.Children.Add(new TextBlock {Text="入力項目なし。選択中のレイヤー・マスは実行開始時に取得します。",TextWrapping=TextWrapping.Wrap});
    }
    private string? ChooseLayer(SceneDocument document,MacroInput input,string? selected)
    {
        string? result=null;var dialog=new Window {Title=input.Label.Length>0?input.Label:"対象レイヤー",Owner=this,Width=460,Height=540,WindowStartupLocation=WindowStartupLocation.CenterOwner};
        var root=new DockPanel {Margin=new Thickness(12)};dialog.Content=root;var tree=new TreeView();
        var buttons=new StackPanel {Orientation=Orientation.Horizontal,HorizontalAlignment=HorizontalAlignment.Right};DockPanel.SetDock(buttons,Dock.Bottom);root.Children.Add(buttons);
        var ok=new Button {Content="選択",IsDefault=true,IsEnabled=false};var cancel=new Button {Content="キャンセル",IsCancel=true};buttons.Children.Add(ok);buttons.Children.Add(cancel);root.Children.Add(tree);
        TreeViewItem Item(SceneObject node)
        {
            var item=new TreeViewItem {Header=node.Label,Tag=node,IsExpanded=true,Foreground=input.Accepts(node)?System.Windows.Media.Brushes.Black:System.Windows.Media.Brushes.Gray};
            foreach(var child in node.Children) item.Items.Add(Item(child));if(node.Id==selected) item.IsSelected=true;return item;
        }
        foreach(var page in document.Pages){var item=Item(page.Canvas);item.Header=page.Name+" / "+page.Canvas.Name;tree.Items.Add(item);}
        ok.IsEnabled=tree.SelectedItem is TreeViewItem {Tag:SceneObject initial} && input.Accepts(initial);
        tree.SelectedItemChanged+=(_,_)=>ok.IsEnabled=tree.SelectedItem is TreeViewItem {Tag:SceneObject node} && input.Accepts(node);
        ok.Click+=(_,_)=>{if(tree.SelectedItem is TreeViewItem {Tag:SceneObject node} && input.Accepts(node)){result=node.Id;dialog.DialogResult=true;}};
        dialog.ShowDialog();return result;
    }
    private void CheckStale()
    {
        if(before is null) return;
        var current=context();stale.Visibility=current is null || !current.Document.MatchesContent(before)?Visibility.Visible:Visibility.Collapsed;
    }
    public Task RunAsync()=>Dispatcher.InvokeAsync(RunCoreAsync).Task.Unwrap();
    private async Task RunCoreAsync()
    {
        if(closed || cancellation is not null || definition is null || filePath is null) return;
        try
        {
            prepare();
            if(context() is not {} current) throw new InvalidOperationException("対象のプロジェクトは閉じられています。");
            // Reread every time so an external editor can be used between runs.
            if(new FileInfo(filePath).Length>256*1024) throw new InvalidDataException("マクロは256KB以内にしてください。");
            string code=File.ReadAllText(filePath);
            if(code!=source)
            {
                var draft=readers.ToDictionary(p=>p.Key,p=>p.Value());var parsed=MacroDefinition.Parse(code,Path.GetFileName(filePath));
                if(parsed.Id!=definition.Id) draft.Clear();definition=parsed;source=code;description.Text=parsed.Description;fileLabel.Text=parsed.Name+" — "+Path.GetFileName(filePath);
                BuildInputs(draft);status.Text="ファイルの変更を読み込みました。入力を確認して、もう一度実行してください。";return;
            }
            var values=definition.ValidateInputs(current.Document,readers.ToDictionary(p=>p.Key,p=>p.Value()));
            if(values.Count>0) saveInputs(definition.Id,values);
            current=context()??throw new InvalidOperationException("対象のプロジェクトは閉じられています。");
            before=current.Document.Snapshot();messages.Clear();stale.Visibility=Visibility.Collapsed;status.Text="実行中…";
            var request=new MacroRequest {Code=code,FileName=Path.GetFileName(filePath),Data=MacroSnapshot.Create(current.Document,current.Name,current.Selection,current.GridId,current.First,current.Last,definition,values)};
            cancellation=new();run.IsEnabled=choose.IsEnabled=inputs.IsEnabled=false;stop.IsEnabled=true;
            await MacroProcess.RunAsync(request,message=>
            {
                if(closed) return;
                if(message.Kind=="progress") status.Text=message.Message;
                else {messages.Add(message);if(message.Kind is "done" or "failed" or "cancelled") status.Text=message.ToString();}
            },cancellation.Token);
        }
        catch(Exception ex){if(!closed){status.Text="実行できませんでした。";messages.Add(new(){Kind="failed",Message=ex.Message});}}
        finally
        {
            cancellation?.Dispose();cancellation=null;
            if(!closed){run.IsEnabled=definition is not null;choose.IsEnabled=inputs.IsEnabled=true;stop.IsEnabled=false;CheckStale();}
        }
    }
}
