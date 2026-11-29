using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace ScreenChick.Tests.Demo;

/// <summary>
/// The made-up screen everything in the READMEs and the video happens on: 1280×720 at 150%, so 1920×1080 pixels.
/// Each test runs on its own thread, and only frozen objects can cross threads, hence the freezing.
/// </summary>
internal static class Stage
{
    public const int Width = 1280;
    public const int Height = 720;
    public const double Scale = 1.5;
    public static readonly Rect Bounds = new(0, 0, Width, Height);

    public static readonly Brush Ink = Solid(0x20, 0x21, 0x24);
    public static readonly Brush Muted = Solid(0x5F, 0x63, 0x68);
    public static readonly Brush Faint = Solid(0x9A, 0xA0, 0xA6);
    public static readonly Brush Yellow = Solid(0xFF, 0xC4, 0x00);
    public static readonly Brush Orange = Solid(0xF4, 0x51, 0x1E);
    public static readonly Brush White = Solid(0xFF, 0xFF, 0xFF);
    public static readonly Brush Backdrop = Solid(0xF6, 0xF7, 0xF9);
    public static readonly Pen Line = Stroke(Solid(0xDA, 0xDC, 0xE0), 1);

    public static Brush Solid(byte r, byte g, byte b, byte a = 255)
    {
        var brush = new SolidColorBrush(Color.FromArgb(a, r, g, b));
        brush.Freeze();
        return brush;
    }

    public static Pen Stroke(Brush brush, double thickness)
    {
        var pen = new Pen(brush, thickness) { LineJoin = PenLineJoin.Round, StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round };
        pen.Freeze();
        return pen;
    }

    public static FormattedText Text(string text, double size, Brush brush, FontWeight weight = default, string font = "Segoe UI")
    {
        var face = new Typeface(new FontFamily(font), FontStyles.Normal, weight == default ? FontWeights.Normal : weight, FontStretches.Normal);
        return new FormattedText(text, System.Globalization.CultureInfo.InvariantCulture, FlowDirection.LeftToRight, face, size, brush, Scale);
    }

    public static void Centered(DrawingContext dc, FormattedText text, double x, double y) => dc.DrawText(text, new Point(x - text.Width / 2, y));

    public static BitmapSource Draw(Action<DrawingContext> draw, double width = Width, double height = Height)
    {
        var visual = new DrawingVisual();
        RenderOptions.SetBitmapScalingMode(visual, BitmapScalingMode.Fant);
        using (var dc = visual.RenderOpen()) draw(dc);
        return Rasterize(visual, width, height);
    }

    public static BitmapSource Draw(FrameworkElement element, double width, double height)
    {
        element.Measure(new Size(width, height));
        element.Arrange(new Rect(0, 0, width, height));
        element.UpdateLayout();
        return Rasterize(element, width, height);
    }

    /// <summary>What a window shows, at its natural size. The window itself is never opened.</summary>
    public static BitmapSource DrawContent(Window window)
    {
        var content = (FrameworkElement)window.Content;
        window.Content = null;
        content.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
        return Draw(content, Math.Ceiling(content.DesiredSize.Width), Math.Ceiling(content.DesiredSize.Height));
    }

    private static BitmapSource Rasterize(Visual visual, double width, double height)
    {
        var bitmap = new RenderTargetBitmap(
            (int)Math.Ceiling(width * Scale), (int)Math.Ceiling(height * Scale), 96 * Scale, 96 * Scale, PixelFormats.Pbgra32);
        bitmap.Render(visual);
        bitmap.Freeze();
        return bitmap;
    }

    /// <summary>The same pixels without the 150%, the way the app captures a screen.</summary>
    public static BitmapSource AsCaptured(BitmapSource picture)
    {
        var stride = picture.PixelWidth * 4;
        var pixels = new byte[stride * picture.PixelHeight];
        new FormatConvertedBitmap(picture, PixelFormats.Bgr32, null, 0).CopyPixels(pixels, stride, 0);
        var captured = BitmapSource.Create(picture.PixelWidth, picture.PixelHeight, 96, 96, PixelFormats.Bgr32, null, pixels, stride);
        captured.Freeze();
        return captured;
    }

    public static double Smooth(double t) => t * t * (3 - 2 * t);

    public static Point Between(Point a, Point b, double t) => new(a.X + (b.X - a.X) * t, a.Y + (b.Y - a.Y) * t);
}
