using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;

namespace GridSketch;

public partial class MainWindow
{
    private bool PropertyParentLocked(IReadOnlyCollection<SceneObject> nodes)
    {
        // A selected parent can be unlocked together with its selected descendants.
        foreach (var node in nodes)
            for (var parent = document.Parent(node); parent is not null; parent = document.Parent(parent))
                if (parent.Locked && !nodes.Contains(parent)) return true;
        return false;
    }
    private void UpdatePropertyToggles()
    {
        var nodes = SelectedLayers();
        bool multiple = nodes.Count > 1;
        Properties.IsEnabled = nodes.All(document.Editable);
        bool includesCanvas = nodes.Contains(document.Canvas);
        bool parentLocked = PropertyParentLocked(nodes);
        bool available = multiple || !includesCanvas;
        bool? visible = nodes.All(n => n.Visible) ? true : nodes.All(n => !n.Visible) ? false : null;
        bool? locked = nodes.All(n => n.Locked) ? true : nodes.All(n => !n.Locked) ? false : null;
        VisibilityToggle.Visibility = LockToggle.Visibility = available ? Visibility.Visible : Visibility.Collapsed;
        VisibilityToggle.IsEnabled = LockToggle.IsEnabled = !includesCanvas && !parentLocked;
        VisibilityToggle.IsChecked = visible; LockToggle.IsChecked = locked;
        string? blocked = includesCanvas && multiple ? "キャンバスを含む選択では一括変更できません。" : parentLocked ? "親オブジェクトがロックされています。" : null;
        VisibilityToggle.ToolTip = blocked ?? (visible is null ? "表示状態が混在しています。クリックで全て表示" : visible.Value ? "表示中（クリックで非表示）" : "非表示（クリックで表示）");
        LockToggle.ToolTip = blocked ?? (locked is null ? "ロック状態が混在しています。クリックで全て解除" : locked.Value ? "ロック中（クリックで解除）" : "ロック解除中（クリックでロック）");
        System.Windows.Automation.AutomationProperties.SetHelpText(VisibilityToggle, (string)VisibilityToggle.ToolTip);
        System.Windows.Automation.AutomationProperties.SetHelpText(LockToggle, (string)LockToggle.ToolTip);
        FrameworkElement Icon(string data, bool mixed)
        {
            var icon = new Path { Data = Geometry.Parse(data), StrokeThickness = 1.6, Width = 20, Height = 20, Stretch = Stretch.Uniform };
            icon.SetBinding(Shape.StrokeProperty, new System.Windows.Data.Binding("Foreground")
            {
                RelativeSource = new System.Windows.Data.RelativeSource(System.Windows.Data.RelativeSourceMode.FindAncestor, typeof(System.Windows.Controls.Primitives.ToggleButton), 1)
            });
            if (!mixed) return icon;
            var container = new Grid { Width = 24, Height = 24 };
            container.Children.Add(icon);
            var badge = new Border { Width = 12, Height = 10, CornerRadius = new CornerRadius(2), Background = Brushes.White,
                BorderBrush = Brushes.SlateGray, BorderThickness = new Thickness(1), HorizontalAlignment = HorizontalAlignment.Right,
                VerticalAlignment = VerticalAlignment.Bottom, Child = new TextBlock { Text = "−", FontSize = 11,
                    Foreground = Brushes.DarkSlateGray, FontWeight = FontWeights.Bold, HorizontalAlignment = HorizontalAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, -3, 0, 0) } };
            container.Children.Add(badge);
            return container;
        }
        VisibilityToggle.Content = Icon("M1,10 Q10,-2 19,10 Q10,22 1,10 M13,10 A3,3 0 1 1 7,10 A3,3 0 1 1 13,10" + (visible == false ? " M1,1 L19,19" : ""), visible is null);
        LockToggle.Content = Icon("M4,9 L16,9 16,19 4,19 Z M10,13 L10,16 " + (locked == true ? "M6,9 L6,5 A4,4 0 0 1 14,5 L14,9" : "M6,9 L6,5 A4,4 0 0 1 14,5"), locked is null);
        PropertyLockNotice.Text = blocked ?? (locked != false ? "ロック中のレイヤーがあります。解除してから内容を編集してください。" : "");
        PropertyLockNotice.Visibility = PropertyLockNotice.Text.Length == 0 ? Visibility.Collapsed : Visibility.Visible;
    }
    private void VisibilityToggleClick(object sender, RoutedEventArgs e) => ToggleProperty(false);
    private void LockToggleClick(object sender, RoutedEventArgs e) => ToggleProperty(true);
    private void ToggleProperty(bool locking) => Try(() =>
    {
        CommitPropertyEdit();
        var node = Selected;
        var nodes = SelectedLayers();
        if (nodes.Contains(document.Canvas) || PropertyParentLocked(nodes)) { UpdatePropertyToggles(); return; }
        var before = document.Snapshot();
        bool value = locking ? nodes.All(n => !n.Locked) : !nodes.All(n => n.Visible);
        foreach (var selected in nodes)
            if (locking) selected.Locked = value; else selected.Visible = value;
        document.CapturePartOverrides(SceneDocument.Restore(before));
        RememberUndo(before);
        bool shown = document.Shown(node);
        if (!document.Editable(node) || !shown) GridInput.Visibility = Visibility.Collapsed;
        if (!shown) { Surface.ActiveCell = null; Surface.RangeEnd = null; }
        Surface.Preview = []; Surface.HoveredEdge = null;
        if (nodes.Count > 1) RefreshAll();
        else { RefreshSurface(); UpdatePropertyToggles(); }
        // Update existing tree headers without replacing property editors or their pending values.
        void UpdateItems(ItemsControl tree)
        {
            foreach (var item in tree.Items.OfType<TreeViewItem>())
            {
                if (item.Tag is string id && document.Find(id) is { } layer) item.Header = layer.Label;
                UpdateItems(item);
            }
        }
        UpdateItems(Layers); UpdateTabHeaders();
        Title = $"{(Dirty ? "* " : "")}{(path is null ? "無題" : System.IO.Path.GetFileName(path))} — GridSketch";
        Status.Text = locking ? (value ? "ロックしました。" : "ロックを解除しました。") : (value ? "表示しました。" : "非表示にしました。");
        CommandManager.InvalidateRequerySuggested();
    });
}
