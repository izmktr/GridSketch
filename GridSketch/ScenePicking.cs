using System.Globalization;
using System.Windows;
using System.Windows.Media;

namespace GridSketch;

public sealed partial class SceneSurface
{
    public SceneObject? PickCandidate { get; set; }
    private void DrawPickCandidate(DrawingContext dc)
    {
        if (PickCandidate is not { } node || Renderer is null || !Renderer.Bounds.TryGetValue(node.Id, out var box)) return;
        double zoom = Math.Max(0.01, Math.Abs(LayoutTransform.Value.M11));
        dc.DrawRectangle(null, new Pen(Brushes.DarkOrange, 2 / zoom) { DashStyle = DashStyles.Dash }, box);
        var label = new FormattedText(node.Name + " [" + node.DisplayKindName + "]", CultureInfo.CurrentCulture,
            FlowDirection.LeftToRight, new Typeface("Yu Gothic UI"), 12 / zoom, Brushes.White, 1);
        var tag = new Rect(box.Left, box.Top - (label.Height + 6 / zoom), label.Width + 10 / zoom, label.Height + 6 / zoom);
        dc.DrawRectangle(Brushes.DarkSlateGray, null, tag); dc.DrawText(label, new Point(tag.Left + 5 / zoom, tag.Top + 3 / zoom));
    }
}
