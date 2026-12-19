using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using ScreenChick.Model;

namespace ScreenChick.Rendering;

/// <summary>
/// Draws multi-shot collages for both the interactive canvas and the final flattened shot
/// (including true alpha-0 transparent PNGs, solid color, ScreenChick brand theme, and Holiday theme).
/// </summary>
public static class CollageRenderer
{
    private static readonly Brush CheckerLight = Frozen(Color.FromRgb(0xF0, 0xF2, 0xF5));
    private static readonly Brush CheckerDark = Frozen(Color.FromRgb(0xD4, 0xD8, 0xE0));

    public static BitmapSource Render(
        int width, int height, IReadOnlyList<CollageItem> items,
        CollageBackground background, StrokeColor solidColor, int cornerRadius, bool shadow)
    {
        var visual = new DrawingVisual();
        RenderOptions.SetBitmapScalingMode(visual, BitmapScalingMode.Fant);
        TextOptions.SetTextRenderingMode(visual, TextRenderingMode.Grayscale);
        using (var dc = visual.RenderOpen())
        {
            DrawCanvas(dc, width, height, items, background, solidColor, cornerRadius, shadow, forEditor: false);
        }

        var bitmap = new RenderTargetBitmap(Math.Max(1, width), Math.Max(1, height), 96, 96, PixelFormats.Pbgra32);
        bitmap.Render(visual);
        bitmap.Freeze();
        return bitmap;
    }

    public static void DrawCanvas(
        DrawingContext dc, int width, int height, IReadOnlyList<CollageItem> items,
        CollageBackground background, StrokeColor solidColor, int cornerRadius, bool shadow, bool forEditor)
    {
        var rect = new Rect(0, 0, width, height);
        dc.PushClip(new RectangleGeometry(rect));

        DrawBackground(dc, rect, background, solidColor, forEditor);

        var isDarkBg = background is CollageBackground.Brand or CollageBackground.Holiday
            || (background == CollageBackground.Solid && (0.299 * solidColor.R + 0.587 * solidColor.G + 0.114 * solidColor.B) < 128);
        var borderPen = new Pen(Frozen(isDarkBg ? Color.FromArgb(0x33, 0xFF, 0xFF, 0xFF) : Color.FromArgb(0x28, 0x00, 0x00, 0x00)), 1);
        borderPen.Freeze();

        foreach (var item in items)
        {
            var r = new Rect(item.X, item.Y, item.Width, item.Height);
            var rad = Math.Clamp(cornerRadius, 0, Math.Min(r.Width, r.Height) / 3.0);

            if (shadow) DrawSoftShadow(dc, r, rad);

            var clip = new RectangleGeometry(r, rad, rad);
            clip.Freeze();
            dc.PushClip(clip);
            dc.DrawImage(item.Image, r);
            dc.Pop();

            dc.DrawRoundedRectangle(null, borderPen, r, rad, rad);
        }

        dc.Pop();
    }

    public static void DrawCheckerboard(DrawingContext dc, PixelRect area, int cellSize = 16)
    {
        var rect = new Rect(area.X, area.Y, area.Width, area.Height);
        dc.DrawRectangle(CheckerLight, null, rect);

        var g = new StreamGeometry();
        using (var ctx = g.Open())
        {
            for (var y = area.Y; y < area.Bottom; y += cellSize)
            {
                var rowOdd = ((y - area.Y) / cellSize) % 2;
                for (var x = area.X + rowOdd * cellSize; x < area.Right; x += cellSize * 2)
                {
                    var cw = Math.Min(cellSize, area.Right - x);
                    var ch = Math.Min(cellSize, area.Bottom - y);
                    ctx.BeginFigure(new Point(x, y), true, true);
                    ctx.LineTo(new Point(x + cw, y), false, false);
                    ctx.LineTo(new Point(x + cw, y + ch), false, false);
                    ctx.LineTo(new Point(x, y + ch), false, false);
                }
            }
        }
        g.Freeze();
        dc.DrawGeometry(CheckerDark, null, g);
    }

