using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

namespace GridSketch;

public partial class MainWindow
{
    private void GuideModeChanged(object sender, SelectionChangedEventArgs e)
    {
        if (Surface is null || sender is not ComboBox box) return;
        EndCanvasTextEdit();
        Surface.GuideMode = (box.SelectedItem as ComboBoxItem)?.Content as string ?? "自動";
        UpdateCleanPreviewDisplay();
    }
    private void SetCleanPreview(bool active)
    {
        if(active) EndCanvasTextEdit();
        Surface.CleanPreview = active; UpdateCleanPreviewDisplay();
    }
    private void UpdateCleanPreviewDisplay()
    {
        if (GridInput is not null) GridInput.Opacity = Surface.CleanPreview ? 0 : 1;
        Surface.InvalidateVisual();
    }
    private void GuidePreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key != Key.F8 || activeTab is null) return;
        SetCleanPreview(true); e.Handled = true;
    }
    private void GuidePreviewKeyUp(object sender, KeyEventArgs e)
    {
        if (e.Key != Key.F8) return;
        SetCleanPreview(false); e.Handled = true;
    }
}
