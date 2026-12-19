using System.Globalization;
using System.Windows;
using System.Windows.Media;
using ScreenChick.Model;
using ScreenChick.Rendering;

namespace ScreenChick.UI;

/// <summary>A lasso being drawn. Closing means the next click joins the last point to the first.</summary>
public sealed record LassoInProgress(IReadOnlyList<PixelPoint> Points, PixelPoint Pointer, bool Closing);

public enum ArrowHandleKind { None, Start, End, Bend }

public sealed record ArrowHandles(PixelPoint Start, PixelPoint End, PixelPoint? Bend, ArrowHandleKind Hot);

public enum RectHandleKind { None, TopLeft, Top, TopRight, Right, BottomRight, Bottom, BottomLeft, Left, Move }

public sealed record RectEditOverlay(PixelRect Rect, RectHandleKind Hot, bool ShowMoveCenter, bool IsCrop);

/// <summary>Live pixel-loupe eyedropper state rendered next to the pointer.</summary>
public sealed record EyedropperPreview(
    PixelPoint Point,
    StrokeColor Color,
    byte[] BgraPixels,
    int Stride,
    int Width,
    int Height,
    int OffsetX,
    int OffsetY);

/// <summary>The frozen image plus annotations, laid out in image pixels. A Viewbox maps it onto the window.</summary>
public sealed class ShotSurface : FrameworkElement
{
    private static readonly Brush CropDim = MakeBrush(Color.FromArgb(0x99, 0, 0, 0));
    private static readonly Brush PreviewFill = MakeBrush(Color.FromArgb(0x22, 0xF4, 0x51, 0x1E));
    private static readonly Brush DeleteFill = MakeBrush(Color.FromArgb(0x2E, 0xFF, 0x3B, 0x30));
    private static readonly Brush DeleteEdge = MakeBrush(Color.FromRgb(0xFF, 0x3B, 0x30));
    private static readonly Brush FirstPoint = MakeBrush(Color.FromRgb(0xFF, 0xC4, 0x00));
    private static readonly Brush LoupeBg = MakeBrush(Color.FromArgb(0xEB, 0x20, 0x21, 0x24));
    private static readonly Brush LoupeBorder = MakeBrush(Color.FromRgb(0x5A, 0x5E, 0x6A));
    private static readonly Brush GridLine = MakeBrush(Color.FromArgb(0x45, 0, 0, 0));
    private static readonly Brush CrossTint = MakeBrush(Color.FromArgb(0x44, 0xFF, 0xFF, 0xFF));
    private static readonly Brush MoveBadgeBg = MakeBrush(Color.FromArgb(0xD8, 0x20, 0x21, 0x24));
    private static readonly Color PreviewColor = Color.FromRgb(0xF4, 0x51, 0x1E);
    private static readonly Typeface MonoFace = new(new FontFamily("Consolas"), FontStyles.Normal, FontWeights.Normal, FontStretches.Normal);

    public Shot? Shot { get; set; }
    public int ShotIndex { get; set; }
    public int HiddenCommentIndex { get; set; } = -1;
    public int HiddenDrawingIndex { get; set; } = -1;

    public PixelRect? DragRect { get; set; }
    public PixelRect? LiveCrop { get; set; }
    public Mark? DragMark { get; set; }
    public LassoInProgress? Lasso { get; set; }
    public RedactionStroke? LiveStroke { get; set; }
    public DrawingItem? LiveDrawing { get; set; }
    public DrawingItem? HoverPreview { get; set; }
    public Rect? HoverOutline { get; set; }
    public Rect? DeleteHighlight { get; set; }
    public ArrowHandles? ArrowEditHandles { get; set; }
    public RectEditOverlay? RectEdit { get; set; }
    public EyedropperPreview? Eyedropper { get; set; }
    public PixelPoint? BrushHover { get; set; }
    public int BrushThickness { get; set; }
    public StrokeColor? BrushHoverColor { get; set; }

    protected override Size MeasureOverride(Size availableSize) =>
        Shot == null ? default : new Size(Shot.Image.PixelWidth, Shot.Image.PixelHeight);

