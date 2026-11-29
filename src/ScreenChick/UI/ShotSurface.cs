using System.Windows;
using System.Windows.Media;
using ScreenChick.Model;
using ScreenChick.Rendering;

namespace ScreenChick.UI;

/// <summary>A lasso being drawn. Closing means the next click joins the last point to the first.</summary>
public sealed record LassoInProgress(IReadOnlyList<PixelPoint> Points, PixelPoint Pointer, bool Closing);

/// <summary>The frozen image plus annotations, laid out in image pixels. A Viewbox maps it onto the window.</summary>
public sealed class ShotSurface : FrameworkElement
{
    private static readonly Brush CropDim = MakeBrush(Color.FromArgb(0x99, 0, 0, 0));
    private static readonly Brush PreviewFill = MakeBrush(Color.FromArgb(0x22, 0xF4, 0x51, 0x1E));
    private static readonly Brush FirstPoint = MakeBrush(Color.FromRgb(0xFF, 0xC4, 0x00));
    private static readonly Color PreviewColor = Color.FromRgb(0xF4, 0x51, 0x1E);

    public Shot? Shot { get; set; }
    public int ShotIndex { get; set; }
    public int HiddenCommentIndex { get; set; } = -1;

    public PixelRect? DragRect { get; set; }
    public Mark? DragMark { get; set; }
    public LassoInProgress? Lasso { get; set; }
    public RedactionStroke? LiveStroke { get; set; }
    public PixelPoint? BrushHover { get; set; }
    public int BrushThickness { get; set; }

    protected override Size MeasureOverride(Size availableSize) =>
        Shot == null ? default : new Size(Shot.Image.PixelWidth, Shot.Image.PixelHeight);

    protected override void OnRender(DrawingContext dc)
    {
        if (Shot == null) return;

        var state = Shot.State;
        if (LiveStroke != null) state = state.AddRedaction(LiveStroke);

        ShotRenderer.DrawPicture(dc, Shot, Shot.State);
        ShotRenderer.DrawAnnotations(dc, Shot, state, ShotIndex, forEditor: true, HiddenCommentIndex);

        if (state.Crop is { } crop) DrawCropDim(dc, crop);

        if (DragMark is { } mark)
            ShotRenderer.DrawShape(dc, mark, Shot.VisibleBounds, PreviewFill, ShotRenderer.OutlinePen(Shot.UiScale), Shot.UiScale);

        if (Lasso is { } lasso) DrawLasso(dc, lasso);

        if (DragRect is { } drag)
        {
            var pen = new Pen(new SolidColorBrush(PreviewColor), 2 * Shot.UiScale);
            pen.Freeze();
            dc.DrawRectangle(PreviewFill, pen, new Rect(drag.X, drag.Y, drag.Width, drag.Height));
        }

        if (BrushHover is { } hover)
        {
            var radius = BrushThickness / 2.0;
            var pen = new Pen(Brushes.White, 1.5 * Shot.UiScale);
            pen.Freeze();
            dc.DrawEllipse(PreviewFill, pen, new Point(hover.X, hover.Y), radius, radius);
        }
    }

    /// <summary>Lines through the clicked points to the pointer. The first point is the one to click to close the loop.</summary>
    private void DrawLasso(DrawingContext dc, LassoInProgress lasso)
    {
        var s = Shot!.UiScale;
        var pen = ShotRenderer.OutlinePen(s);
        var points = lasso.Points.Select(p => new Point(p.X, p.Y)).ToList();
        var pointer = new Point(lasso.Pointer.X, lasso.Pointer.Y);

        var area = new StreamGeometry();
        using (var ctx = area.Open())
        {
            ctx.BeginFigure(points[0], isFilled: true, isClosed: false);
            ctx.PolyLineTo([.. points.Skip(1), pointer], isStroked: true, isSmoothJoin: true);
        }
        area.Freeze();
        dc.DrawGeometry(PreviewFill, pen, area);

        for (var i = 0; i < points.Count; i++)
        {
            var radius = (i > 0 ? 3 : lasso.Closing ? 8 : 5) * s;
            dc.DrawEllipse(i == 0 ? FirstPoint : Brushes.White, pen, points[i], radius, radius);
        }
    }

    private void DrawCropDim(DrawingContext dc, PixelRect crop)
    {
        double w = Shot!.Image.PixelWidth, h = Shot.Image.PixelHeight;
        dc.DrawRectangle(CropDim, null, new Rect(0, 0, w, crop.Y));
        dc.DrawRectangle(CropDim, null, new Rect(0, crop.Bottom, w, Math.Max(0, h - crop.Bottom)));
        dc.DrawRectangle(CropDim, null, new Rect(0, crop.Y, crop.X, crop.Height));
        dc.DrawRectangle(CropDim, null, new Rect(crop.Right, crop.Y, Math.Max(0, w - crop.Right), crop.Height));
    }

    private static Brush MakeBrush(Color color)
    {
        var brush = new SolidColorBrush(color);
        brush.Freeze();
        return brush;
    }
}