    private static void DrawBackground(
        DrawingContext dc, Rect rect, CollageBackground background, StrokeColor solidColor, bool forEditor)
    {
        switch (background)
        {
            case CollageBackground.Transparent:
                if (forEditor)
                    DrawCheckerboard(dc, new PixelRect(0, 0, (int)rect.Width, (int)rect.Height));
                break;

            case CollageBackground.Brand:
                DrawBrandBackground(dc, rect);
                break;

            case CollageBackground.Holiday:
                DrawHolidayBackground(dc, rect);
                break;

            default:
                dc.DrawRectangle(Frozen(DrawingRenderer.ToMediaColor(solidColor)), null, rect);
                break;
        }
    }

    /// <summary>Dedicated bottom studio band reserved on Brand collages so the duckling and ScreenChick logo stay fully visible.</summary>
    public static int BrandFooterHeight(int canvasWidth, int baseHeight) =>
        Math.Clamp((int)Math.Round(Math.Min(canvasWidth, baseHeight) * 0.135), 96, 180);

    private static void DrawBrandBackground(DrawingContext dc, Rect rect)
    {
        // Rich obsidian-indigo ScreenChick gradient with a warm studio feel
        var grad = new LinearGradientBrush
        {
            StartPoint = new Point(0, 0),
            EndPoint = new Point(1, 1),
        };
        grad.GradientStops.Add(new GradientStop(Color.FromRgb(0x10, 0x13, 0x1C), 0.0));
        grad.GradientStops.Add(new GradientStop(Color.FromRgb(0x1B, 0x20, 0x2E), 0.54));
        grad.GradientStops.Add(new GradientStop(Color.FromRgb(0x28, 0x22, 0x30), 1.0));
        grad.Freeze();
        dc.DrawRectangle(grad, null, rect);

        // Subtle diagonal warm accent light ribbons
        var ribbon = Frozen(Color.FromArgb(0x0E, 0xFF, 0xC4, 0x00));
        var ribbon2 = Frozen(Color.FromArgb(0x0B, 0xF4, 0x51, 0x1E));
        dc.PushTransform(new RotateTransform(-22, rect.Width / 2, rect.Height / 2));
        dc.DrawRectangle(ribbon, null, new Rect(-rect.Width * 0.2, rect.Height * 0.10, rect.Width * 1.4, rect.Height * 0.15));
        dc.DrawRectangle(ribbon2, null, new Rect(-rect.Width * 0.2, rect.Height * 0.65, rect.Width * 1.4, rect.Height * 0.11));
        dc.Pop();

        // Soft studio corner glows (golden top-left, warm coral bottom-right, cool indigo top-right)
        var glow1 = new RadialGradientBrush(Color.FromArgb(0x40, 0xFF, 0xC4, 0x00), Color.FromArgb(0, 0xFF, 0xC4, 0x00));
        glow1.Freeze();
        dc.DrawEllipse(glow1, null, new Point(rect.Width * 0.08, rect.Height * 0.10), rect.Width * 0.36, rect.Height * 0.45);

        var glow2 = new RadialGradientBrush(Color.FromArgb(0x3A, 0xF4, 0x51, 0x1E), Color.FromArgb(0, 0xF4, 0x51, 0x1E));
        glow2.Freeze();
        dc.DrawEllipse(glow2, null, new Point(rect.Width * 0.90, rect.Height * 0.90), rect.Width * 0.42, rect.Height * 0.46);

        var glow3 = new RadialGradientBrush(Color.FromArgb(0x20, 0x5C, 0x6B, 0xC0), Color.FromArgb(0, 0x5C, 0x6B, 0xC0));
        glow3.Freeze();
        dc.DrawEllipse(glow3, null, new Point(rect.Width * 0.84, rect.Height * 0.14), rect.Width * 0.30, rect.Height * 0.34);

        // Golden dot grid with alternating warm coral accent dots
        var dotBrush = Frozen(Color.FromArgb(0x24, 0xFF, 0xC4, 0x00));
        var accentDot = Frozen(Color.FromArgb(0x2C, 0xF4, 0x51, 0x1E));
        const int step = 36;
        for (var y = step / 2; y < rect.Height; y += step)
        for (var x = step / 2; x < rect.Width; x += step)
        {
            var isAccent = ((x + y) / step) % 5 == 0;
            dc.DrawEllipse(isAccent ? accentDot : dotBrush, null, new Point(x, y), isAccent ? 2.1 : 1.35, isAccent ? 2.1 : 1.35);
        }

        // Signature double-toned selection-frame corners
        var m = Math.Clamp(Math.Min(rect.Width, rect.Height) * 0.022, 10, 26);
        var arm = Math.Clamp(Math.Min(rect.Width, rect.Height) * 0.052, 22, 56);
        var cornerPen = new Pen(Frozen(Color.FromArgb(0xDE, 0xF4, 0x51, 0x1E)), 3.2)
        {
            StartLineCap = PenLineCap.Round,
            EndLineCap = PenLineCap.Round,
        };
        cornerPen.Freeze();
        var innerPen = new Pen(Frozen(Color.FromArgb(0x78, 0xFF, 0xC4, 0x00)), 1.6)
        {
            StartLineCap = PenLineCap.Round,
            EndLineCap = PenLineCap.Round,
        };
        innerPen.Freeze();
        (double X, double Y, int DX, int DY)[] corners =
        [
            (m, m, 1, 1),
            (rect.Width - m, m, -1, 1),
            (m, rect.Height - m, 1, -1),
            (rect.Width - m, rect.Height - m, -1, -1),
        ];
        foreach (var (x, y, dx, dy) in corners)
        {
            dc.DrawLine(cornerPen, new Point(x, y), new Point(x + arm * dx, y));
            dc.DrawLine(cornerPen, new Point(x, y), new Point(x, y + arm * dy));
            dc.DrawLine(innerPen, new Point(x + 7 * dx, y + 7 * dy), new Point(x + (arm * 0.65) * dx, y + 7 * dy));
            dc.DrawLine(innerPen, new Point(x + 7 * dx, y + 7 * dy), new Point(x + 7 * dx, y + (arm * 0.65) * dy));
        }

        // Prominent, stylish ScreenChick badge (enlarged duckling + wordmark) sitting cleanly in the studio footer
        var footerH = BrandFooterHeight((int)rect.Width, (int)rect.Height);
        var duckSize = Math.Clamp(footerH * 0.78, 56, 136);
        var fontSize = Math.Clamp(duckSize * 0.44, 24, 58);

        var typeface = new Typeface(new FontFamily("Segoe UI"), FontStyles.Normal, FontWeights.Bold, FontStretches.Normal);
        var screenText = new FormattedText("Screen", System.Globalization.CultureInfo.InvariantCulture, FlowDirection.LeftToRight, typeface, fontSize, Frozen(Color.FromRgb(0xF8, 0xFA, 0xFC)), 1.0);
        var chickText = new FormattedText("Chick", System.Globalization.CultureInfo.InvariantCulture, FlowDirection.LeftToRight, typeface, fontSize, Frozen(Color.FromRgb(0xFF, 0xC4, 0x00)), 1.0);

        var pillPadX = fontSize * 0.24;
        var pillPadY = fontSize * 0.08;
        var pillW = chickText.Width + pillPadX * 2;
        var pillH = chickText.Height + pillPadY * 2;
        var gap = duckSize * 0.16;
        var wordGap = fontSize * 0.10;
        var totalW = duckSize + gap + screenText.Width + wordGap + pillW;

        var badgeRight = rect.Width - m * 3.2;
        var startX = Math.Max(m * 2.0, badgeRight - totalW);
        var bandTop = rect.Height - footerH;
        var duckY = bandTop + (footerH - duckSize) * 0.50;

        // Subtle warm golden divider shimmer along the left of the footer
        var lineStart = m * 2.2;
        var lineEnd = startX - Math.Max(20, duckSize * 0.28);
        if (lineEnd > lineStart + 60)
        {
            var lineGrad = new LinearGradientBrush(
                Color.FromArgb(0x00, 0xFF, 0xC4, 0x00),
                Color.FromArgb(0x55, 0xFF, 0xC4, 0x00),
                new Point(0, 0.5), new Point(1, 0.5));
            lineGrad.Freeze();
            var linePen = new Pen(lineGrad, 1.8);
            linePen.Freeze();
            var lineY = bandTop + footerH * 0.54;
            dc.DrawLine(linePen, new Point(lineStart, lineY), new Point(lineEnd, lineY));
        }

        // Soft ambient studio glow behind the enlarged duckling
        var badgeGlow = new RadialGradientBrush(Color.FromArgb(0x46, 0xFF, 0xC4, 0x00), Color.FromArgb(0, 0xFF, 0xC4, 0x00));
        badgeGlow.Freeze();
        dc.DrawEllipse(badgeGlow, null, new Point(startX + duckSize * 0.5, duckY + duckSize * 0.52), duckSize * 0.90, duckSize * 0.78);

        // Enlarged duckling
        dc.PushTransform(new TranslateTransform(startX, duckY));
        dc.PushTransform(new ScaleTransform(duckSize / 100.0, duckSize / 100.0));
        dc.DrawDrawing(StickerArt.Get(StickerKind.DuckLogo));
        dc.Pop();
        dc.Pop();

        // Stylish "Screen" + coral-framed "Chick" wordmark
        var textX = startX + duckSize + gap;
        var textY = bandTop + (footerH - chickText.Height) * 0.52;
        dc.DrawText(screenText, new Point(textX, textY));

        var pillX = textX + screenText.Width + wordGap;
        var pillRect = new Rect(pillX, textY - pillPadY, pillW, pillH);
        var pillFill = Frozen(Color.FromArgb(0x2A, 0xFF, 0xC4, 0x00));
        var pillPen = new Pen(Frozen(Color.FromRgb(0xF4, 0x51, 0x1E)), Math.Clamp(fontSize * 0.075, 2.2, 4.0));
        pillPen.Freeze();
        dc.DrawRoundedRectangle(pillFill, pillPen, pillRect, fontSize * 0.20, fontSize * 0.20);
        dc.DrawText(chickText, new Point(pillX + pillPadX, textY));
    }

