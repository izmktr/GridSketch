using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;
using GridSketch;

internal static class ShortcutFocusChecks
{
    public static void Run(MainWindow window)
    {
        const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
        object? Get(string name) => typeof(MainWindow).GetField(name, flags)!.GetValue(window);
        void Set(string name, object value) => typeof(MainWindow).GetField(name, flags)!.SetValue(window, value);
        object? Call(string name, params object[] args) => typeof(MainWindow).GetMethod(name, flags)!.Invoke(window, args);
        void Check(bool ok, string message) { if (!ok) throw new Exception(message); }
        void Pump()
        {
            var frame = new DispatcherFrame();
            window.Dispatcher.BeginInvoke(DispatcherPriority.Background, new Action(() => frame.Continue = false));
            Dispatcher.PushFrame(frame);
        }
        var doc = new SceneDocument(); var grid = SceneDocument.CreateGrid("入力確認"); doc.Canvas.Children.Add(grid);
        var text = grid.Children.First(n => n.Kind == ObjectKind.GridText);
        Call("AddProjectTab", doc, null!); Set("selectedId", text.Id); Call("RefreshAll");
        Pump(); Call("SelectTextCell", new CellPosition(0, 0));
        var input = (TextBox)window.FindName("GridInput");
        var surface = (SceneSurface)window.FindName("Surface");
        input.AppendText("a"); Pump(); input.AppendText("b"); Pump();
        Check(text.Glyphs.Count == 2 && input.IsKeyboardFocused, "Two separate grid keystrokes must be committed");
        var cell = surface.ActiveCell;
        void History(string action, int count)
        {
            Call(action); Call("FocusGridInput"); Pump();
            Check(surface.ActiveCell == cell && input.IsKeyboardFocused
                && (bool)typeof(MainWindow).GetProperty("CanTypeInGrid", flags)!.GetValue(window)!,
                "Rebuilding layers after history must retain the input cell and focus");
            Check(((SceneDocument)Get("document")!).Find(text.Id)!.Glyphs.Count == count, "Consecutive history failed: " + action);
        }
        History("Undo", 1); History("Undo", 0); History("Redo", 1); History("Redo", 2);
        input.AppendText("c"); Pump();
        Check(((SceneDocument)Get("document")!).Find(text.Id)!.Glyphs.Count == 3, "Typing must continue after undo/redo without a click");

        // Observe file command routing without opening native dialogs or writing files.
        // A child control deliberately swallows these commands to reproduce competing bindings.
        foreach (var (key, command) in new[] { (Key.S, ApplicationCommands.Save), (Key.O, ApplicationCommands.Open), (Key.N, ApplicationCommands.New) })
        {
            int invoked = 0;
            var binding = new CommandBinding(command, (_, e) => { invoked++; e.Handled = true; }, (_, e) => { e.CanExecute = true; e.Handled = true; });
            var blocker = new CommandBinding(command, (_, e) => e.Handled = true, (_, e) => { e.CanExecute = false; e.Handled = true; });
            window.CommandBindings.Insert(0, binding); input.CommandBindings.Add(blocker);
            try
            {
                Check((bool)Call("HandleEditorShortcut", key, ModifierKeys.Control, true)! && invoked == 1,
                    "File shortcuts must reach the window while grid input has focus: " + key);
                ((ScrollViewer)window.FindName("Viewport")).Focus();
                Check((bool)Call("HandleEditorShortcut", key, ModifierKeys.Control, false)! && invoked == 2,
                    "File shortcuts must work outside text input: " + key);
                Call("FocusGridInput");
            }
            finally { window.CommandBindings.Remove(binding); input.CommandBindings.Remove(blocker); }
        }
        ((ScrollViewer)window.FindName("Viewport")).Focus();
        Console.WriteLine("PASS: Repeated grid undo/redo retains cell and focus; typing resumes; file shortcuts bypass child command bindings");
    }
}
