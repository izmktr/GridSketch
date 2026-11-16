using System.Windows;
using System.Windows.Input;
using System.Windows.Controls;

namespace GridSketch;

public partial class MainWindow
{
    private bool autoMode;
    private bool altPickActive;
    private bool suppressPickAltKeyUp;
    internal static bool AutoEdits(SceneObject node) => node.Kind is ObjectKind.Border or ObjectKind.GridText
        or ObjectKind.Fill or ObjectKind.CellFrame or ObjectKind.CellSelection or ObjectKind.EdgeSelection;
    private void SyncInteractionMode()
    {
        if (autoMode && dragStart is null && paintStroke is null) cellEditMode = AutoEdits(Selected);
        AutoModeButton.IsChecked = autoMode;
        MoveModeButton.IsChecked = !autoMode && !cellEditMode;
        CellModeButton.IsChecked = !autoMode && cellEditMode;
        AutoModeButton.ToolTip = "自動：選択レイヤーに応じて切り替え（現在：" + (cellEditMode ? "マス・辺の編集" : "移動") + "）\nAlt＋クリック：キャンバスからレイヤーを選択";
        if (!cellEditMode) GridInput.Visibility = Visibility.Collapsed;
    }
    private void ClearCanvasPick()
    {
        altPickActive = false; Surface.PickCandidate = null; Surface.ToolTip = null;
        if (dragStart is null && paintStroke is null) Surface.Cursor = null;
        Surface.InvalidateVisual();
    }
    private void UpdateCanvasPick(Point point)
    {
        altPickActive = true; suppressPickAltKeyUp = true;
        Surface.PickCandidate = Surface.Renderer?.PickLayer(Surface.ToWorld(point));
        Surface.HoveredEdge = null; Surface.HoveredCell = null; Surface.HoveredLineHandle = null;
        Surface.Cursor = Cursors.Arrow;
        Surface.ToolTip = Surface.PickCandidate is { } node ? node.Name + " [" + node.DisplayKindName + "]（Alt＋クリックで選択）" : "Alt＋クリック：レイヤーを選択";
        Surface.InvalidateVisual();
    }
    private void PickCanvasLayer(Point point)
    {
        CommitPropertyEdit();
        if (!gridComposing && GridInput.Text.Length > 0 && CanTypeInGrid) CommitGridInput(GridInput.Text);
        var hit = Surface.Renderer?.PickLayer(Surface.ToWorld(point));
        if (hit is null) return;
        BreakUndoMerge(); selectedId = hit.Id; layerSelection.Clear(); layerSelection.Add(hit.Id); layerAnchor = hit.Id;
        RefreshAll(); Viewport.Focus(); UpdateCanvasPick(point);
        Status.Text = "「" + hit.Name + "」を選択しました。";
    }
    private void CanvasPickKeyDown(object sender, KeyEventArgs e)
    {
        var key = e.Key == Key.System ? e.SystemKey : e.Key;
        if (key is not (Key.LeftAlt or Key.RightAlt) || !Surface.IsMouseOver || Surface.CleanPreview
            || dragStart is not null || paintStroke is not null || gridComposing || Keyboard.Modifiers.HasFlag(ModifierKeys.Control)) return;
        UpdateCanvasPick(Mouse.GetPosition(Surface)); e.Handled = true;
    }
    private void CanvasPickKeyUp(object sender, KeyEventArgs e)
    {
        var key = e.Key == Key.System ? e.SystemKey : e.Key;
        if (key is not (Key.LeftAlt or Key.RightAlt) || !suppressPickAltKeyUp) return;
        suppressPickAltKeyUp = false; ClearCanvasPick(); e.Handled = true;
    }
}