    protected override void OnRender(DrawingContext dc)
    {
        if (Shot == null) return;

        var state = Shot.State;
        if (LiveStroke != null) state = state.AddRedaction(LiveStroke);
        if (LiveDrawing != null) state = state.AddDrawing(LiveDrawing);

        if (Shot.HasTransparency)
            CollageRenderer.DrawCheckerboard(dc, Shot.FullBounds);

        ShotRenderer.DrawPicture(dc, Shot, Shot.State);
        ShotRenderer.DrawAnnotations(dc, Shot, state, ShotIndex, forEditor: true, HiddenCommentIndex, HiddenDrawingIndex);

        if ((LiveCrop ?? state.Crop) is { } crop) DrawCropDim(dc, crop);

        if (DragMark is { } mark)
            ShotRenderer.DrawShape(dc, mark, Shot.VisibleBounds, PreviewFill, ShotRenderer.OutlinePen(Shot.UiScale), Shot.UiScale);

        if (Lasso is { } lasso) DrawLasso(dc, lasso);

        if (DragRect is { } drag)
        {
            var pen = new Pen(new SolidColorBrush(PreviewColor), 2 * Shot.UiScale);
            pen.Freeze();
            dc.DrawRectangle(PreviewFill, pen, new Rect(drag.X, drag.Y, drag.Width, drag.Height));
        }

        if (HoverOutline is { } outline)
        {
            var s = Shot.UiScale;
            var dashPen = new Pen(FirstPoint, 1.5 * s) { DashStyle = new DashStyle([4, 3], 0) };
            dashPen.Freeze();
            dc.DrawRoundedRectangle(null, dashPen, outline, 4 * s, 4 * s);
        }

        if (DeleteHighlight is { } del)
        {
            var s = Shot.UiScale;
            var delPen = new Pen(DeleteEdge, 2.2 * s) { DashStyle = new DashStyle([5, 3], 0) };
            delPen.Freeze();
            dc.DrawRoundedRectangle(DeleteFill, delPen, del, 5 * s, 5 * s);
        }

        if (HoverPreview is { } preview)
        {
            var visible = Shot.VisibleBounds;
            dc.PushClip(new RectangleGeometry(new Rect(visible.X, visible.Y, visible.Width, visible.Height)));
            var alpha = preview is DrawnWatermarkStamp or DrawnWatermarkBand ? 0.95 : 0.72;
            DrawingRenderer.Draw(dc, preview, visible, opacity: alpha);
            dc.Pop();
        }

        if (RectEdit is { } edit)
            DrawRectEditOverlay(dc, edit, Shot.UiScale);

        if (ArrowEditHandles is { } handles)
        {
            var s = Shot.UiScale;
            DrawHandle(dc, handles.Start, Brushes.White, handles.Hot == ArrowHandleKind.Start, s);
            DrawHandle(dc, handles.End, Brushes.White, handles.Hot == ArrowHandleKind.End, s);
            if (handles.Bend is { } bend)
                DrawHandle(dc, bend, FirstPoint, handles.Hot == ArrowHandleKind.Bend, s);
        }

        if (BrushHover is { } hover)
        {
            var radius = Math.Max(3 * Shot.UiScale, BrushThickness / 2.0);
            var fill = BrushHoverColor is { } c
                ? MakeBrush(Color.FromArgb(0x66, c.R, c.G, c.B))
                : PreviewFill;
            var pen = new Pen(Brushes.White, 1.5 * Shot.UiScale);
            pen.Freeze();
            dc.DrawEllipse(fill, pen, new Point(hover.X, hover.Y), radius, radius);
        }

        if (Eyedropper is { } ed)
            DrawEyedropper(dc, ed, Shot.UiScale, Shot.FullBounds);
    }

