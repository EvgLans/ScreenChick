using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using static ScreenChick.Tests.Demo.Stage;

namespace ScreenChick.Tests.Demo;

/// <summary>
/// The banner comes alive the way the app works: the word gets circled and marked, and the chick is pleased.
/// All positions are in the banner's own pixels, so they follow make-art.ps1's layout.
/// </summary>
internal sealed class Intro
{
    private static readonly Int32Rect DuckPart = new(146, 86, 224, 224);
    private static readonly Int32Rect BracketsPart = new(110, 50, 300, 300);
    private static readonly Int32Rect ScreenPart = new(470, 140, 470, 140);
    private static readonly Int32Rect ChickPart = new(957, 146, 403, 134);
    private static readonly Int32Rect BadgePart = new(944, 84, 101, 54);
    private static readonly Rect Frame = new(951, 140, 414, 145);

    private readonly BitmapSource _brackets, _duck, _screen, _chick, _badge;
    private readonly Color _night;
    private readonly FormattedText _tagline;

    public readonly record struct Pose(double Outline, double Badge, double Lift, double Tilt, double Blink, double Tagline, Point? Cross, double CrossOpacity);

    public Intro(bool english)
    {
        var banner = new BitmapImage();
        banner.BeginInit();
        banner.CacheOption = BitmapCacheOption.OnLoad;
        banner.UriSource = new Uri(Path.Combine(Scenes.DocsFolder(), "banner.png"));
        banner.EndInit();
        banner.Freeze();

        var pixel = new byte[4];
        new FormatConvertedBitmap(banner, PixelFormats.Bgra32, null, 0).CopyPixels(new Int32Rect(banner.PixelWidth / 2, 20, 1, 1), pixel, 4, 0);
        _night = Color.FromRgb(pixel[2], pixel[1], pixel[0]);
        _brackets = Part(banner, BracketsPart, DuckPart);
        _duck = Part(banner, DuckPart);
        _screen = Part(banner, ScreenPart);
        _chick = Part(banner, ChickPart);
        _badge = Part(banner, BadgePart);
        _tagline = Text(english
            ? "Circle it, comment it, press Ctrl+V. The chat knows exactly what you mean."
            : "Обвёл, подписал, нажал Ctrl+V. Чат сразу понял, о чём ты.", 28, White);
    }

    /// <summary>A piece of the banner with its background cleared, so pieces can move over each other.</summary>
    private BitmapSource Part(BitmapSource banner, Int32Rect region, Int32Rect? cut = null)
    {
        var stride = region.Width * 4;
        var pixels = new byte[stride * region.Height];
        new FormatConvertedBitmap(banner, PixelFormats.Bgra32, null, 0).CopyPixels(region, pixels, stride, 0);

        for (var y = 0; y < region.Height; y++)
        for (var x = 0; x < region.Width; x++)
        {
            var i = y * stride + x * 4;
            var cleared = cut is { } c
                && region.X + x >= c.X && region.X + x < c.X + c.Width
                && region.Y + y >= c.Y && region.Y + y < c.Y + c.Height;
            if (cleared || (pixels[i] == _night.B && pixels[i + 1] == _night.G && pixels[i + 2] == _night.R)) pixels[i + 3] = 0;
        }

        var part = BitmapSource.Create(region.Width, region.Height, 96, 96, PixelFormats.Bgra32, null, pixels, stride);
        part.Freeze();
        return part;
    }

