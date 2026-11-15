using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using GridSketch;

internal static class PropertyToggleChecks
{
    public static void Run(MainWindow window)
    {
        var flags = BindingFlags.Instance | BindingFlags.NonPublic;
        void Set(string name, object value) => typeof(MainWindow).GetField(name, flags)!.SetValue(window, value);
        void Call(string name) => typeof(MainWindow).GetMethod(name, flags)!.Invoke(window, null);
        var scene = new SceneDocument(); var group = new SceneObject { Kind = ObjectKind.Group };
        var shape = new SceneObject { Kind = ObjectKind.Shape }; group.Children.Add(shape); scene.Canvas.Children.Add(group);
        Set("document", scene); Set("selectedId", shape.Id); Call("RefreshAll");
        var panel = (StackPanel)window.FindName("Properties");
        var visible = (ToggleButton)window.FindName("VisibilityToggle"); var locked = (ToggleButton)window.FindName("LockToggle");
        var width = PropertyChecks.Find<TextBox>(panel, "幅（px）"); width.Text = "234.5";
        visible.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
        if (shape.Visible || width.Text != "234.5" || !ReferenceEquals(width, PropertyChecks.Find<TextBox>(panel, "幅（px）"))) throw new Exception("Visibility toggle lost pending edits or was not immediate");
        locked.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
        if (!shape.Locked || locked.IsChecked != true || width.Text != "234.5") throw new Exception("Immediate lock failed");
        if (panel.IsEnabled || width.IsEnabled || !locked.IsEnabled) throw new Exception("Locked properties must be disabled while unlock remains available");
        locked.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
        if (!panel.IsEnabled || !width.IsEnabled) throw new Exception("Unlock must re-enable property editors");
        LivePropertyChecks.Commit(window);
        if (shape.Width != 234.5 || shape.Visible || shape.Locked) throw new Exception("Apply reset toggle flags or lost pending size");
        Call("Undo");
        scene = (SceneDocument)typeof(MainWindow).GetField("document", flags)!.GetValue(window)!;
        if (!scene.Find(shape.Id)!.Locked || scene.Find(shape.Id)!.Visible) throw new Exception("Toggle undo failed");
        Call("Redo");
        scene = (SceneDocument)typeof(MainWindow).GetField("document", flags)!.GetValue(window)!;
        if (scene.Find(shape.Id)!.Locked) throw new Exception("Toggle redo failed");
        scene.Find(group.Id)!.Locked = true; Call("RefreshAll");
        if (visible.IsEnabled || locked.IsEnabled || panel.IsEnabled) throw new Exception("Locked parent allowed child properties to change");
        Set("selectedId", scene.Canvas.Id); Call("RefreshAll");
        if (visible.Visibility != Visibility.Collapsed || locked.Visibility != Visibility.Collapsed) throw new Exception("Canvas unexpectedly exposes visibility or lock");
        if (!panel.IsEnabled) throw new Exception("Selecting an unlocked object must restore property editing");
        var multi = new SceneDocument();
        var a = new SceneObject { Kind = ObjectKind.Shape, Visible = false, Locked = true };
        var b = new SceneObject { Kind = ObjectKind.Shape };
        var hiddenParent = new SceneObject { Kind = ObjectKind.Group, Visible = false };
        hiddenParent.Children.Add(b); multi.Canvas.Children.AddRange([a, hiddenParent]);
        Set("document", multi); Set("selectedId", a.Id);
        var selection = (HashSet<string>)typeof(MainWindow).GetField("layerSelection", flags)!.GetValue(window)!;
        selection.Clear(); selection.UnionWith([a.Id, b.Id]); Call("RefreshAll");
        if (visible.Visibility != Visibility.Visible || locked.Visibility != Visibility.Visible || visible.IsChecked is not null || locked.IsChecked is not null
            || visible.Content is not Grid || locked.Content is not Grid) throw new Exception("Mixed multi-selection icons missing");
        string before = multi.Snapshot();
        visible.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
        if (!a.Visible || !b.Visible || hiddenParent.Visible || visible.IsChecked != true || selection.Count != 2) throw new Exception("Mixed visibility must show selected objects only, independent of ancestors");
        Call("Undo");
        multi = (SceneDocument)typeof(MainWindow).GetField("document", flags)!.GetValue(window)!;
        if (multi.Snapshot() != before) throw new Exception("Batch visibility undo was not atomic");
        Call("Redo");
        multi = (SceneDocument)typeof(MainWindow).GetField("document", flags)!.GetValue(window)!;
        locked.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
        if (multi.Find(a.Id)!.Locked || multi.Find(b.Id)!.Locked) throw new Exception("Mixed locks must clear on first click");
        locked.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
        if (!multi.Find(a.Id)!.Locked || !multi.Find(b.Id)!.Locked) throw new Exception("Uniform unlocked selection must lock together");
        locked.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
        visible.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
        if (multi.Find(a.Id)!.Visible || multi.Find(b.Id)!.Visible) throw new Exception("Uniform visible selection must hide together");
        multi.Find(hiddenParent.Id)!.Locked = true; Call("RefreshAll");
        if (visible.IsEnabled || locked.IsEnabled) throw new Exception("External locked ancestor must block batch toggles");
        before = multi.Snapshot(); visible.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
        if (multi.Snapshot() != before) throw new Exception("Blocked batch partially changed selection");
        selection.Clear(); selection.UnionWith([hiddenParent.Id, b.Id]); Set("selectedId", hiddenParent.Id); Call("RefreshAll");
        locked.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
        if (multi.Find(hiddenParent.Id)!.Locked || multi.Find(b.Id)!.Locked) throw new Exception("Selected parent/child cannot unlock together");
        selection.Clear(); selection.UnionWith([multi.Canvas.Id, b.Id]); Set("selectedId", b.Id); Call("RefreshAll");
        if (visible.IsEnabled || locked.IsEnabled) throw new Exception("Canvas batch should not modify root visibility");
        selection.Clear(); Set("selectedId", multi.Canvas.Id); Call("RefreshAll");
        Set("savedState", multi.Snapshot());
        Console.WriteLine("PASS: Immediate property icons, pending editor preservation, apply, undo/redo, parent lock and canvas behavior");
    }
}