    private static void DrawRectEditOverlay(DrawingContext dc, RectEditOverlay edit, double s)
    {
        var r = edit.Rect;
        var rect = new Rect(r.X, r.Y, r.Width, r.Height);

        if (edit.IsCrop)
        {
            var framePen = new Pen(FirstPoint, 1.8 * s) { DashStyle = new DashStyle([6, 4], 0) };
            framePen.Freeze();
            dc.DrawRectangle(null, framePen, rect);
        }

        (RectHandleKind Kind, PixelPoint Pt)[] handles =
        [
            (RectHandleKind.TopLeft, new(r.X, r.Y)),
            (RectHandleKind.Top, new(r.X + r.Width / 2, r.Y)),
            (RectHandleKind.TopRight, new(r.Right, r.Y)),
            (RectHandleKind.Right, new(r.Right, r.Y + r.Height / 2)),
            (RectHandleKind.BottomRight, new(r.Right, r.Bottom)),
            (RectHandleKind.Bottom, new(r.X + r.Width / 2, r.Bottom)),
            (RectHandleKind.BottomLeft, new(r.X, r.Bottom)),
            (RectHandleKind.Left, new(r.X, r.Y + r.Height / 2)),
        ];

        foreach (var (kind, pt) in handles)
            DrawHandle(dc, pt, edit.IsCrop ? Brushes.White : FirstPoint, edit.Hot == kind, s);

        if (edit.ShowMoveCenter && r.Width >= 48 * s && r.Height >= 48 * s)
        {
            var cx = r.X + r.Width / 2.0;
            var cy = r.Y + r.Height / 2.0;
            var hot = edit.Hot == RectHandleKind.Move;
            var radius = (hot ? 18 : 15) * s;
            var ring = new Pen(FirstPoint, (hot ? 2.4 : 1.6) * s);
            ring.Freeze();
            dc.DrawEllipse(MoveBadgeBg, ring, new Point(cx, cy), radius, radius);

            // Subtle 4-way move arrows icon inside the center badge
            var arm = 7.5 * s;
            var arrowPen = new Pen(FirstPoint, 1.8 * s) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round };
            arrowPen.Freeze();
            dc.DrawLine(arrowPen, new Point(cx - arm, cy), new Point(cx + arm, cy));
            dc.DrawLine(arrowPen, new Point(cx, cy - arm), new Point(cx, cy + arm));
        }
    }

    private static void DrawEyedropper(DrawingContext dc, EyedropperPreview ed, double s, PixelRect bounds)
    {
        const int grid = 15;
        const int half = grid / 2;

        // 1) Precision crosshair right on the target pixel
        var px = ed.Point.X;
        var py = ed.Point.Y;
        var arm = 12 * s;
        var darkCross = new Pen(Brushes.Black, 3 * s);
        darkCross.Freeze();
        var lightCross = new Pen(Brushes.White, 1.4 * s);
        lightCross.Freeze();
        dc.DrawLine(darkCross, new Point(px - arm, py), new Point(px + arm, py));
        dc.DrawLine(darkCross, new Point(px, py - arm), new Point(px, py + arm));
        dc.DrawLine(lightCross, new Point(px - arm, py), new Point(px + arm, py));
        dc.DrawLine(lightCross, new Point(px, py - arm), new Point(px, py + arm));

        // 2) Position circular loupe + info card safely inside the screen
        var radius = 74 * s;
        var diameter = radius * 2;
        var cardW = 166 * s;
        var cardH = 54 * s;
        var gap = 10 * s;
        var offset = 24 * s;

        var cx = px + offset + radius;
        var cy = py + offset + radius;
        if (cx + Math.Max(radius, cardW / 2) > bounds.Right - 8 * s) cx = px - offset - radius;
        if (cy + radius + gap + cardH > bounds.Bottom - 8 * s) cy = py - offset - radius - gap - cardH;
        cx = Math.Clamp(cx, bounds.X + radius + 8 * s, Math.Max(bounds.X + radius + 8 * s, bounds.Right - radius - 8 * s));
        cy = Math.Clamp(cy, bounds.Y + radius + 8 * s, Math.Max(bounds.Y + radius + 8 * s, bounds.Bottom - radius - gap - cardH - 8 * s));

        // 3) Draw crisp zoomed pixel grid clipped to circle
        var left = cx - radius;
        var top = cy - radius;
        var cell = diameter / grid;

        dc.PushClip(new EllipseGeometry(new Point(cx, cy), radius, radius));
        dc.DrawRectangle(LoupeBg, null, new Rect(left, top, diameter, diameter));

        for (var gy = -half; gy <= half; gy++)
        for (var gx = -half; gx <= half; gx++)
        {
            var sx = px + gx - ed.OffsetX;
            var sy = py + gy - ed.OffsetY;
            var c = ReadPixel(ed, sx, sy);
            var cellRect = new Rect(left + (gx + half) * cell, top + (gy + half) * cell, cell + 0.4, cell + 0.4);
            dc.DrawRectangle(MakeBrush(c), null, cellRect);
        }

        // Cross-highlight center row & column
        dc.DrawRectangle(CrossTint, null, new Rect(left, top + half * cell, diameter, cell));
        dc.DrawRectangle(CrossTint, null, new Rect(left + half * cell, top, cell, diameter));

        // Pixel grid lines
        var gridPen = new Pen(GridLine, 0.8 * s);
        gridPen.Freeze();
        for (var i = 1; i < grid; i++)
        {
            dc.DrawLine(gridPen, new Point(left + i * cell, top), new Point(left + i * cell, top + diameter));
            dc.DrawLine(gridPen, new Point(left, top + i * cell), new Point(left + diameter, top + i * cell));
        }

        // Crisp highlight box around the center pixel
        var centerRect = new Rect(left + half * cell, top + half * cell, cell, cell);
        var centerDark = new Pen(Brushes.Black, 2.2 * s);
        centerDark.Freeze();
        var centerLight = new Pen(Brushes.White, 1.0 * s);
        centerLight.Freeze();
        dc.DrawRectangle(null, centerDark, centerRect);
        dc.DrawRectangle(null, centerLight, new Rect(centerRect.X + s, centerRect.Y + s, Math.Max(1, centerRect.Width - 2 * s), Math.Max(1, centerRect.Height - 2 * s)));
        dc.Pop();

        // Outer loupe bezel
        var outerRing = new Pen(Brushes.Black, 3 * s);
        outerRing.Freeze();
        var innerRing = new Pen(Brushes.White, 1.5 * s);
        innerRing.Freeze();
        dc.DrawEllipse(null, outerRing, new Point(cx, cy), radius, radius);
        dc.DrawEllipse(null, innerRing, new Point(cx, cy), radius - 1.2 * s, radius - 1.2 * s);

        // 4) Info card below loupe (swatch + RGB + Hex + X/Y)
        var cardLeft = Math.Clamp(cx - cardW / 2, bounds.X + 8 * s, Math.Max(bounds.X + 8 * s, bounds.Right - cardW - 8 * s));
        var cardTop = cy + radius + gap;
        var cardRect = new Rect(cardLeft, cardTop, cardW, cardH);
        var cardBorder = new Pen(LoupeBorder, 1.2 * s);
        cardBorder.Freeze();
        dc.DrawRoundedRectangle(LoupeBg, cardBorder, cardRect, 6 * s, 6 * s);

        var swatchSize = cardH - 12 * s;
        var swatchRect = new Rect(cardLeft + 6 * s, cardTop + 6 * s, swatchSize, swatchSize);
        dc.DrawRoundedRectangle(MakeBrush(DrawingRenderer.ToMediaColor(ed.Color)), cardBorder, swatchRect, 4 * s, 4 * s);

        var info = $"RGB: {ed.Color.R}, {ed.Color.G}, {ed.Color.B}\nHex: {ed.Color.ToHex()}\nX: {px}  Y: {py}";
        var ft = new FormattedText(info, CultureInfo.InvariantCulture, FlowDirection.LeftToRight, MonoFace, 11 * s, Brushes.White, 1.0)
        {
            LineHeight = 14.5 * s,
        };
        dc.DrawText(ft, new Point(swatchRect.Right + 8 * s, cardTop + 5 * s));
    }

    private static Color ReadPixel(EyedropperPreview ed, int x, int y)
    {
        if (x < 0 || y < 0 || x >= ed.Width || y >= ed.Height) return Color.FromRgb(0x18, 0x19, 0x1E);
        var idx = y * ed.Stride + x * 4;
        if (idx + 3 >= ed.BgraPixels.Length) return Color.FromRgb(0x18, 0x19, 0x1E);
        return Color.FromRgb(ed.BgraPixels[idx + 2], ed.BgraPixels[idx + 1], ed.BgraPixels[idx]);
    }

    private static void DrawHandle(DrawingContext dc, PixelPoint point, Brush fill, bool hot, double s)
    {
        var radius = (hot ? 8.5 : 6.0) * s;
        var halo = new Pen(Brushes.White, 2 * s);
        halo.Freeze();
        var edge = ShotRenderer.OutlinePen(s);
        dc.DrawEllipse(null, halo, new Point(point.X, point.Y), radius + 1.5 * s, radius + 1.5 * s);
        dc.DrawEllipse(fill, edge, new Point(point.X, point.Y), radius, radius);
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