    public IEnumerable<(BitmapSource Image, int Ticks)> Play()
    {
        var pose = new Pose();
        var corner = new Point(Frame.X, Frame.Y);
        var farCorner = new Point(Frame.Right, Frame.Bottom);

        yield return (Draw(pose), 8);

        const int approach = 10;
        for (var i = 1; i <= approach; i++)
        {
            var t = Smooth((double)i / approach);
            yield return (Draw(pose with { Cross = Between(new Point(830, 60), corner, t), CrossOpacity = t }), 1);
        }

        const int drag = 14;
        for (var i = 1; i <= drag; i++)
        {
            var t = Smooth((double)i / drag);
            yield return (Draw(pose with { Outline = t, Cross = Between(corner, farCorner, t), CrossOpacity = 1 }), 1);
        }

        pose = pose with { Outline = 1 };
        const int hop = 18;
        for (var i = 1; i <= hop; i++)
        {
            var t = (double)i / hop;
            yield return (Draw(pose with
            {
                Badge = EaseOutBack(Math.Min(1, t * 2)),
                Lift = 20 * Math.Sin(Math.PI * t),
                Tilt = -5 * Math.Sin(2 * Math.PI * t),
                Cross = Between(farCorner, new Point(farCorner.X + 50, farCorner.Y + 30), Smooth(t)),
                CrossOpacity = 1 - Smooth(Math.Min(1, t * 2)),
            }), 1);
        }

        pose = pose with { Badge = 1 };
        for (var i = 1; i <= 10; i++) yield return (Draw(pose with { Tagline = Smooth(i / 10.0) }), 1);
        pose = pose with { Tagline = 1 };
        yield return (Draw(pose), 30);
        foreach (var shut in new[] { 0.5, 1, 0.5 }) yield return (Draw(pose with { Blink = shut }), 1);
        yield return (Draw(pose), 12);
    }

    public BitmapSource Settled() => Draw(new Pose { Outline = 1, Badge = 1 });

    private static double EaseOutBack(double t)
    {
        const double overshoot = 1.70158;
        var rest = t - 1;
        return 1 + (overshoot + 1) * rest * rest * rest + overshoot * rest * rest;
    }

    private BitmapSource Draw(Pose pose) => Stage.Draw(dc =>
    {
        const double scale = 0.7, offsetX = 80, offsetY = 150, eyeRadius = 14;
        var eye = new Point(294, 150);
        static Rect Place(Int32Rect region) => new(region.X, region.Y, region.Width, region.Height);

        dc.DrawRectangle(Solid(_night.R, _night.G, _night.B), null, Bounds);
        dc.PushTransform(new TranslateTransform(offsetX, offsetY));
        dc.PushTransform(new ScaleTransform(scale, scale));
        dc.DrawImage(_brackets, Place(BracketsPart));

        dc.PushTransform(new TranslateTransform(0, -pose.Lift));
        dc.PushTransform(new RotateTransform(pose.Tilt, 257, 305));
        dc.DrawImage(_duck, Place(DuckPart));
        if (pose.Blink > 0)
        {
            dc.PushClip(new RectangleGeometry(new Rect(eye.X - eyeRadius, eye.Y - eyeRadius, 2 * eyeRadius, 2 * eyeRadius * pose.Blink)));
            dc.DrawEllipse(Yellow, null, eye, eyeRadius, eyeRadius);
            dc.Pop();
            var lid = eye.Y - eyeRadius + 2 * eyeRadius * pose.Blink;
            dc.DrawLine(Stroke(Ink, 3), new Point(eye.X - eyeRadius + 2, lid), new Point(eye.X + eyeRadius - 2, lid));
        }
        dc.Pop();
        dc.Pop();

        dc.DrawImage(_screen, Place(ScreenPart));
        dc.DrawImage(_chick, Place(ChickPart));

        if (pose.Outline > 0)
        {
            var drawn = new Rect(Frame.X, Frame.Y, Frame.Width * pose.Outline, Frame.Height * pose.Outline);
            var radius = Math.Min(12, Math.Min(drawn.Width, drawn.Height) / 2);
            dc.DrawRoundedRectangle(null, Stroke(Orange, 5.5), drawn, radius, radius);
        }
        if (pose.Badge > 0)
        {
            dc.PushTransform(new ScaleTransform(pose.Badge, pose.Badge, BadgePart.X, BadgePart.Y + BadgePart.Height));
            dc.DrawImage(_badge, Place(BadgePart));
            dc.Pop();
        }
        dc.Pop();
        dc.Pop();

        if (pose.Tagline > 0)
        {
            dc.PushOpacity(pose.Tagline);
            Centered(dc, _tagline, Width / 2.0, 480);
            dc.Pop();
        }
        if (pose.Cross is { } cross)
        {
            dc.PushOpacity(pose.CrossOpacity);
            Movie.DrawCrosshair(dc, new Point(offsetX + cross.X * scale, offsetY + cross.Y * scale));
            dc.Pop();
        }
    });
}
