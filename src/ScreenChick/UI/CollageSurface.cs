using System.Windows;
using System.Windows.Media;
using ScreenChick.Model;
using ScreenChick.Rendering;

namespace ScreenChick.UI;

/// <summary>Interactive canvas element for dragging, resizing, and aligning screenshots inside a collage.</summary>
public sealed class CollageSurface : FrameworkElement
{
    private static readonly Brush Accent = Frozen(Color.FromRgb(0xFF, 0xC4, 0x00));
    private static readonly Brush GuideBrush = Frozen(Color.FromArgb(0xCC, 0xFF, 0xC4, 0x00));
    private static readonly Brush HandleEdge = Frozen(Color.FromRgb(0xF4, 0x51, 0x1E));

    public int CanvasWidth { get; set; } = 1000;
    public int CanvasHeight { get; set; } = 640;
    public List<CollageItem> Items { get; } = [];
    public CollageBackground BackgroundKind { get; set; } = CollageBackground.Solid;
    public StrokeColor SolidColor { get; set; } = new(0xF3, 0xF4, 0xF8);
    public int CornerRadius { get; set; } = 10;
    public bool Shadow { get; set; } = true;

    public int SelectedIndex { get; set; } = -1;
    public double? VerticalGuide { get; set; }
    public double? HorizontalGuide { get; set; }

    protected override Size MeasureOverride(Size availableSize) =>
        new(Math.Max(1, CanvasWidth), Math.Max(1, CanvasHeight));

    protected override void OnRender(DrawingContext dc)
    {
        CollageRenderer.DrawCanvas(
            dc, CanvasWidth, CanvasHeight, Items, BackgroundKind, SolidColor, CornerRadius, Shadow, forEditor: true);

        var scale = Math.Max(1.0, Math.Max(CanvasWidth, CanvasHeight) / 1100.0);

        if (VerticalGuide is { } vx)
        {
            var pen = new Pen(GuideBrush, 1.5 * scale) { DashStyle = new DashStyle([5, 3], 0) };
            pen.Freeze();
            dc.DrawLine(pen, new Point(vx, 0), new Point(vx, CanvasHeight));
        }
        if (HorizontalGuide is { } hy)
        {
            var pen = new Pen(GuideBrush, 1.5 * scale) { DashStyle = new DashStyle([5, 3], 0) };
            pen.Freeze();
            dc.DrawLine(pen, new Point(0, hy), new Point(CanvasWidth, hy));
        }

        if (SelectedIndex >= 0 && SelectedIndex < Items.Count)
        {
            var item = Items[SelectedIndex];
            var rect = new Rect(item.X, item.Y, item.Width, item.Height);
            var selPen = new Pen(Accent, 2.5 * scale);
            selPen.Freeze();
            dc.DrawRectangle(null, selPen, rect);

            // Bottom-right resize handle
            var hr = 9 * scale;
            var edge = new Pen(HandleEdge, 2 * scale);
            edge.Freeze();
            dc.DrawEllipse(Accent, edge, new Point(rect.Right, rect.Bottom), hr, hr);
        }
    }

    public bool IsOnResizeHandle(Point p)
    {
        if (SelectedIndex < 0 || SelectedIndex >= Items.Count) return false;
        var item = Items[SelectedIndex];
        var scale = Math.Max(1.0, Math.Max(CanvasWidth, CanvasHeight) / 1100.0);
        var hit = 16 * scale;
        double dx = p.X - (item.X + item.Width), dy = p.Y - (item.Y + item.Height);
        return Math.Sqrt(dx * dx + dy * dy) <= hit;
    }

    public int HitTestItem(Point p)
    {
        for (var i = Items.Count - 1; i >= 0; i--)
        {
            var it = Items[i];
            if (p.X >= it.X && p.X <= it.X + it.Width && p.Y >= it.Y && p.Y <= it.Y + it.Height)
                return i;
        }
        return -1;
    }

    private static Brush Frozen(Color c)
    {
        var b = new SolidColorBrush(c);
        b.Freeze();
        return b;
    }
}
