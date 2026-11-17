using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using GridSketch;

internal static class AutoModeChecks
{
    public static void Run(MainWindow window)
    {
        var flags = BindingFlags.NonPublic | BindingFlags.Instance;
        void Set(string name, object value) => typeof(MainWindow).GetField(name, flags)!.SetValue(window, value);
        object? Get(string name) => typeof(MainWindow).GetField(name, flags)!.GetValue(window);
        void Call(string name, params object[] args) => typeof(MainWindow).GetMethod(name, flags)!.Invoke(window, args);
        var doc = new SceneDocument(); var grid = SceneDocument.CreateGrid("空のグリッド", 3, 3, 40); doc.Canvas.Children.Add(grid);
        var border = new SceneObject { Kind = ObjectKind.Border, Pattern = "外枠" }; grid.Children.Add(border);
        var shape = new SceneObject { Kind = ObjectKind.Shape, X = 20, Y = 20, Width = 20, Height = 20 };
        var behind = new SceneObject { Kind = ObjectKind.Shape, X = 20, Y = 20, Width = 40, Height = 40 };
        grid.Children.Insert(0, shape); grid.Children.Add(behind);
        Set("document", doc); Set("selectedId", border.Id); Call("RefreshAll");
        var auto = (ToggleButton)window.FindName("AutoModeButton");
        Call("ModeChanged", auto, new RoutedEventArgs());
        if (!(bool)Get("cellEditMode")! || auto.IsChecked != true) throw new Exception("Auto border mode failed");
        Set("selectedId", shape.Id); Call("RefreshAll");
        if ((bool)Get("cellEditMode")! || auto.IsChecked != true) throw new Exception("Auto shape mode failed");
        Call("LayerSelected", window.FindName("Layers"), new RoutedPropertyChangedEventArgs<object>(null!, new TreeViewItem { Tag = border.Id }));
        if (!(bool)Get("cellEditMode")!) throw new Exception("Layer selection must update auto edit mode");
        Call("LayerSelected", window.FindName("Layers"), new RoutedPropertyChangedEventArgs<object>(null!, new TreeViewItem { Tag = shape.Id }));
        if ((bool)Get("cellEditMode")!) throw new Exception("Layer selection must update auto move mode");
        Call("ModeChanged", window.FindName("MoveModeButton"), new RoutedEventArgs());
        Set("selectedId", border.Id); Call("RefreshAll");
        if ((bool)Get("cellEditMode")! || auto.IsChecked != false) throw new Exception("Explicit move mode must persist");
        Call("ModeChanged", auto, new RoutedEventArgs());
        var renderer = new SceneRenderer(doc);
        if (renderer.PickLayer(new Point(25, 25)) != shape || renderer.PickLayer(new Point(90, 90)) is not null || renderer.PickLayer(new Point(0, 60)) != border)
            throw new Exception("Ink hit testing/topmost selection failed");
        shape.Locked = true;
        if (new SceneRenderer(doc).PickLayer(new Point(25, 25)) != behind) throw new Exception("Locked candidate did not pass through");
        shape.Locked = false;
        var selector = new SceneObject { Kind = ObjectKind.CellSelection, UseObjectLayout = true };
        var template = new SceneObject { Kind = ObjectKind.Shape, Width = 20, Height = 20, X = 10, Y = 10 };
        selector.Children.Add(template); SceneDocument.AssignNewState(selector, template); SceneDocument.SetCellState(selector, new(2, 2), selector.States[0].Id); grid.Children.Insert(0, selector);
        if (new SceneRenderer(doc).PickLayer(new Point(100, 100)) != selector) throw new Exception("Template pick must select its selector");
        grid.X = 30; grid.Y = 20; grid.Angle = 90;
        var point = doc.World(grid).Transform(new Point(25, 25));
        if (new SceneRenderer(doc).PickLayer(point) != shape) throw new Exception("Rotated parent picking failed");
        Call("RefreshAll");
        var surface = (SceneSurface)window.FindName("Surface");
        var surfacePoint = new Point(point.X + surface.OriginX, point.Y + surface.OriginY);
        var before = doc.Snapshot();
        Call("PickCanvasLayer", surfacePoint);
        if ((string?)Get("selectedId") != shape.Id || (bool)Get("cellEditMode")! || Get("dragStart") is not null || Get("paintStroke") is not null || doc.Snapshot() != before)
            throw new Exception("Alt pick must only select and update auto mode");
        Call("PickCanvasLayer", new Point(0, 0));
        if ((string?)Get("selectedId") != shape.Id) throw new Exception("Blank pick changed selection");
        Call("ClearCanvasPick");
        if (surface.PickCandidate is not null || surface.Cursor is not null) throw new Exception("Pick hover was not cleared");
        Call("ModeChanged", window.FindName("CellModeButton"), new RoutedEventArgs());
        Console.WriteLine("PASS: Auto/manual modes, ink picking, z-order, locks, transformed parents, selector ownership and selection-only click");
    }
}