    private static void DrawHolidayBackground(DrawingContext dc, Rect rect)
    {
        // Deep winter midnight-blue gradient with subtle aurora top glow
        var grad = new LinearGradientBrush
        {
            StartPoint = new Point(0, 0),
            EndPoint = new Point(0.85, 1),
        };
        grad.GradientStops.Add(new GradientStop(Color.FromRgb(0x08, 0x12, 0x2E), 0.0));
        grad.GradientStops.Add(new GradientStop(Color.FromRgb(0x13, 0x2A, 0x56), 0.55));
        grad.GradientStops.Add(new GradientStop(Color.FromRgb(0x1D, 0x42, 0x78), 1.0));
        grad.Freeze();
        dc.DrawRectangle(grad, null, rect);

        // Soft aurora borealis glow across the upper sky
        var aurora1 = new RadialGradientBrush(Color.FromArgb(0x32, 0x26, 0xC6, 0xDA), Color.FromArgb(0, 0x26, 0xC6, 0xDA));
        aurora1.Freeze();
        dc.DrawEllipse(aurora1, null, new Point(rect.Width * 0.28, rect.Height * 0.08), rect.Width * 0.45, rect.Height * 0.25);
        var aurora2 = new RadialGradientBrush(Color.FromArgb(0x2A, 0xFF, 0xD5, 0x4F), Color.FromArgb(0, 0xFF, 0xD5, 0x4F));
        aurora2.Freeze();
        dc.DrawEllipse(aurora2, null, new Point(rect.Width * 0.78, rect.Height * 0.14), rect.Width * 0.35, rect.Height * 0.24);

        // Warm golden & icy bokeh lights
        var rng = new Random(2026);
        Color[] bokehColors =
        [
            Color.FromArgb(0x30, 0xFF, 0xD5, 0x4F),
            Color.FromArgb(0x26, 0x4F, 0xC3, 0xF7),
            Color.FromArgb(0x22, 0xFF, 0x8A, 0x80),
            Color.FromArgb(0x24, 0xFF, 0xFF, 0xFF),
        ];
        for (var i = 0; i < 28; i++)
        {
            var cx = rng.NextDouble() * rect.Width;
            var cy = rng.NextDouble() * rect.Height;
            var radius = 22 + rng.NextDouble() * 82;
            var c = bokehColors[i % bokehColors.Length];
            var rb = new RadialGradientBrush(c, Color.FromArgb(0, c.R, c.G, c.B));
            rb.Freeze();
            dc.DrawEllipse(rb, null, new Point(cx, cy), radius, radius);
        }

        // Tiny falling snow specks & golden twinkle dots
        var snowDot = Frozen(Color.FromArgb(0x5A, 0xFF, 0xFF, 0xFF));
        var goldDot = Frozen(Color.FromArgb(0x6A, 0xFF, 0xE0, 0x82));
        for (var i = 0; i < 68; i++)
        {
            var sx = rng.NextDouble() * rect.Width;
            var sy = rng.NextDouble() * rect.Height;
            var r = 1.2 + rng.NextDouble() * 2.4;
            dc.DrawEllipse(i % 3 == 0 ? goldDot : snowDot, null, new Point(sx, sy), r, r);
        }

        // Vector snowflakes drifting across the canvas
        var flake = StickerArt.Get(StickerKind.Snowflake);
        for (var i = 0; i < 22; i++)
        {
            var fx = rng.NextDouble() * rect.Width;
            var fy = rng.NextDouble() * rect.Height;
            var size = 24 + rng.NextDouble() * 48;
            var alpha = 0.18 + rng.NextDouble() * 0.24;
            dc.PushOpacity(alpha);
            dc.PushTransform(new TranslateTransform(fx - size / 2, fy - size / 2));
            dc.PushTransform(new ScaleTransform(size / 100.0, size / 100.0));
            dc.DrawDrawing(flake);
            dc.Pop();
            dc.Pop();
            dc.Pop();
        }

        // Delicate festive double gold border
        var outerPen = new Pen(Frozen(Color.FromArgb(0x66, 0xFF, 0xD5, 0x4F)), 2.4);
        outerPen.Freeze();
        dc.DrawRoundedRectangle(null, outerPen, new Rect(8, 8, Math.Max(1, rect.Width - 16), Math.Max(1, rect.Height - 16)), 10, 10);
        var innerPen = new Pen(Frozen(Color.FromArgb(0x30, 0xFF, 0xFF, 0xFF)), 1.0);
        innerPen.Freeze();
        dc.DrawRoundedRectangle(null, innerPen, new Rect(14, 14, Math.Max(1, rect.Width - 28), Math.Max(1, rect.Height - 28)), 8, 8);
    }

    private static void DrawSoftShadow(DrawingContext dc, Rect r, double radius)
    {
        (double Expand, double OffsetY, byte Alpha)[] layers =
        [
            (10, 8, 0x10),
            (6, 5, 0x18),
            (2, 2, 0x22),
        ];
        foreach (var (exp, oy, alpha) in layers)
        {
            var sr = new Rect(r.X - exp, r.Y - exp + oy, r.Width + exp * 2, r.Height + exp * 2);
            dc.DrawRoundedRectangle(Frozen(Color.FromArgb(alpha, 0, 0, 0)), null, sr, radius + exp * 0.5, radius + exp * 0.5);
        }
    }

    private static Brush Frozen(Color color)
    {
        var b = new SolidColorBrush(color);
        b.Freeze();
        return b;
    }
}
