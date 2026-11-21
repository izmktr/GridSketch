using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using GridSketch;

internal static class AddGridMenuChecks
{
    public static void Run(MainWindow window)
    {
        const BindingFlags flags=BindingFlags.NonPublic|BindingFlags.Instance;
        object? Call(string name,params object[] args)=>typeof(MainWindow).GetMethod(name,flags)!.Invoke(window,args);
        SceneDocument Current()=>(SceneDocument)typeof(MainWindow).GetField("document",flags)!.GetValue(window)!;
        var menu=(MenuItem)window.FindName("AddDocumentMenu");
        var single=menu.Items.OfType<MenuItem>().Single(m=>Equals(m.Tag,"Grid"));
        var presets=menu.Items.OfType<MenuItem>().Single(m=>Equals(m.Header,"プリセット"));
        if(presets.Items.Count!=4 || !Equals(single.Header,"グリッド…")) throw new Exception("Grid menu was not consolidated");
        var scene=new SceneDocument(); Call("AddProjectTab",scene,null!);
        foreach(var item in new[]{single}.Concat(presets.Items.OfType<MenuItem>()))
        {
            Exception? failure=null; var before=Current().Snapshot();
            window.Dispatcher.BeginInvoke(new Action(()=>
            {
                var dialog=window.OwnedWindows.Cast<Window>().Single(w=>w.Title.EndsWith("を追加"));
                try
                {
                    var panel=(StackPanel)((ScrollViewer)dialog.Content).Content;
                    if(panel.Children.OfType<ComboBox>().Any()) throw new Exception("Fixed preset dialog must not ask for a preset again");
                    var fields=panel.Children.OfType<TextBox>().ToArray();
                    if(Equals(item.Tag,"GridPreset:将棋盤") && (fields[0].Text!="9" || fields[1].Text!="9")) throw new Exception("Shogi preset must start at 9x9");
                    panel.Children.OfType<Button>().Single(b=>Equals(b.Content,"作成")).RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
                }
                catch(Exception ex) { failure=ex; dialog.Close(); }
            }));
            Call("AddClick",item,new RoutedEventArgs());
            if(failure is not null) throw failure;
            var grid=Current().Canvas.Children.Single();
            int expected=ReferenceEquals(item,single)?0:Equals(item.Tag,"GridPreset:独立マス")?3:4;
            if(grid.Kind!=ObjectKind.Grid || grid.Children.Count!=expected) throw new Exception("Wrong grid preset children");
            Call("Undo"); if(Current().Snapshot()!=before) throw new Exception("Grid addition must undo in one step");
        }
        Console.WriteLine("PASS: Single empty grid and four grouped presets, fixed preset dialogs, shogi dimensions and addition undo");
    }
}
